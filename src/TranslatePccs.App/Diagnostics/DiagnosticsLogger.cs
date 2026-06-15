using System.IO;
using System.Text.Json;

namespace TranslatePccs.App.Diagnostics;

public sealed class DiagnosticsLogger
{
    private static readonly HashSet<string> RedactedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "text",
        "translation",
        "tentative_text",
        "committed_text",
        "primary_text",
        "reference_text"
    };

    private readonly string _path;
    private readonly object _gate = new();

    public DiagnosticsLogger(string? path = null)
    {
        _path = path ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TranslatePccs",
            "client.log");
    }

    public void Event(string eventName, IReadOnlyDictionary<string, string?> fields)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var sanitized = fields.ToDictionary(
            pair => pair.Key,
            pair => RedactedKeys.Contains(pair.Key) ? "<redacted>" : pair.Value);

        var row = new
        {
            timestamp = DateTimeOffset.Now.ToString("O"),
            @event = eventName,
            fields = sanitized
        };

        lock (_gate)
        {
            File.AppendAllText(_path, JsonSerializer.Serialize(row) + Environment.NewLine);
        }
    }
}
