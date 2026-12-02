using HelixCrm.Api.Common;
using HelixCrm.Api.Data;
using HelixCrm.Api.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HelixCrm.Api.Features.Users;

[ApiController]
[Route("api/v1/teams")]
public class TeamsController(HelixDbContext db, ITenantProvider tenant) : ControllerBase
{
    public record TeamMemberDto(Guid UserId, string FullName, string Email, string Role, string? AvatarUrl);
    public record TeamDto(Guid Id, string Name, string? Description, Guid? LeadUserId, string? LeadName, List<TeamMemberDto> Members, DateTime CreatedAt);
    public record TeamRequest(string? Name, string? Description, Guid? LeadUserId, List<Guid>? MemberIds);

    [HttpGet]
    public async Task<ActionResult<List<TeamDto>>> List()
    {
        var teams = await db.Teams.AsNoTracking()
            .Include(t => t.LeadUser)
            .Include(t => t.Members).ThenInclude(m => m.User)
            .OrderBy(t => t.Name)
            .ToListAsync();

        var result = teams.Select(t => new TeamDto(
            t.Id, t.Name, t.Description, t.LeadUserId, t.LeadUser?.FullName,
            t.Members.Where(m => m.User is not null && !m.User.IsDeleted).Select(m => new TeamMemberDto(
                m.UserId, m.User!.FullName, m.User.Email, m.User.Role, m.User.AvatarUrl)).ToList(),
            t.CreatedAt)).ToList();

        return Ok(result);
    }

    [HttpPost]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Manager}")]
    public async Task<ActionResult<TeamDto>> Create([FromBody] TeamRequest request)
    {
        var name = request.Name.Clean(100);
        if (name.Length == 0) throw new ApiException(400, "Team name is required.");

        var orgId = tenant.OrganizationId;
        var team = new Team
        {
            OrganizationId = orgId,
            Name = name,
            Description = request.Description.Clean(400) is { Length: > 0 } d ? d : null,
            LeadUserId = request.LeadUserId
        };

        var memberIds = (request.MemberIds ?? []).Distinct().ToList();
        if (request.LeadUserId.HasValue && !memberIds.Contains(request.LeadUserId.Value))
            memberIds.Add(request.LeadUserId.Value);

        foreach (var uid in memberIds)
        {
            if (await db.Users.AnyAsync(u => u.Id == uid))
                team.Members.Add(new TeamMember { OrganizationId = orgId, UserId = uid });
        }

        db.Teams.Add(team);
        await db.SaveChangesAsync();
        return Ok(await GetSingle(team.Id));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Manager}")]
    public async Task<ActionResult<TeamDto>> Update(Guid id, [FromBody] TeamRequest request)
    {
        var team = await db.Teams.Include(t => t.Members).FirstOrDefaultAsync(t => t.Id == id)
            ?? throw new ApiException(404, "Team not found.");

        if (!string.IsNullOrWhiteSpace(request.Name)) team.Name = request.Name.Clean(100);
        if (request.Description is not null) team.Description = request.Description.Clean(400) is { Length: > 0 } d ? d : null;
        team.LeadUserId = request.LeadUserId;

        if (request.MemberIds is not null)
        {
            var memberIds = request.MemberIds.Distinct().ToList();
            if (request.LeadUserId.HasValue && !memberIds.Contains(request.LeadUserId.Value))
                memberIds.Add(request.LeadUserId.Value);

            db.TeamMembers.RemoveRange(team.Members);
            team.Members.Clear();
            foreach (var uid in memberIds)
            {
                if (await db.Users.AnyAsync(u => u.Id == uid))
                    team.Members.Add(new TeamMember { OrganizationId = tenant.OrganizationId, TeamId = team.Id, UserId = uid });
            }
        }

        await db.SaveChangesAsync();
        return Ok(await GetSingle(team.Id));
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var team = await db.Teams.FirstOrDefaultAsync(t => t.Id == id)
            ?? throw new ApiException(404, "Team not found.");
        team.IsDeleted = true;
        await db.SaveChangesAsync();
        return NoContent();
    }

    private async Task<TeamDto> GetSingle(Guid id)
    {
        var t = await db.Teams.AsNoTracking()
            .Include(x => x.LeadUser)
            .Include(x => x.Members).ThenInclude(m => m.User)
            .FirstAsync(x => x.Id == id);

        return new TeamDto(
            t.Id, t.Name, t.Description, t.LeadUserId, t.LeadUser?.FullName,
            t.Members.Where(m => m.User is not null).Select(m => new TeamMemberDto(
                m.UserId, m.User!.FullName, m.User.Email, m.User.Role, m.User.AvatarUrl)).ToList(),
            t.CreatedAt);
    }
}
