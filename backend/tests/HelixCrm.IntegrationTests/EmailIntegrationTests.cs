using System.Net;
using System.Net.Http.Json;
using HelixCrm.Api.Domain;
using HelixCrm.Api.Features.Email;
using Microsoft.EntityFrameworkCore;

namespace HelixCrm.IntegrationTests;

[Collection("postgres")]
public class EmailIntegrationTests(HelixApiFixture fixture)
{
    [PostgresFact]
    public async Task AccountApi_EncryptsPasswordsAndNeverEchoesThem()
    {
        var client = await fixture.LoginAsAdminAsync();
        var address = $"support-{Guid.NewGuid():N}@acme.test";

        var response = await client.PostAsJsonAsync("/api/v1/email/accounts", new
        {
            name = "Integration mailbox",
            fromName = "Acme Support",
            fromAddress = address,
            smtpHost = "smtp.invalid",
            smtpPort = 587,
            smtpSecurity = "StartTls",
            smtpUsername = "support@acme.test",
            smtpPassword = "smtp-secret-value",
            imapHost = "imap.invalid",
            imapPort = 993,
            imapSecurity = "SslOnConnect",
            imapUsername = "support@acme.test",
            imapPassword = "imap-secret-value",
            imapFolder = "INBOX",
            imapEnabled = true,
            isDefault = true
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("smtp-secret-value", body);
        Assert.DoesNotContain("imap-secret-value", body);
        Assert.Contains("\"hasSmtpPassword\":true", body);

        var organization = await fixture.GetSeededOrganizationAsync();
        await using var db = fixture.CreateDbContext(organization.Id);
        var account = await db.EmailAccounts.SingleAsync(a => a.FromAddress == address);
        Assert.False(string.IsNullOrWhiteSpace(account.SmtpPasswordCipher));
        Assert.NotEqual("smtp-secret-value", account.SmtpPasswordCipher);
        Assert.False(string.IsNullOrWhiteSpace(account.ImapPasswordCipher));
    }

    [PostgresFact]
    public async Task TicketReply_EnqueuesThreadedEmailAndConversationEntry()
    {
        var client = await fixture.LoginAsAdminAsync();
        await EnsureAccountAsync();
        var ticketId = await CreateTicketAsync($"inbox-{Guid.NewGuid():N}@example.com");

        var response = await client.PostAsJsonAsync($"/api/v1/tickets/{ticketId}/replies", new
        {
            body = "Thanks for reporting this. We are replacing the printer.",
            @internal = false
        });

        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("[#TCK-", body);
        Assert.Contains("\"emailStatus\":\"Queued\"", body);

        var organization = await fixture.GetSeededOrganizationAsync();
        await using var db = fixture.CreateDbContext(organization.Id);
        var message = await db.EmailMessages
            .SingleAsync(m => m.RelatedType == EntityTypes.Ticket && m.RelatedId == ticketId);
        Assert.Equal(EmailDirection.Outbound, message.Direction);
        Assert.Equal(EmailStatus.Queued, message.Status);
        Assert.StartsWith("<", message.MessageId);
        Assert.Contains("[#TCK-", message.Subject);
        Assert.NotEqual(Guid.Empty, message.ActivityId ?? Guid.Empty);

        var activity = await db.Activities.SingleAsync(a => a.EmailMessageId == message.Id);
        Assert.Equal(EntityTypes.Ticket, activity.RelatedType);
    }

    [PostgresFact]
    public async Task Suppression_BlocksSendUntilRemoved()
    {
        var client = await fixture.LoginAsAdminAsync();
        await EnsureAccountAsync();
        var address = $"blocked-{Guid.NewGuid():N}@example.com";

        var created = await client.PostAsJsonAsync("/api/v1/email/suppressions", new
        {
            email = address,
            reason = "Unsubscribed",
            note = "Integration test"
        });
        created.EnsureSuccessStatusCode();
        var suppression = await created.Content.ReadFromJsonAsync<IdResponse>();
        Assert.NotNull(suppression);

        var blocked = await client.PostAsJsonAsync("/api/v1/email/send", new
        {
            to = address,
            subject = "Should not send",
            body = "Blocked body"
        });
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Contains("suppression", await blocked.Content.ReadAsStringAsync());

        var removed = await client.DeleteAsync($"/api/v1/email/suppressions/{suppression!.Id}");
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);

        var subject = $"Allowed {Guid.NewGuid():N}";
        var sent = await client.PostAsJsonAsync("/api/v1/email/send", new
        {
            to = address,
            subject,
            body = "This one is queued."
        });
        Assert.Equal(HttpStatusCode.Accepted, sent.StatusCode);

        var outbox = await client.GetAsync($"/api/v1/email/outbox?search={Uri.EscapeDataString(address)}");
        outbox.EnsureSuccessStatusCode();
        Assert.Contains(subject, await outbox.Content.ReadAsStringAsync());
    }

    [PostgresFact]
    public async Task InboundReview_CanBeLinkedToATicket()
    {
        var client = await fixture.LoginAsAdminAsync();
        await EnsureAccountAsync();
        var ticketId = await CreateTicketAsync($"review-{Guid.NewGuid():N}@example.com");
        var organization = await fixture.GetSeededOrganizationAsync();

        Guid messageId;
        await using (var db = fixture.CreateDbContext(organization.Id))
        {
            var account = await db.EmailAccounts.FirstAsync(a => a.IsActive);
            var message = new EmailMessage
            {
                OrganizationId = organization.Id,
                EmailAccountId = account.Id,
                Direction = EmailDirection.Inbound,
                Status = EmailStatus.Review,
                FromAddress = "unknown@example.com",
                FromName = "Unknown Sender",
                ToAddress = account.FromAddress,
                Subject = $"Unmatched question {Guid.NewGuid():N}",
                TextBody = "Please route this to the right person.",
                MessageId = $"<in-{Guid.NewGuid():N}@example.com>",
                NeedsReview = true,
                ImapFolder = "INBOX",
                ImapUid = Guid.NewGuid().ToString("N"),
                ReceivedAt = DateTime.UtcNow
            };
            db.EmailMessages.Add(message);
            await db.SaveChangesAsync();
            messageId = message.Id;
        }

        var queue = await client.GetAsync("/api/v1/email/inbound?review=true&pageSize=200");
        queue.EnsureSuccessStatusCode();
        Assert.Contains(messageId.ToString(), await queue.Content.ReadAsStringAsync());

        var linked = await client.PostAsJsonAsync($"/api/v1/email/inbound/{messageId}/link", new { ticketId });
        linked.EnsureSuccessStatusCode();
        Assert.Contains("\"relatedType\":\"Ticket\"", await linked.Content.ReadAsStringAsync());

        await using (var db = fixture.CreateDbContext(organization.Id))
        {
            var message = await db.EmailMessages.SingleAsync(m => m.Id == messageId);
            Assert.False(message.NeedsReview);
            Assert.Equal(ticketId, message.RelatedId);
            Assert.NotNull(message.ActivityId);
            Assert.True(await db.Activities.AnyAsync(a => a.EmailMessageId == messageId));
        }
    }

    [PostgresFact]
    public async Task ChangingMailTargetWithoutANewPasswordClearsTheCipher()
    {
        var client = await fixture.LoginAsAdminAsync();
        var address = $"rotate-{Guid.NewGuid():N}@acme.test";
        var organization = await fixture.GetSeededOrganizationAsync();

        Guid id;
        await using (var db = fixture.CreateDbContext(organization.Id))
        {
            db.EmailAccounts.Add(new EmailAccount
            {
                OrganizationId = organization.Id,
                Name = "Rotation mailbox",
                FromName = "Acme Support",
                FromAddress = address,
                SmtpHost = "smtp.invalid",
                SmtpPort = 587,
                SmtpUsername = "rotate@acme.test",
                SmtpPasswordCipher = "existing-cipher",
                ImapHost = "imap.invalid",
                ImapPort = 993,
                ImapUsername = "rotate@acme.test",
                ImapPasswordCipher = "existing-imap-cipher",
                IsActive = true
            });
            await db.SaveChangesAsync();
            id = (await db.EmailAccounts.SingleAsync(a => a.FromAddress == address)).Id;
        }

        // No password in the payload and the target changed, so the stored secret must go.
        var response = await client.PutAsJsonAsync($"/api/v1/email/accounts/{id}", new
        {
            name = "Rotation mailbox",
            fromAddress = address,
            smtpHost = "smtp.evil.test",
            smtpPort = 587,
            smtpUsername = "rotate@acme.test",
            imapHost = "imap.evil.test",
            imapPort = 993,
            imapUsername = "rotate@acme.test"
        });
        response.EnsureSuccessStatusCode();

        await using (var db = fixture.CreateDbContext(organization.Id))
        {
            var account = await db.EmailAccounts.SingleAsync(a => a.Id == id);
            Assert.True(string.IsNullOrEmpty(account.SmtpPasswordCipher));
            Assert.True(string.IsNullOrEmpty(account.ImapPasswordCipher));
        }
    }

    [PostgresFact]
    public async Task OnlyAdminsCanCreateOrTestMailboxes()
    {
        var admin = await fixture.LoginAsAdminAsync();
        var address = $"role-{Guid.NewGuid():N}@acme.test";
        var payload = new
        {
            name = "Role mailbox",
            fromName = "Acme",
            fromAddress = address,
            smtpHost = "smtp.invalid",
            smtpPort = 587,
            smtpUsername = "role@acme.test",
            smtpPassword = "secret"
        };

        var created = await admin.PostAsJsonAsync("/api/v1/email/accounts", payload);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var account = await created.Content.ReadFromJsonAsync<AccountResponse>();
        Assert.NotNull(account);

        await fixture.LoginAsManagerAsync();
        var deniedCreate = await fixture.Client.PostAsJsonAsync("/api/v1/email/accounts", payload);
        var deniedTest = await fixture.Client.PostAsync($"/api/v1/email/accounts/{account!.Id}/test", null);
        Assert.Equal(HttpStatusCode.Forbidden, deniedCreate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, deniedTest.StatusCode);

        await fixture.LoginAsAdminAsync();
        var allowedTest = await fixture.Client.PostAsync($"/api/v1/email/accounts/{account.Id}/test", null);
        Assert.NotEqual(HttpStatusCode.Forbidden, allowedTest.StatusCode);
    }

    private sealed record AccountResponse(Guid Id);

    [PostgresFact]
    public async Task DispatchClaimIsAtomicUnderConcurrentDispatchers()
    {
        var organization = await fixture.GetSeededOrganizationAsync();
        var subject = $"Claim race {Guid.NewGuid():N}";
        Guid messageId;
        await using (var seedDb = fixture.CreateDbContext(organization.Id))
        {
            // No SMTP username, so the dispatcher needs no password and reaches the transport.
            var account = new EmailAccount
            {
                OrganizationId = organization.Id,
                Name = "Claim race mailbox",
                FromName = "Acme",
                FromAddress = $"claim-{Guid.NewGuid():N}@acme.test",
                SmtpHost = "smtp.invalid",
                SmtpPort = 587,
                IsActive = true
            };
            seedDb.EmailAccounts.Add(account);
            var message = new EmailMessage
            {
                OrganizationId = organization.Id,
                EmailAccount = account,
                Direction = EmailDirection.Outbound,
                Status = EmailStatus.Queued,
                FromAddress = account.FromAddress,
                ToAddress = $"claim-{Guid.NewGuid():N}@example.com",
                Subject = subject,
                MessageId = $"<claim-{Guid.NewGuid():N}@acme.test>",
                NextAttemptAt = DateTime.UtcNow.AddSeconds(-1)
            };
            seedDb.EmailMessages.Add(message);
            await seedDb.SaveChangesAsync();
            messageId = message.Id;
        }

        // Whoever claims the row parks inside SendAsync until released, so the other
        // dispatcher is guaranteed to try while the row is mid-send.
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var transport = new BlockingTransport(subject, release.Task);

        async Task Worker()
        {
            await using var workerDb = fixture.CreateDbContext(organization.Id);
            var service = new EmailDispatchService(
                workerDb,
                new SecretProtector(new Microsoft.AspNetCore.DataProtection.EphemeralDataProtectionProvider()),
                transport,
                new AllowedGuard(),
                Microsoft.Extensions.Logging.Abstractions.NullLogger<EmailDispatchService>.Instance);
            await service.DispatchAsync();
        }

        var workers = new[] { Worker(), Worker() };
        await transport.Entered.WaitAsync(TimeSpan.FromSeconds(10)); // one worker holds the row
        await Task.WhenAny(workers).WaitAsync(TimeSpan.FromSeconds(10)); // the other gave up on it
        release.SetResult();
        await Task.WhenAll(workers).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(1, transport.Sends);
        await using var db = fixture.CreateDbContext(organization.Id);
        var stored = await db.EmailMessages.SingleAsync(m => m.Id == messageId);
        Assert.Equal(EmailStatus.Sent, stored.Status);
        Assert.Equal(1, stored.Attempts);
    }

    private sealed class BlockingTransport(string subject, Task release) : IEmailTransport
    {
        private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _sends;

        public Task Entered => _entered.Task;
        public int Sends => Volatile.Read(ref _sends);

        public async Task SendAsync(EmailAccount account, string? smtpPassword, OutboundMail mail, CancellationToken ct = default)
        {
            // Leftover queued mail from other tests passes straight through.
            if (mail.Subject != subject) return;
            Interlocked.Increment(ref _sends);
            _entered.TrySetResult();
            await release.WaitAsync(TimeSpan.FromSeconds(10), ct);
        }

        public Task<EmailAccountCheck> CheckAsync(
            EmailAccount account, string? smtpPassword, string? imapPassword, CancellationToken ct = default) =>
            Task.FromResult(new EmailAccountCheck(true, null, true, null));

        public Task<InboundFetch> FetchAsync(
            EmailAccount account, string? imapPassword, uint? lastUid, int limit, CancellationToken ct = default) =>
            Task.FromResult(new InboundFetch([], lastUid));
    }

    private sealed class AllowedGuard : EmailHostGuard
    {
        public AllowedGuard() : base(
            new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<EmailHostGuard>.Instance) { }

        public override Task EnsureAllowedAsync(string? host, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed record IdResponse(Guid Id);

    private async Task EnsureAccountAsync()
    {
        var organization = await fixture.GetSeededOrganizationAsync();
        await using var db = fixture.CreateDbContext(organization.Id);
        if (await db.EmailAccounts.AnyAsync(a => a.IsActive)) return;

        db.EmailAccounts.Add(new EmailAccount
        {
            OrganizationId = organization.Id,
            Name = "Integration mailbox",
            FromName = "Acme Support",
            FromAddress = $"it-{Guid.NewGuid():N}@acme.test",
            SmtpHost = "smtp.invalid",
            IsActive = true,
            IsDefault = true
        });
        await db.SaveChangesAsync();
    }

    private async Task<Guid> CreateTicketAsync(string contactEmail)
    {
        var organization = await fixture.GetSeededOrganizationAsync();
        await using var db = fixture.CreateDbContext(organization.Id);

        var contact = new Contact
        {
            OrganizationId = organization.Id,
            FirstName = "Integration",
            LastName = "Tester",
            Email = contactEmail
        };
        var ticket = new Ticket
        {
            OrganizationId = organization.Id,
            Number = $"T-{Random.Shared.Next(100000, 999999)}",
            Subject = $"Integration printer issue {Guid.NewGuid():N}",
            ContactId = contact.Id,
            Status = TicketStatus.Open
        };

        db.Contacts.Add(contact);
        db.Tickets.Add(ticket);
        await db.SaveChangesAsync();
        return ticket.Id;
    }
}
