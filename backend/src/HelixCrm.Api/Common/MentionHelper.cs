using System.Text.RegularExpressions;
using HelixCrm.Api.Data;
using HelixCrm.Api.Domain;
using HelixCrm.Api.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace HelixCrm.Api.Common;

public static partial class MentionHelper
{
    [GeneratedRegex(@"@([A-Za-z0-9._+-]+@[A-Za-z0-9.-]+|[A-Za-z]+(?:\s[A-Za-z]+)?)", RegexOptions.Compiled)]
    private static partial Regex MentionRegex();

    public static async Task NotifyMentionsAsync(
        HelixDbContext db,
        IHubContext<CrmHub>? hub,
        Guid organizationId,
        Guid? actorUserId,
        string actorName,
        string? text,
        string entityType,
        Guid entityId,
        string subject)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        var matches = MentionRegex().Matches(text);
        if (matches.Count == 0) return;

        var tokens = matches.Select(m => m.Groups[1].Value.Trim().ToLowerInvariant())
            .Where(t => t.Length > 1)
            .Distinct()
            .ToList();
        if (tokens.Count == 0) return;

        var users = await db.Users.AsNoTracking().Where(u => u.IsActive).ToListAsync();
        var notified = new HashSet<Guid>();

        foreach (var user in users)
        {
            if (user.Id == actorUserId || !notified.Add(user.Id)) continue;
            var full = user.FullName.ToLowerInvariant();
            var first = user.FirstName.ToLowerInvariant();
            var email = user.Email.ToLowerInvariant();

            if (tokens.Any(t => t == email || t == full || t == first))
            {
                db.Notifications.Add(new Notification
                {
                    OrganizationId = organizationId,
                    UserId = user.Id,
                    Title = $"{actorName} mentioned you",
                    Body = $"{entityType}: {subject}".Clean(240),
                    Link = $"/{entityType.ToLowerInvariant()}s/{entityId}",
                    Type = "info"
                });
            }
        }

        if (notified.Count > 0)
        {
            await db.SaveChangesAsync();
            if (hub is not null)
            {
                await hub.Clients.Group($"org:{organizationId}").SendAsync("NotificationCreated", new { entityType, entityId });
            }
        }
    }
}
