using System.Text;
using System.Text.Json;
using HelixCrm.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HelixCrm.Api.Features.Integrations;

/// <summary>
/// Reads a request the host signed with the shared secret: HMAC over <c>"{timestamp}.{rawBody}"</c>, a timestamp
/// inside the allowed skew, and a signature never seen before. A refusal never says which of those failed.
/// </summary>
public sealed class SignedRequestReader(HelixDbContext db, IOptions<IntegrationOptions> options, TimeProvider clock)
{
    private const int MaxBodyBytes = 64 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<T> ReadAsync<T>(HttpRequest request, string what, CancellationToken ct) where T : class
    {
        var settings = options.Value;
        if (!settings.IsConfigured) throw IntegrationException.NotConfigured();

        var timestamp = request.Headers[settings.TimestampHeader].ToString();
        var signature = request.Headers[settings.SignatureHeader].ToString();
        if (string.IsNullOrWhiteSpace(timestamp) || string.IsNullOrWhiteSpace(signature))
            throw IntegrationException.Unauthorized($"Missing {what} signature headers.");

        var raw = await ReadBodyAsync(request, ct);
        var now = clock.GetUtcNow();
        if (!HostSignature.Verify(settings.ProvisioningSecret, timestamp, raw, signature, now,
                TimeSpan.FromSeconds(Math.Max(30, settings.MaxSkewSeconds))))
            throw IntegrationException.Unauthorized($"The {what} signature is invalid or has expired.");

        await RejectReplayAsync(timestamp, signature, now.UtcDateTime, what, ct);

        T? payload;
        try { payload = JsonSerializer.Deserialize<T>(raw, JsonOptions); }
        catch (JsonException) { throw IntegrationException.Invalid($"The {what} payload is not valid JSON."); }
        return payload ?? throw IntegrationException.Invalid($"A {what} payload is required.");
    }

    private static async Task<string> ReadBodyAsync(HttpRequest request, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > MaxBodyBytes)
                throw IntegrationException.Invalid("The request body is too large.", "PAYLOAD_TOO_LARGE");
            buffer.Write(chunk, 0, read);
        }
        return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
    }

    /// <summary>
    /// Accepted signatures are remembered for longer than the skew window, so a captured request cannot be
    /// played back while its timestamp is still valid. The insert is atomic: of two identical requests only one wins.
    /// </summary>
    private async Task RejectReplayAsync(string timestamp, string signature, DateTime now, string what, CancellationToken ct)
    {
        var normalised = signature.Trim().ToLowerInvariant();
        if (normalised.StartsWith("sha256=")) normalised = normalised[7..];
        var hash = IntegrationKeys.Hash($"{timestamp}:{normalised}");
        var cutoff = now.AddMinutes(-20);

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""DELETE FROM "HostRequestReplays" WHERE "SeenAt" < {cutoff}""", ct);
        var inserted = await db.Database.ExecuteSqlInterpolatedAsync(
            $"""INSERT INTO "HostRequestReplays" ("SignatureHash", "SeenAt") VALUES ({hash}, {now}) ON CONFLICT DO NOTHING""", ct);
        if (inserted == 0)
            throw IntegrationException.Unauthorized($"The {what} request was already used. Sign a new one.");
    }
}
