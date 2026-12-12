using System.Text.RegularExpressions;

namespace AsyncSpark.Web.Logging;

/// <summary>Removes credentials from text before it is logged.</summary>
public sealed partial class SecretRedactor
{
    /// <summary>The text written in place of a credential.</summary>
    public const string Mask = "[redacted]";

    // Shorter values are placeholders, and replacing them could garble unrelated text.
    private const int MinimumSecretLength = 8;

    private readonly string[] _secrets;

    /// <summary>Creates a redactor for known secret values and common credential formats.</summary>
    /// <param name="secrets">Configured secret values, matched anywhere in raw or URL-encoded form.</param>
    public SecretRedactor(IEnumerable<string?> secrets)
    {
        ArgumentNullException.ThrowIfNull(secrets);
        _secrets = secrets
            .Where(s => !string.IsNullOrWhiteSpace(s) && s.Length >= MinimumSecretLength)
            .SelectMany(s => new[] { s!, Uri.EscapeDataString(s!) })
            .Distinct(StringComparer.Ordinal)
            .OrderByDescending(s => s.Length)
            .ToArray();
    }

    /// <summary>Returns the text with credentials masked, or the same instance when there are none.</summary>
    /// <param name="text">The text about to be logged.</param>
    public string Redact(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;

        foreach (var secret in _secrets)
        {
            text = text.Replace(secret, Mask, StringComparison.Ordinal);
        }

        text = QueryCredential().Replace(text, "$1" + Mask);
        return HeaderCredential().Replace(text, "$1" + Mask);
    }

    [GeneratedRegex(@"([?&](?:appid|api[_-]?key|key|access_token|refresh_token|token|client_secret|password|sig|signature)=)[^&\s""'#]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex QueryCredential();

    [GeneratedRegex(@"(\b(?:authorization|x-api-key|api-key)\s*:\s*(?:(?:bearer|basic)\s+)?)[^\s""',]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HeaderCredential();
}
