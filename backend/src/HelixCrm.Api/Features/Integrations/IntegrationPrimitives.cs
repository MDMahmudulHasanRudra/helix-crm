using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace HelixCrm.Api.Features.Integrations;

/// <summary>
/// HMAC-SHA256 over <c>"{timestamp}.{rawBody}"</c>, hex encoded (an optional <c>sha256=</c> prefix is accepted),
/// valid only while the timestamp (Unix seconds) is within the allowed skew of this server's clock.
/// </summary>
public static class HostSignature
{
    public static string Sign(string secret, string timestamp, string rawBody)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes($"{timestamp}.{rawBody}"))).ToLowerInvariant();
    }

    public static bool Verify(string? secret, string? timestamp, string rawBody, string? signature,
        DateTimeOffset now, TimeSpan maxSkew)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(signature)) return false;
        if (!long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var unix)) return false;

        DateTimeOffset at;
        try { at = DateTimeOffset.FromUnixTimeSeconds(unix); }
        catch (ArgumentOutOfRangeException) { return false; }
        if ((now - at).Duration() > maxSkew) return false;

        var provided = signature.Trim();
        if (provided.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase)) provided = provided[7..];
        var expected = Sign(secret, timestamp!, rawBody);
        if (provided.Length != expected.Length) return false;
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(provided.ToLowerInvariant()), Encoding.UTF8.GetBytes(expected));
    }
}

/// <summary>Host API keys: <c>hxk_{10-char prefix}_{43-char secret}</c>. Only the SHA-256 of the whole key is ever stored.</summary>
public static class IntegrationKeys
{
    private static readonly Regex Shape = new("^hxk_[a-z0-9]{10}_[A-Za-z0-9_-]{20,128}$", RegexOptions.Compiled);

    public readonly record struct GeneratedKey(string Raw, string Prefix, string Hash);

    public static GeneratedKey Generate()
    {
        const string alphabet = "abcdefghijklmnopqrstuvwxyz0123456789";
        var prefix = string.Create(10, 0, (span, _) =>
        {
            for (var i = 0; i < span.Length; i++) span[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
        });
        var secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');
        var raw = $"hxk_{prefix}_{secret}";
        return new GeneratedKey(raw, prefix, Hash(raw));
    }

    public static string Hash(string rawKey) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawKey.Trim()))).ToLowerInvariant();

    /// <summary>Whether a presented value is shaped like one of our keys (so a JWT in the same header is left alone).</summary>
    public static bool LooksLikeKey(string? value) => value is not null && Shape.IsMatch(value.Trim());

    public static string NewCode() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
}

/// <summary>Phone numbers compare by digits only, from the end: how a number is typed never decides a match.</summary>
public static class PhoneMatch
{
    public const int MinDigits = 7;
    public const int TailLength = 9;

    public static string Digits(string? raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        var sb = new StringBuilder(raw.Length);
        foreach (var ch in raw) if (char.IsAsciiDigit(ch)) sb.Append(ch);
        return sb.ToString();
    }

    public static string Tail(string digits) => digits.Length > TailLength ? digits[^TailLength..] : digits;

    /// <summary>The search key for a typed number, or null when it has too few digits to identify anyone.</summary>
    public static string? TailOf(string? raw)
    {
        var digits = Digits(raw);
        return digits.Length < MinDigits ? null : Tail(digits);
    }
}

/// <summary>Exact money for a host: a decimal string and whole minor units in the currency's own exponent.</summary>
public static class Money
{
    private static readonly HashSet<string> NoMinorUnit = new(StringComparer.OrdinalIgnoreCase)
    {
        "BIF", "CLP", "DJF", "GNF", "ISK", "JPY", "KMF", "KRW", "PYG", "RWF", "UGX", "UYI", "VND", "VUV", "XAF", "XOF", "XPF"
    };

    private static readonly HashSet<string> ThreeMinorUnits = new(StringComparer.OrdinalIgnoreCase)
    {
        "BHD", "IQD", "JOD", "KWD", "LYD", "OMR", "TND"
    };

    public static int Exponent(string? currency) =>
        currency is null ? 2 : NoMinorUnit.Contains(currency) ? 0 : ThreeMinorUnits.Contains(currency) ? 3 : 2;

    public static long ToMinor(decimal amount, string? currency) =>
        (long)Math.Round(amount * Pow10(Exponent(currency)), MidpointRounding.AwayFromZero);

    public static string Text(decimal amount, string? currency) =>
        Math.Round(amount, Exponent(currency), MidpointRounding.AwayFromZero)
            .ToString("F" + Exponent(currency), CultureInfo.InvariantCulture);

    private static decimal Pow10(int exponent) => exponent switch { 0 => 1m, 1 => 10m, 2 => 100m, _ => 1000m };
}
