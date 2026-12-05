namespace HelixCrm.Api.Features.Integrations;

/// <summary>
/// Settings for the host-platform (Chithii) integration, bound from the <c>HostIntegration</c> section.
/// With no <see cref="ProvisioningSecret"/> every signed endpoint answers 503 and nothing can be provisioned.
/// </summary>
public sealed class IntegrationOptions
{
    public const string Section = "HostIntegration";

    /// <summary>Shared with the host. Signs provisioning, connection actions and single sign-in launches.</summary>
    public string? ProvisioningSecret { get; set; }

    public string SignatureHeader { get; set; } = "X-GetAssist-Signature";
    public string TimestampHeader { get; set; } = "X-GetAssist-Timestamp";

    /// <summary>How far a signed request's timestamp may be from this server's clock, either way.</summary>
    public int MaxSkewSeconds { get; set; } = 300;

    /// <summary>Per-IP cap on the signed endpoints (provisioning, connection actions, launch).</summary>
    public int SignedPermitsPerMinute { get; set; } = 30;

    /// <summary>Per-IP cap on the read API.</summary>
    public int ReadPermitsPerMinute { get; set; } = 600;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ProvisioningSecret);
}

public static class IntegrationScopes
{
    public const string ContactsRead = "contacts.read";
    public const string DealsRead = "deals.read";
    public const string ActivitiesRead = "activities.read";

    /// <summary>Every scope there is. All of them are read-only: no write scope exists in contract v1.</summary>
    public static readonly string[] All = [ContactsRead, DealsRead, ActivitiesRead];

    public const string ContractVersion = "v1";
    public const string KeyScheme = "IntegrationKey";
    public const string DefaultHostPlatform = "Get Assist";
}

/// <summary>A refusal the host can act on: a status, a stable machine code and a plain sentence.</summary>
public sealed class IntegrationException(int statusCode, string code, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Code { get; } = code;

    public static IntegrationException Unauthorized(string message, string code = "UNAUTHORIZED") => new(401, code, message);
    public static IntegrationException Forbidden(string message, string code = "FORBIDDEN") => new(403, code, message);
    public static IntegrationException NotFound(string message) => new(404, "NOT_FOUND", message);
    public static IntegrationException Conflict(string message) => new(409, "CONFLICT", message);
    public static IntegrationException Invalid(string message, string code = "VALIDATION_ERROR") => new(400, code, message);
    public static IntegrationException NotConfigured() =>
        new(503, "INTEGRATION_NOT_CONFIGURED", "Host platform integration is not configured on this deployment.");
}
