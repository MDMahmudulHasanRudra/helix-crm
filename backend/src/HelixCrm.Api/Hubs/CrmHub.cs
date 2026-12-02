using System.Collections.Concurrent;
using HelixCrm.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace HelixCrm.Api.Hubs;

[Authorize]
public class CrmHub : Hub
{
    public record PresenceMember(Guid UserId, string FullName, string? AvatarUrl);

    // Maps "org:{orgId}:{entityType}:{entityId}" -> (connectionId -> member)
    private static readonly ConcurrentDictionary<string, ConcurrentDictionary<string, PresenceMember>> Presence = new();

    public override async Task OnConnectedAsync()
    {
        var user = Context.User;
        if (user is not null)
        {
            var orgId = user.GetOrganizationId();
            await Groups.AddToGroupAsync(Context.ConnectionId, $"org:{orgId}");
        }
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        foreach (var (room, members) in Presence)
        {
            if (members.TryRemove(Context.ConnectionId, out _))
            {
                var distinct = members.Values.DistinctBy(m => m.UserId).ToList();
                await Clients.Group(room).SendAsync("RecordPresenceUpdated", new { room, viewers = distinct });
            }
        }
        await base.OnDisconnectedAsync(exception);
    }

    public async Task JoinRecord(string entityType, string entityId)
    {
        var user = Context.User;
        if (user is null || string.IsNullOrWhiteSpace(entityType) || string.IsNullOrWhiteSpace(entityId)) return;

        var orgId = user.GetOrganizationId();
        var room = $"org:{orgId}:record:{entityType}:{entityId}";
        await Groups.AddToGroupAsync(Context.ConnectionId, room);

        var members = Presence.GetOrAdd(room, _ => new ConcurrentDictionary<string, PresenceMember>());
        members[Context.ConnectionId] = new PresenceMember(user.GetUserId(), user.GetDisplayName(), null);

        var distinct = members.Values.DistinctBy(m => m.UserId).ToList();
        await Clients.Group(room).SendAsync("RecordPresenceUpdated", new { entityType, entityId, viewers = distinct });
    }

    public async Task LeaveRecord(string entityType, string entityId)
    {
        var user = Context.User;
        if (user is null || string.IsNullOrWhiteSpace(entityType) || string.IsNullOrWhiteSpace(entityId)) return;

        var orgId = user.GetOrganizationId();
        var room = $"org:{orgId}:record:{entityType}:{entityId}";
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, room);

        if (Presence.TryGetValue(room, out var members) && members.TryRemove(Context.ConnectionId, out _))
        {
            var distinct = members.Values.DistinctBy(m => m.UserId).ToList();
            await Clients.Group(room).SendAsync("RecordPresenceUpdated", new { entityType, entityId, viewers = distinct });
        }
    }
}
