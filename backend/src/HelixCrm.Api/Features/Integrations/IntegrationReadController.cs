using HelixCrm.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HelixCrm.Api.Features.Integrations;

/// <summary>
/// The host's read-only window onto one workspace, authenticated by the key issued at provisioning
/// (<c>X-Api-Key</c> or <c>Authorization: Bearer hxk_…</c>). The workspace is resolved from the key, never from
/// the request. There is no write endpoint here and no write scope.
/// </summary>
[ApiController]
[Route("api/v1/integrations")]
[Authorize(AuthenticationSchemes = IntegrationScopes.KeyScheme)]
[EnableRateLimiting("host-read")]
public class IntegrationReadController(IntegrationQueryService queries) : ControllerBase
{
    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken ct) =>
        Ok(await queries.StatusAsync(User.GetOrganizationId(), ct));

    [HttpGet("contacts/search")]
    [Authorize(Policy = "scope:" + IntegrationScopes.ContactsRead)]
    public async Task<IActionResult> SearchContacts(string? q, string? phone, string? email, int? page, int? pageSize, CancellationToken ct) =>
        Ok(await queries.SearchContactsAsync(User.GetOrganizationId(), q, phone, email, page, pageSize, ct));

    [HttpGet("contacts/{id:guid}")]
    [Authorize(Policy = "scope:" + IntegrationScopes.ContactsRead)]
    public async Task<IActionResult> GetContact(Guid id, CancellationToken ct) =>
        Ok(await queries.GetContactAsync(User.GetOrganizationId(), id, ct));

    [HttpGet("contacts/{id:guid}/deals")]
    [Authorize(Policy = "scope:" + IntegrationScopes.DealsRead)]
    public async Task<IActionResult> GetDeals(Guid id, int? page, int? pageSize, CancellationToken ct) =>
        Ok(await queries.GetDealsAsync(User.GetOrganizationId(), id, page, pageSize, ct));

    [HttpGet("contacts/{id:guid}/activities")]
    [Authorize(Policy = "scope:" + IntegrationScopes.ActivitiesRead)]
    public async Task<IActionResult> GetActivities(Guid id, int? limit, CancellationToken ct) =>
        Ok(new { items = await queries.GetActivitiesAsync(User.GetOrganizationId(), id, limit, ct) });
}
