using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TranslatePccs.App.Settings;

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly HashSet<string> SensitiveQueryParameterNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "token",
        "access_token",
        "refresh_token",
        "id_token",
        "session_token",
        "api_key",
        "apikey",
        "password",
        "passwd",
        "secret",
        "client_secret",
        "authorization"
    };
    private readonly string _path;

    public SettingsStore(string? path = null)
    {
        _path = path ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "TranslatePccs",
            "settings.json");
    }

    public AppSettings Load()
    {
        if (!File.Exists(_path))
        {
            return AppSettings.Defaults;
        }

        var json = File.ReadAllText(_path);
        var settings = Normalize(
            JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? AppSettings.Defaults);
        var sanitizedBackendUrl = SanitizeBackendUrlForPersistence(settings.BackendUrl);
        var backendUrlChanged = !string.Equals(
            settings.BackendUrl,
            sanitizedBackendUrl,
            StringComparison.Ordinal);
        var backendUrlPropertiesNeedCanonicalization =
            ContainsNonCanonicalBackendUrlProperties(json);
        settings = settings with { BackendUrl = sanitizedBackendUrl, AuthPassword = "" };
        if (ContainsLegacyAuthPasswordProperty(json) ||
            backendUrlChanged ||
            backendUrlPropertiesNeedCanonicalization)
        {
            RemovePersistedCredentialMaterial(
                json,
                sanitizedBackendUrl,
                backendUrlChanged || backendUrlPropertiesNeedCanonicalization);
        }

        return settings;
    }

    public void Save(AppSettings settings)
    {
        var sanitized = settings with
        {
            AuthPassword = "",
            BackendUrl = SanitizeBackendUrlForPersistence(settings.BackendUrl)
        };
        WriteAllTextAtomically(JsonSerializer.Serialize(sanitized, JsonOptions));
    }

    private static string SanitizeBackendUrlForPersistence(string backendUrl)
    {
        if (!Uri.TryCreate(backendUrl, UriKind.Absolute, out var uri) ||
            (!uri.Scheme.Equals(Uri.UriSchemeWs, StringComparison.OrdinalIgnoreCase) &&
             !uri.Scheme.Equals(Uri.UriSchemeWss, StringComparison.OrdinalIgnoreCase)) ||
            string.IsNullOrWhiteSpace(uri.Host))
        {
            return AppSettings.PublicBackendUrl;
        }

        var querySegments = uri.Query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries);
        var sanitizedQuerySegments = querySegments
            .Where(segment => !IsSensitiveQuerySegment(segment))
            .ToArray();
        if (string.IsNullOrEmpty(uri.UserInfo) &&
            sanitizedQuerySegments.Length == querySegments.Length &&
            string.IsNullOrEmpty(uri.Fragment))
        {
            return backendUrl;
        }

        var builder = new UriBuilder(uri)
        {
            UserName = "",
            Password = "",
            Query = string.Join("&", sanitizedQuerySegments),
            Fragment = ""
        };
        return builder.Uri.AbsoluteUri;
    }

    private static bool IsSensitiveQuerySegment(string segment)
    {
        var separatorIndex = segment.IndexOf('=');
        var encodedName = separatorIndex >= 0 ? segment[..separatorIndex] : segment;
        var name = Uri.UnescapeDataString(encodedName.Replace('+', ' '));
        return SensitiveQueryParameterNames.Contains(name);
    }

    private static bool ContainsLegacyAuthPasswordProperty(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.ValueKind == JsonValueKind.Object &&
            document.RootElement.EnumerateObject().Any(property =>
                property.Name.Equals(nameof(AppSettings.AuthPassword), StringComparison.OrdinalIgnoreCase));
    }

    private static bool ContainsNonCanonicalBackendUrlProperties(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var matchingPropertyNames = document.RootElement
            .EnumerateObject()
            .Where(property =>
                property.Name.Equals(nameof(AppSettings.BackendUrl), StringComparison.OrdinalIgnoreCase))
            .Select(property => property.Name)
            .ToArray();
        return matchingPropertyNames.Length != 1 ||
            !matchingPropertyNames[0].Equals(nameof(AppSettings.BackendUrl), StringComparison.Ordinal);
    }

    private void RemovePersistedCredentialMaterial(
        string json,
        string sanitizedBackendUrl,
        bool replaceBackendUrl)
    {
        var root = JsonNode.Parse(json) as JsonObject
            ?? throw new JsonException("Settings root must be a JSON object.");
        var passwordPropertyNames = root
            .Select(property => property.Key)
            .Where(name => name.Equals(nameof(AppSettings.AuthPassword), StringComparison.OrdinalIgnoreCase))
            .ToArray();
        foreach (var passwordPropertyName in passwordPropertyNames)
        {
            root.Remove(passwordPropertyName);
        }

        if (replaceBackendUrl)
        {
            var backendUrlPropertyNames = root
                .Select(property => property.Key)
                .Where(name => name.Equals(nameof(AppSettings.BackendUrl), StringComparison.OrdinalIgnoreCase))
                .ToArray();
            foreach (var backendUrlPropertyName in backendUrlPropertyNames)
            {
                root.Remove(backendUrlPropertyName);
            }

            root[nameof(AppSettings.BackendUrl)] = sanitizedBackendUrl;
        }

        WriteAllTextAtomically(root.ToJsonString(JsonOptions));
    }

    private void WriteAllTextAtomically(string content)
    {
        var fullPath = Path.GetFullPath(_path);
        var directory = Path.GetDirectoryName(fullPath)
            ?? throw new InvalidOperationException("Settings path must have a parent directory.");
        Directory.CreateDirectory(directory);
        var tempPath = Path.Combine(
            directory,
            $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            File.WriteAllText(tempPath, content);
            if (File.Exists(fullPath))
            {
                File.Replace(tempPath, fullPath, null);
            }
            else
            {
                File.Move(tempPath, fullPath);
            }
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private static AppSettings Normalize(AppSettings settings)
    {
        var normalized = settings with
        {
            TopTranslationAreaHeight = AppSettings.NormalizeTopTranslationAreaHeight(settings.TopTranslationAreaHeight),
            TopTranslationFontSize = AppSettings.NormalizeTopTranslationFontSize(settings.TopTranslationFontSize),
            TopTranslationTopOffset = AppSettings.NormalizeTopTranslationTopOffset(settings.TopTranslationTopOffset),
            TopTranslationColor = AppSettings.NormalizeTopTranslationColor(settings.TopTranslationColor),
            RecognitionSubtitleAreaHeight = AppSettings.NormalizeRecognitionSubtitleAreaHeight(settings.RecognitionSubtitleAreaHeight),
            RecognitionSubtitleFontSize = AppSettings.NormalizeRecognitionSubtitleFontSize(settings.RecognitionSubtitleFontSize),
            RecognitionSubtitleBottomOffset = AppSettings.NormalizeRecognitionSubtitleBottomOffset(settings.RecognitionSubtitleBottomOffset),
            RecognitionSubtitleColor = AppSettings.NormalizeRecognitionSubtitleColor(settings.RecognitionSubtitleColor),
            AuthUsername = AppSettings.NormalizeAuthUsername(settings.AuthUsername),
            AuthPassword = settings.AuthPassword ?? "",
            AsrContextTermsText = AppSettings.NormalizeAsrContextTermsText(settings.AsrContextTermsText)
        };

        if (string.Equals(settings.BackendUrl, AppSettings.LegacyInternalBackendUrl, StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized with { BackendUrl = AppSettings.PublicBackendUrl };
        }

        return normalized;
    }
}
