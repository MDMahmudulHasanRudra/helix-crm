namespace HelixCrm.Api.Common;

/// <summary>Workspace currencies. Helix uses one currency per workspace; BDT is the default.</summary>
public static class CurrencyCatalog
{
    public const string Default = "BDT";

    public static readonly IReadOnlySet<string> Allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "BDT", "USD", "EUR", "GBP", "INR", "AED", "SAR", "MYR", "SGD",
        "PKR", "LKR", "NPR", "CAD", "AUD", "JPY",
    };

    public static bool IsSupported(string? code) =>
        !string.IsNullOrWhiteSpace(code) && Allowed.Contains(code.Trim());
}