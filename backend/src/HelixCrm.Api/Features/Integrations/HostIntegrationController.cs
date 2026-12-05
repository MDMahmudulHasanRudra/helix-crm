using HelixCrm.Api.Common;
using HelixCrm.Api.Features.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace HelixCrm.Api.Features.Integrations;

/// <summary>
/// What the host platform calls on a CRM deployment: signed provisioning, signed actions on its own
/// connection, and single sign-in. Nothing here takes a CRM session as proof of the host; everything is
/// proved by the shared-secret signature.
/// </summary>
[ApiController]
[Route("api/v1/integrations")]
public class HostIntegrationController(SignedRequestReader signed, ProvisioningService provisioning,
    HostSignInService signIn, IOptions<IntegrationOptions> options, IConfiguration configuration) : ControllerBase
{
    public sealed record CodeRequest(string? Code);

    [HttpPost("provision")]
    [AllowAnonymous]
    [EnableRateLimiting("host-signed")]
    public async Task<IActionResult> Provision(CancellationToken ct)
    {
        var request = await signed.ReadAsync<ProvisioningRequest>(Request, "provisioning", ct);
        var result = await provisioning.ProvisionAsync(request, ct);
        return NoStore(Ok(result));
    }

    [HttpPost("connection/key")]
    [AllowAnonymous]
    [EnableRateLimiting("host-signed")]
    public async Task<IActionResult> ReplaceKey(CancellationToken ct) =>
        NoStore(Ok(await provisioning.ReplaceKeyAsync(await signed.ReadAsync<HostConnectionRequest>(Request, "connection", ct), ct)));

    [HttpPost("connection/pause")]
    [AllowAnonymous]
    [EnableRateLimiting("host-signed")]
    public async Task<IActionResult> Pause(CancellationToken ct) =>
        NoStore(Ok(await provisioning.PauseAsync(await signed.ReadAsync<HostConnectionRequest>(Request, "connection", ct), ct)));

    [HttpPost("connection/resume")]
    [AllowAnonymous]
    [EnableRateLimiting("host-signed")]
    public async Task<IActionResult> Resume(CancellationToken ct) =>
        NoStore(Ok(await provisioning.ResumeAsync(await signed.ReadAsync<HostConnectionRequest>(Request, "connection", ct), ct)));

    /// <summary>Signed by the host. Returns a single-use code for the CRM web app; it never returns a session.</summary>
    [HttpPost("sso/launch")]
    [AllowAnonymous]
    [EnableRateLimiting("host-signed")]
    public async Task<IActionResult> Launch(CancellationToken ct)
    {
        var request = await signed.ReadAsync<HostLaunchRequest>(Request, "sign-in", ct);
        return NoStore(Ok(await signIn.CreateLaunchAsync(request, ct)));
    }

    /// <summary>
    /// The CRM web app's launch page presents the code from the address fragment. A sign-in code becomes the
    /// normal session cookie (once). A link code only reports that the person must sign in to the CRM first.
    /// </summary>
    [HttpPost("sso/exchange")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Exchange([FromBody] CodeRequest request, CancellationToken ct)
    {
        var result = await signIn.RedeemAsync(request.Code, ct);
        if (result.Token is not null && result.TokenExpires is { } expires)
            AuthCookie.Append(HttpContext, configuration, result.Token, expires);
        return NoStore(Ok(Describe(result)));
    }

    /// <summary>Completes a link for a person who has just signed in to the CRM themselves.</summary>
    [HttpPost("sso/link")]
    [Authorize]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Link([FromBody] CodeRequest request, CancellationToken ct) =>
        NoStore(Ok(Describe(await signIn.LinkAsync(request.Code, User.GetUserId(), User.GetOrganizationId(), ct))));

    [HttpGet("sso/status")]
    [AllowAnonymous]
    public IActionResult SsoStatus() => Ok(new { enabled = options.Value.IsConfigured, mode = "host-launch" });

    private static object Describe(HostRedeemResult r) => new
    {
        signedIn = r.SignedIn,
        linkRequired = r.LinkRequired,
        returnPath = r.ReturnPath,
        hostName = r.HostName,
        displayName = r.DisplayName,
        workspaceName = r.WorkspaceName,
        me = r.Me,
        hostSignInUrl = r.HostSignInUrl
    };

    private IActionResult NoStore(IActionResult result)
    {
        Response.Headers.CacheControl = "no-store";
        return result;
    }
}
