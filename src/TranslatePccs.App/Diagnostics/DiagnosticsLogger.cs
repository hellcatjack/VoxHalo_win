using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace TranslatePccs.App.Diagnostics;

public sealed class DiagnosticsLogger
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly HashSet<string> RedactedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "text",
        "state_text",
        "delta_text",
        "translation",
        "tentative_text",
        "committed_text",
        "primary_text",
        "reference_text",
        "auth_password",
        "password",
        "cookie",
        "set_cookie",
        "authorization",
        "auth_username",
        "audio_device_id",
        "audio_device_name"
    };

    private readonly string _path;
    private readonly bool _includeTranscriptText;
    private readonly bool _isEnabled;
    private readonly object _gate = new();

    public DiagnosticsLogger(string? path = null, bool includeTranscriptText = false, bool isEnabled = true)
    {
        _path = path ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TranslatePccs",
            "client.log");
        _includeTranscriptText = includeTranscriptText ||
            string.Equals(
                Environment.GetEnvironmentVariable("TRANSLATEPCCS_DIAGNOSTIC_TRANSCRIPTS"),
                "1",
                StringComparison.Ordinal);
        _isEnabled = isEnabled;
    }

    public bool IsEnabled => _isEnabled;

    public void Event(string eventName, IReadOnlyDictionary<string, string?> fields)
    {
        if (!_isEnabled)
        {
            return;
        }

        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var sanitized = fields.ToDictionary(
            pair => pair.Key,
            pair => ShouldRedact(pair.Key) ? "<redacted>" : pair.Value);

        var row = new
        {
            timestamp = DateTimeOffset.Now.ToString("O"),
            @event = eventName,
            fields = sanitized
        };

        lock (_gate)
        {
            File.AppendAllText(_path, JsonSerializer.Serialize(row, JsonOptions) + Environment.NewLine);
        }
    }

    private bool ShouldRedact(string key) =>
        IsAlwaysRedacted(key) ||
        (RedactedKeys.Contains(key) && !_includeTranscriptText);

    private static bool IsAlwaysRedacted(string key) =>
        key.Contains("password", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("cookie", StringComparison.OrdinalIgnoreCase) ||
        key.Contains("authorization", StringComparison.OrdinalIgnoreCase) ||
        key.Equals("auth_username", StringComparison.OrdinalIgnoreCase) ||
        key.Equals("audio_device_id", StringComparison.OrdinalIgnoreCase) ||
        key.Equals("audio_device_name", StringComparison.OrdinalIgnoreCase);
}
