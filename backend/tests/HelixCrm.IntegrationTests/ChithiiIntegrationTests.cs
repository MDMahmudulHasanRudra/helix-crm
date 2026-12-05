using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using HelixCrm.Api.Common;
using HelixCrm.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace HelixCrm.IntegrationTests;

/// <summary>
/// The Chithii host contract end to end, over HTTP, against a real PostgreSQL database. The tests sign
/// requests with their own HMAC code on purpose: they must not share the implementation they check.
/// </summary>
[Collection("postgres")]
public class ChithiiIntegrationTests(HelixApiFixture fixture)
{
    private const string UserPassword = "Sso!Passw0rd-1";
    private const string Host = "Get Assist";

    // ---- helpers ---------------------------------------------------------------------------------------

    private static string Sign(string body, long unix, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes($"{unix}.{body}"))).ToLowerInvariant();
    }

    private static long Now(int plusSeconds = 0) => DateTimeOffset.UtcNow.ToUnixTimeSeconds() + plusSeconds;

    private static async Task<HttpResponseMessage> PostSignedAsync(HttpClient client, string path, object payload,
        long? unix = null, string secret = HelixApiFixture.HostSecret, string? signatureOverride = null)
    {
        var body = JsonSerializer.Serialize(payload);
        var timestamp = unix ?? Now();
        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        request.Headers.Add("X-GetAssist-Timestamp", timestamp.ToString());
        request.Headers.Add("X-GetAssist-Signature", signatureOverride ?? Sign(body, timestamp, secret));
        return await client.SendAsync(request);
    }

    private static string Unique(string prefix) => $"{prefix}_{Guid.NewGuid():N}";

    private sealed record Provisioned(Guid WorkspaceId, Guid ConnectionId, string ApiKey, string Customer, string Project);

    private async Task<Provisioned> ProvisionAsync(string? currency = "USD")
    {
        var customer = Unique("cust");
        var project = Unique("proj");
        var response = await PostSignedAsync(fixture.CreateClient(), "/api/v1/integrations/provision", new
        {
            hostPlatform = Host,
            hostCustomerId = customer,
            hostProjectId = project,
            customerName = "Northwind Retail " + customer[^6..],
            projectName = "Northwind Support",
            currency,
            contractVersion = "v1"
        });
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
        using var json = JsonDocument.Parse(text);
        var root = json.RootElement;
        return new Provisioned(
            root.GetProperty("workspaceId").GetGuid(),
            root.GetProperty("connectionId").GetGuid(),
            root.GetProperty("apiKey").GetString()!, customer, project);
    }

    private HttpClient KeyClient(string apiKey, bool bearer = false)
    {
        var client = fixture.CreateClient();
        if (bearer) client.DefaultRequestHeaders.Add("Authorization", $"Bearer {apiKey}");
        else client.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
        return client;
    }

    private async Task<User> AddUserAsync(Guid organizationId, string role = Roles.Admin)
    {
        var user = new User
        {
            OrganizationId = organizationId,
            Email = $"{Guid.NewGuid():N}@sso.test",
            FirstName = "Sso",
            LastName = "Tester",
            Role = role,
            PasswordHash = PasswordHasher.Hash(UserPassword)
        };
        await using var db = fixture.CreateDbContext(organizationId);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task<Contact> AddContactAsync(Guid organizationId, string first, string last, string? phone = null,
        string? mobile = null, string? email = null, Guid? accountId = null, Guid? ownerId = null)
    {
        var contact = new Contact
        {
            OrganizationId = organizationId,
            FirstName = first,
            LastName = last,
            Phone = phone,
            Mobile = mobile,
            Email = email,
            AccountId = accountId,
            OwnerId = ownerId,
            TagsJson = "[\"vip\",\"renewal\"]"
        };
        await using var db = fixture.CreateDbContext(organizationId);
        db.Contacts.Add(contact);
        await db.SaveChangesAsync();
        return contact;
    }

    private static string NewSubject() => Guid.NewGuid().ToString("N");

    // ---- signature, replay and provisioning ------------------------------------------------------------

    [PostgresFact]
    public async Task Provision_RefusesMissingBadExpiredAndReplayedSignatures()
    {
        var client = fixture.CreateClient();
        var payload = new { hostPlatform = Host, hostCustomerId = Unique("c"), hostProjectId = Unique("p") };

        var missing = await client.PostAsJsonAsync("/api/v1/integrations/provision", payload);
        Assert.Equal(HttpStatusCode.Unauthorized, missing.StatusCode);

        var bad = await PostSignedAsync(client, "/api/v1/integrations/provision", payload, signatureOverride: new string('a', 64));
        Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);

        var wrongSecret = await PostSignedAsync(client, "/api/v1/integrations/provision", payload, secret: "some-other-secret-value-00000000000");
        Assert.Equal(HttpStatusCode.Unauthorized, wrongSecret.StatusCode);

        var expired = await PostSignedAsync(client, "/api/v1/integrations/provision", payload, unix: Now(-600));
        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);

        var early = await PostSignedAsync(client, "/api/v1/integrations/provision", payload, unix: Now(600));
        Assert.Equal(HttpStatusCode.Unauthorized, early.StatusCode);

        // None of the refusals created anything.
        await using (var db = fixture.CreateDbContext(Guid.Empty))
            Assert.False(await db.HostConnections.AnyAsync(c => c.HostCustomerId == payload.hostCustomerId));

        // A valid request is accepted once; the very same bytes with the same signature are a replay.
        var body = JsonSerializer.Serialize(payload);
        var timestamp = Now();
        var signature = Sign(body, timestamp, HelixApiFixture.HostSecret);
        HttpRequestMessage Build()
        {
            var r = new HttpRequestMessage(HttpMethod.Post, "/api/v1/integrations/provision")
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
            r.Headers.Add("X-GetAssist-Timestamp", timestamp.ToString());
            r.Headers.Add("X-GetAssist-Signature", signature);
            return r;
        }

        var first = await client.SendAsync(Build());
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var replay = await client.SendAsync(Build());
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
    }

    [PostgresFact]
    public async Task Provision_ReturnsKeyOnce_AndIsIdempotentOnTheHostProject()
    {
        var customer = Unique("cust");
        var project = Unique("proj");
        var payload = new
        {
            hostPlatform = Host,
            hostCustomerId = customer,
            hostProjectId = project,
            customerName = "Idem Co " + customer[^5..],
            currency = "bdt"
        };

        var first = await PostSignedAsync(fixture.CreateClient(), "/api/v1/integrations/provision", payload);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Contains("no-store", first.Headers.CacheControl?.ToString() ?? "");
        using var firstJson = JsonDocument.Parse(await first.Content.ReadAsStringAsync());
        var a = firstJson.RootElement;
        var key = a.GetProperty("apiKey").GetString()!;
        Assert.StartsWith("hxk_", key);
        Assert.Equal("v1", a.GetProperty("apiContractVersion").GetString());
        Assert.Equal("Active", a.GetProperty("status").GetString());
        var workspaceId = a.GetProperty("workspaceId").GetGuid();
        Assert.Equal(workspaceId, a.GetProperty("tenantId").GetGuid());

        var second = await PostSignedAsync(fixture.CreateClient(), "/api/v1/integrations/provision", payload, unix: Now(1));
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        using var secondJson = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
        var b = secondJson.RootElement;
        Assert.Equal(workspaceId, b.GetProperty("workspaceId").GetGuid());
        Assert.Equal(a.GetProperty("connectionId").GetGuid(), b.GetProperty("connectionId").GetGuid());
        Assert.Equal(JsonValueKind.Null, b.GetProperty("apiKey").ValueKind);

        await using var db = fixture.CreateDbContext(workspaceId);
        Assert.Equal(1, await db.HostConnections.CountAsync(c => c.HostCustomerId == customer && c.HostProjectId == project));
        Assert.Equal(1, await db.Organizations.CountAsync(o => o.Id == workspaceId));
        Assert.Equal(1, await db.IntegrationApiKeys.CountAsync(k => k.OrganizationId == workspaceId));
        var org = await db.Organizations.SingleAsync(o => o.Id == workspaceId);
        Assert.Equal("BDT", org.Currency);
        // A new workspace is usable at once: it has a default pipeline with stages. It has no users.
        Assert.True(await db.Pipelines.AnyAsync(p => p.IsDefault));
        Assert.False(await db.Users.IgnoreQueryFilters().AnyAsync(u => u.OrganizationId == workspaceId));
    }

    [PostgresFact]
    public async Task ApiKey_IsStoredAsHashOnly()
    {
        var provisioned = await ProvisionAsync();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(provisioned.ApiKey))).ToLowerInvariant();

        await using var db = fixture.CreateDbContext(provisioned.WorkspaceId);
        var row = await db.IntegrationApiKeys.SingleAsync(k => k.OrganizationId == provisioned.WorkspaceId);
        Assert.Equal(hash, row.KeyHash);
        Assert.NotEqual(provisioned.ApiKey, row.KeyHash);
        Assert.Equal(provisioned.ApiKey.Split('_')[1], row.KeyPrefix);

        // The raw key appears in no column of any integration table.
        await using var conn = new Npgsql.NpgsqlConnection(fixture.ConnectionString);
        await conn.OpenAsync();
        foreach (var table in new[] { "IntegrationApiKeys", "HostConnections", "HostLaunchCodes", "HostIdentityLinks" })
        {
            await using var cmd = new Npgsql.NpgsqlCommand($"SELECT count(*) FROM \"{table}\" t WHERE t::text LIKE @needle", conn);
            cmd.Parameters.AddWithValue("needle", $"%{provisioned.ApiKey}%");
            Assert.Equal(0L, (long)(await cmd.ExecuteScalarAsync())!);
        }
    }

    // ---- reading with the key --------------------------------------------------------------------------

    [PostgresFact]
    public async Task Reads_RequireAValidKey_AndAcceptBearerOrXApiKey()
    {
        var provisioned = await ProvisionAsync();
        await AddContactAsync(provisioned.WorkspaceId, "Amina", "Rahman", email: "amina@example.com");

        var anonymous = await fixture.CreateClient().GetAsync("/api/v1/integrations/contacts/search?pageSize=1");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var wrong = await KeyClient("hxk_aaaaaaaaaa_" + new string('b', 40)).GetAsync("/api/v1/integrations/contacts/search?pageSize=1");
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);

        // An ordinary CRM sign-in is not a host key.
        var admin = await fixture.LoginAsAdminAsync();
        Assert.NotNull(admin);
        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.CreateClient().GetAsync("/api/v1/integrations/contacts/search")).StatusCode);

        foreach (var bearer in new[] { false, true })
        {
            var ok = await KeyClient(provisioned.ApiKey, bearer).GetAsync("/api/v1/integrations/contacts/search?pageSize=1");
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
            using var page = JsonDocument.Parse(await ok.Content.ReadAsStringAsync());
            Assert.Equal(1, page.RootElement.GetProperty("totalCount").GetInt32());
            Assert.Equal(1, page.RootElement.GetProperty("page").GetInt32());
            Assert.Equal(1, page.RootElement.GetProperty("pageSize").GetInt32());
            Assert.Single(page.RootElement.GetProperty("items").EnumerateArray());
        }

        var status = await KeyClient(provisioned.ApiKey).GetAsync("/api/v1/integrations/status");
        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
        using var statusJson = JsonDocument.Parse(await status.Content.ReadAsStringAsync());
        Assert.Equal("Active", statusJson.RootElement.GetProperty("status").GetString());
        Assert.Equal("v1", statusJson.RootElement.GetProperty("apiContractVersion").GetString());
        Assert.Equal(provisioned.WorkspaceId, statusJson.RootElement.GetProperty("workspaceId").GetGuid());
    }

    [PostgresFact]
    public async Task AKey_NeverReadsAnotherWorkspace()
    {
        var a = await ProvisionAsync();
        var b = await ProvisionAsync();
        var secretName = Unique("Hidden");
        var inB = await AddContactAsync(b.WorkspaceId, secretName, "OnlyInB", phone: "+8801711000222", email: "b@only.test");

        // A deal and an activity that belong to B's contact.
        await using (var db = fixture.CreateDbContext(b.WorkspaceId))
        {
            var pipeline = await db.Pipelines.Include(p => p.Stages).FirstAsync(p => p.IsDefault);
            db.Deals.Add(new Deal
            {
                OrganizationId = b.WorkspaceId, Name = "B secret deal", Amount = 100m, PipelineId = pipeline.Id,
                StageId = pipeline.Stages.First().Id, PrimaryContactId = inB.Id
            });
            db.Activities.Add(new Activity
            {
                OrganizationId = b.WorkspaceId, Type = ActivityType.Note, Subject = "B secret note",
                RelatedType = EntityTypes.Contact, RelatedId = inB.Id
            });
            await db.SaveChangesAsync();
        }

        var clientA = KeyClient(a.ApiKey);
        var byName = await (await clientA.GetAsync($"/api/v1/integrations/contacts/search?q={secretName}")).Content.ReadAsStringAsync();
        Assert.DoesNotContain(secretName, byName);
        var byPhone = await (await clientA.GetAsync("/api/v1/integrations/contacts/search?phone=8801711000222")).Content.ReadAsStringAsync();
        Assert.DoesNotContain(secretName, byPhone);
        var byEmail = await (await clientA.GetAsync("/api/v1/integrations/contacts/search?email=b@only.test")).Content.ReadAsStringAsync();
        Assert.DoesNotContain(secretName, byEmail);

        foreach (var suffix in new[] { "", "/deals", "/activities" })
        {
            var cross = await clientA.GetAsync($"/api/v1/integrations/contacts/{inB.Id}{suffix}");
            Assert.Equal(HttpStatusCode.NotFound, cross.StatusCode);
        }

        // B's own key does see them, so the 404s above are isolation and not a broken route.
        var clientB = KeyClient(b.ApiKey);
        Assert.Equal(HttpStatusCode.OK, (await clientB.GetAsync($"/api/v1/integrations/contacts/{inB.Id}")).StatusCode);
        var deals = await (await clientB.GetAsync($"/api/v1/integrations/contacts/{inB.Id}/deals")).Content.ReadAsStringAsync();
        Assert.Contains("B secret deal", deals);
        var byPhoneB = await (await clientB.GetAsync("/api/v1/integrations/contacts/search?phone=8801711000222")).Content.ReadAsStringAsync();
        Assert.Contains(secretName, byPhoneB);
    }

    [PostgresFact]
    public async Task PhoneSearch_MatchesDigitsOnly_AcrossFormats()
    {
        var p = await ProvisionAsync();
        var us = await AddContactAsync(p.WorkspaceId, "Una", "Format", phone: "+1 (415) 555-1000");
        var bd = await AddContactAsync(p.WorkspaceId, "Bela", "Mobile", mobile: "01711-000 222");
        var other = await AddContactAsync(p.WorkspaceId, "Omar", "Different", phone: "+1 (415) 555-1001");
        // Same last four digits, different number: a short tail would wrongly match it.
        var lookalike = await AddContactAsync(p.WorkspaceId, "Lena", "Lookalike", phone: "+1 (212) 999-1000");
        var client = KeyClient(p.ApiKey);

        async Task<HashSet<Guid>> Search(string query)
        {
            var response = await client.GetAsync($"/api/v1/integrations/contacts/search?{query}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToHashSet();
        }

        // However the number is typed, the digits decide.
        foreach (var typed in new[] { "14155551000", "%2B1%20(415)%20555-1000", "415-555-1000", "(415)%20555%201000", "%2B14155551000" })
        {
            var hits = await Search($"phone={typed}");
            Assert.Contains(us.Id, hits);
            Assert.DoesNotContain(other.Id, hits);
            Assert.DoesNotContain(lookalike.Id, hits);
        }

        // A number in the Mobile field is found too, with or without the country code.
        Assert.Contains(bd.Id, await Search("phone=01711000222"));
        Assert.Contains(bd.Id, await Search("phone=%2B8801711000222"));

        // Digits not at the END of the stored number do not match.
        Assert.DoesNotContain(us.Id, await Search("phone=4155551"));
        Assert.Empty(await Search("phone=9999999999"));

        // Too short or no digits at all is refused rather than matching half the book.
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/integrations/contacts/search?phone=123")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/integrations/contacts/search?phone=call-me")).StatusCode);
    }

    [PostgresFact]
    public async Task ContactDetail_DealsAndActivities_UseTheRealRecords()
    {
        var p = await ProvisionAsync();
        Guid ownerId;
        Guid accountId;
        await using (var db = fixture.CreateDbContext(p.WorkspaceId))
        {
            var owner = new User
            {
                OrganizationId = p.WorkspaceId, Email = $"{Guid.NewGuid():N}@owner.test", FirstName = "Olive", LastName = "Owner",
                PasswordHash = "x", Role = Roles.Rep
            };
            var account = new Account { OrganizationId = p.WorkspaceId, Name = "Acme Corporation", Status = "Strategic" };
            db.Users.Add(owner);
            db.Accounts.Add(account);
            await db.SaveChangesAsync();
            ownerId = owner.Id;
            accountId = account.Id;
        }

        var contact = await AddContactAsync(p.WorkspaceId, "Casey", "Doe", phone: "+1 (415) 555-1000", mobile: "+1 415 555 2000",
            email: "casey@acme.test", accountId: accountId, ownerId: ownerId);

        await using (var db = fixture.CreateDbContext(p.WorkspaceId))
        {
            var pipeline = await db.Pipelines.Include(x => x.Stages).FirstAsync(x => x.IsDefault);
            var stageId = pipeline.Stages.OrderBy(s => s.SortOrder).Skip(2).First().Id;
            db.Deals.AddRange(
                new Deal
                {
                    OrganizationId = p.WorkspaceId, Name = "Renewal 2027", Amount = 12000m, Currency = "USD", PipelineId = pipeline.Id,
                    StageId = stageId, PrimaryContactId = contact.Id, AccountId = accountId,
                    ExpectedCloseDate = new DateTime(2027, 3, 1, 0, 0, 0, DateTimeKind.Utc)
                },
                new Deal
                {
                    OrganizationId = p.WorkspaceId, Name = "Account-wide upsell", Amount = 500m, Currency = "JPY", PipelineId = pipeline.Id,
                    StageId = stageId, AccountId = accountId
                },
                new Deal
                {
                    OrganizationId = p.WorkspaceId, Name = "Unrelated", Amount = 1m, PipelineId = pipeline.Id, StageId = stageId
                });
            for (var i = 0; i < 3; i++)
                db.Activities.Add(new Activity
                {
                    OrganizationId = p.WorkspaceId, Type = i == 0 ? ActivityType.Call : ActivityType.Note, Subject = $"Touch {i}",
                    Body = new string('x', 600), RelatedType = EntityTypes.Contact, RelatedId = contact.Id,
                    CreatedAt = DateTime.UtcNow.AddDays(-3 + i)
                });
            // Somebody else's activity must not appear.
            db.Activities.Add(new Activity
            {
                OrganizationId = p.WorkspaceId, Type = ActivityType.Note, Subject = "Not this contact",
                RelatedType = EntityTypes.Contact, RelatedId = Guid.NewGuid()
            });
            await db.SaveChangesAsync();
        }

        var client = KeyClient(p.ApiKey);

        using (var detail = JsonDocument.Parse(await client.GetStringAsync($"/api/v1/integrations/contacts/{contact.Id}")))
        {
            var d = detail.RootElement;
            Assert.Equal("Casey Doe", d.GetProperty("name").GetString());
            Assert.Equal("Acme Corporation", d.GetProperty("company").GetString());
            Assert.Equal("Strategic", d.GetProperty("accountStatus").GetString());
            Assert.Equal("Olive Owner", d.GetProperty("owner").GetProperty("name").GetString());
            Assert.Equal(new[] { "casey@acme.test" }, d.GetProperty("emails").EnumerateArray().Select(e => e.GetString()).ToArray());
            Assert.Equal(2, d.GetProperty("phones").GetArrayLength());
            Assert.Equal(new[] { "vip", "renewal" }, d.GetProperty("tags").EnumerateArray().Select(e => e.GetString()).ToArray());
            Assert.NotEqual(JsonValueKind.Null, d.GetProperty("lastActivityAt").ValueKind);
        }

        using (var deals = JsonDocument.Parse(await client.GetStringAsync($"/api/v1/integrations/contacts/{contact.Id}/deals")))
        {
            var items = deals.RootElement.GetProperty("items").EnumerateArray().ToList();
            Assert.Equal(2, items.Count);
            Assert.DoesNotContain(items, i => i.GetProperty("title").GetString() == "Unrelated");
            var renewal = items.Single(i => i.GetProperty("title").GetString() == "Renewal 2027");
            Assert.Equal("12000.00", renewal.GetProperty("amount").GetString());
            Assert.Equal(1200000L, renewal.GetProperty("amountMinor").GetInt64());
            Assert.Equal("USD", renewal.GetProperty("currency").GetString());
            Assert.Equal("Open", renewal.GetProperty("status").GetString());
            Assert.Equal("primaryContact", renewal.GetProperty("relation").GetString());
            Assert.StartsWith("2027-03-01", renewal.GetProperty("expectedCloseDate").GetString());
            Assert.False(string.IsNullOrEmpty(renewal.GetProperty("stage").GetString()));
            var upsell = items.Single(i => i.GetProperty("title").GetString() == "Account-wide upsell");
            Assert.Equal("account", upsell.GetProperty("relation").GetString());
            // A currency without minor units is not multiplied.
            Assert.Equal(500L, upsell.GetProperty("amountMinor").GetInt64());
        }

        using (var acts = JsonDocument.Parse(await client.GetStringAsync($"/api/v1/integrations/contacts/{contact.Id}/activities?limit=2")))
        {
            var items = acts.RootElement.GetProperty("items").EnumerateArray().ToList();
            Assert.Equal(2, items.Count);
            Assert.Equal("Touch 2", items[0].GetProperty("subject").GetString());
            Assert.True(items[0].GetProperty("summary").GetString()!.Length <= 241);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/integrations/contacts/{Guid.NewGuid()}")).StatusCode);
        // Limits are clamped, not trusted.
        using var clamped = JsonDocument.Parse(await client.GetStringAsync("/api/v1/integrations/contacts/search?pageSize=100000"));
        Assert.Equal(50, clamped.RootElement.GetProperty("pageSize").GetInt32());
    }

    // ---- connection life cycle -------------------------------------------------------------------------

    [PostgresFact]
    public async Task HostPauseResumeAndKeyReplacement_ControlTheKey()
    {
        var p = await ProvisionAsync();
        var who = new { hostPlatform = Host, hostCustomerId = p.Customer, hostProjectId = p.Project };
        var search = "/api/v1/integrations/contacts/search?pageSize=1";
        Assert.Equal(HttpStatusCode.OK, (await KeyClient(p.ApiKey).GetAsync(search)).StatusCode);

        var pause = await PostSignedAsync(fixture.CreateClient(), "/api/v1/integrations/connection/pause", who);
        Assert.Equal(HttpStatusCode.OK, pause.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await KeyClient(p.ApiKey).GetAsync(search)).StatusCode);

        var resume = await PostSignedAsync(fixture.CreateClient(), "/api/v1/integrations/connection/resume", who, unix: Now(1));
        Assert.Equal(HttpStatusCode.OK, resume.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await KeyClient(p.ApiKey).GetAsync(search)).StatusCode);

        var replaced = await PostSignedAsync(fixture.CreateClient(), "/api/v1/integrations/connection/key", who, unix: Now(2));
        Assert.Equal(HttpStatusCode.OK, replaced.StatusCode);
        using var json = JsonDocument.Parse(await replaced.Content.ReadAsStringAsync());
        var newKey = json.RootElement.GetProperty("apiKey").GetString()!;
        Assert.NotEqual(p.ApiKey, newKey);
        Assert.Equal(HttpStatusCode.Unauthorized, (await KeyClient(p.ApiKey).GetAsync(search)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await KeyClient(newKey).GetAsync(search)).StatusCode);

        // A project the host never provisioned cannot be paused.
        var unknown = await PostSignedAsync(fixture.CreateClient(), "/api/v1/integrations/connection/pause",
            new { hostPlatform = Host, hostCustomerId = Unique("x"), hostProjectId = Unique("y") }, unix: Now(3));
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [PostgresFact]
    public async Task WorkspaceAdmin_CanDisableRevokeAndManageKeys_AndOthersCannot()
    {
        var p = await ProvisionAsync();
        var admin = await AddUserAsync(p.WorkspaceId);
        var rep = await AddUserAsync(p.WorkspaceId, Roles.Rep);

        var repClient = fixture.CreateClient();
        (await repClient.PostAsJsonAsync("/api/v1/auth/login", new { email = rep.Email, password = UserPassword })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await repClient.GetAsync("/api/v1/integration/status")).StatusCode);

        var adminClient = fixture.CreateClient();
        (await adminClient.PostAsJsonAsync("/api/v1/auth/login", new { email = admin.Email, password = UserPassword })).EnsureSuccessStatusCode();
        using (var status = JsonDocument.Parse(await adminClient.GetStringAsync("/api/v1/integration/status")))
        {
            Assert.True(status.RootElement.GetProperty("connected").GetBoolean());
            Assert.Equal("Active", status.RootElement.GetProperty("status").GetString());
            Assert.Equal(1, status.RootElement.GetProperty("activeApiKeys").GetInt32());
            // The status never carries a key or its hash.
            Assert.DoesNotContain(p.ApiKey, status.RootElement.GetRawText());
        }

        var created = await adminClient.PostAsJsonAsync("/api/v1/integration/api-keys", new { name = "Reporting" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdJson = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var extraKey = createdJson.RootElement.GetProperty("key").GetString()!;
        var extraId = createdJson.RootElement.GetProperty("client").GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.OK, (await KeyClient(extraKey).GetAsync("/api/v1/integrations/contacts/search")).StatusCode);

        var bad = await adminClient.PostAsJsonAsync("/api/v1/integration/api-keys", new { name = "Bad", scopes = new[] { "contacts.write" } });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await adminClient.DeleteAsync($"/api/v1/integration/api-keys/{extraId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await KeyClient(extraKey).GetAsync("/api/v1/integrations/contacts/search")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await adminClient.PostAsync("/api/v1/integration/disable", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await KeyClient(p.ApiKey).GetAsync("/api/v1/integrations/contacts/search")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await adminClient.PostAsJsonAsync("/api/v1/integration/reconnect", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await KeyClient(p.ApiKey).GetAsync("/api/v1/integrations/contacts/search")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await adminClient.PostAsync("/api/v1/integration/revoke", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await KeyClient(p.ApiKey).GetAsync("/api/v1/integrations/contacts/search")).StatusCode);
        // Revoked is final: only a fresh provisioning gives a new key.
        Assert.Equal(HttpStatusCode.Conflict, (await adminClient.PostAsJsonAsync("/api/v1/integration/reconnect", new { })).StatusCode);
    }

    // ---- single sign-in --------------------------------------------------------------------------------

    private static readonly Regex LaunchPath = new(@"^/sso/launch#code=[A-Za-z0-9_-]{16,128}$");

    private async Task<(string Mode, string Code)> LaunchAsync(Provisioned p, string subject, string? returnPath = "/contacts",
        long? unix = null)
    {
        var response = await PostSignedAsync(fixture.CreateClient(), "/api/v1/integrations/sso/launch", new
        {
            hostPlatform = Host, hostCustomerId = p.Customer, hostProjectId = p.Project,
            subject, displayName = "Rudra", returnPath
        }, unix);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
        using var json = JsonDocument.Parse(text);
        var path = json.RootElement.GetProperty("launchPath").GetString()!;
        Assert.Matches(LaunchPath, path);
        Assert.True(json.RootElement.GetProperty("expiresAtUtc").GetDateTime() > DateTime.UtcNow);
        return (json.RootElement.GetProperty("mode").GetString()!, path[(path.IndexOf("code=", StringComparison.Ordinal) + 5)..]);
    }

    [PostgresFact]
    public async Task Sso_LinkOnce_ThenSignIn_CreatesNobody_AndCodesAreSingleUse()
    {
        var p = await ProvisionAsync();
        var user = await AddUserAsync(p.WorkspaceId);
        var subject = NewSubject();
        async Task<int> UserCount()
        {
            await using var db = fixture.CreateDbContext(p.WorkspaceId);
            return await db.Users.IgnoreQueryFilters().CountAsync(u => u.OrganizationId == p.WorkspaceId);
        }
        var before = await UserCount();

        // First time: an unknown person gets a LINK code, and presenting it signs nobody in.
        var (mode, linkCode) = await LaunchAsync(p, subject);
        Assert.Equal("link", mode);
        var browser = fixture.CreateClient();
        var presented = await browser.PostAsJsonAsync("/api/v1/integrations/sso/exchange", new { code = linkCode });
        Assert.Equal(HttpStatusCode.OK, presented.StatusCode);
        using (var json = JsonDocument.Parse(await presented.Content.ReadAsStringAsync()))
        {
            Assert.True(json.RootElement.GetProperty("linkRequired").GetBoolean());
            Assert.False(json.RootElement.GetProperty("signedIn").GetBoolean());
            Assert.Equal("/contacts", json.RootElement.GetProperty("returnPath").GetString());
        }
        Assert.False(presented.Headers.Contains("Set-Cookie"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await browser.GetAsync("/api/v1/auth/me")).StatusCode);

        // Linking needs the person to sign in to the CRM themselves, as a member of THIS workspace.
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await fixture.CreateClient().PostAsJsonAsync("/api/v1/integrations/sso/link", new { code = linkCode })).StatusCode);
        var stranger = fixture.CreateClient();
        (await stranger.PostAsJsonAsync("/api/v1/auth/login", new { email = "avery@helixcrm.dev", password = "Admin@123" })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden,
            (await stranger.PostAsJsonAsync("/api/v1/integrations/sso/link", new { code = linkCode })).StatusCode);

        (await browser.PostAsJsonAsync("/api/v1/auth/login", new { email = user.Email, password = UserPassword })).EnsureSuccessStatusCode();
        var linked = await browser.PostAsJsonAsync("/api/v1/integrations/sso/link", new { code = linkCode });
        Assert.Equal(HttpStatusCode.OK, linked.StatusCode);
        // The link code is spent.
        Assert.Equal(HttpStatusCode.BadRequest,
            (await browser.PostAsJsonAsync("/api/v1/integrations/sso/link", new { code = linkCode })).StatusCode);

        // Next time the same person gets a SIGN-IN code, which becomes a normal session exactly once.
        var (mode2, signInCode) = await LaunchAsync(p, subject, unix: Now(1));
        Assert.Equal("signIn", mode2);
        var fresh = fixture.CreateClient();
        var exchanged = await fresh.PostAsJsonAsync("/api/v1/integrations/sso/exchange", new { code = signInCode });
        Assert.Equal(HttpStatusCode.OK, exchanged.StatusCode);
        Assert.Contains(exchanged.Headers.GetValues("Set-Cookie"),
            c => c.StartsWith("helix_token=") && c.Contains("httponly", StringComparison.OrdinalIgnoreCase));
        using (var json = JsonDocument.Parse(await exchanged.Content.ReadAsStringAsync()))
            Assert.True(json.RootElement.GetProperty("signedIn").GetBoolean());
        using (var me = JsonDocument.Parse(await fresh.GetStringAsync("/api/v1/auth/me")))
        {
            Assert.Equal(user.Email, me.RootElement.GetProperty("user").GetProperty("email").GetString());
            Assert.Equal(p.WorkspaceId, me.RootElement.GetProperty("organization").GetProperty("id").GetGuid());
        }
        var replay = await fixture.CreateClient().PostAsJsonAsync("/api/v1/integrations/sso/exchange", new { code = signInCode });
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);

        // Nobody was created along the way, and only the code's hash is stored.
        Assert.Equal(before, await UserCount());
        await using var db = fixture.CreateDbContext(p.WorkspaceId);
        Assert.DoesNotContain(await db.HostLaunchCodes.ToListAsync(), c => c.CodeHash == signInCode || c.CodeHash == linkCode);
    }

    [PostgresFact]
    public async Task Sso_ExpiredCodes_AreRefused_AndALapsedAccountFallsBackToLinking()
    {
        var p = await ProvisionAsync();
        var user = await AddUserAsync(p.WorkspaceId);
        var subject = NewSubject();

        // Link the person.
        var (_, linkCode) = await LaunchAsync(p, subject);
        var browser = fixture.CreateClient();
        (await browser.PostAsJsonAsync("/api/v1/auth/login", new { email = user.Email, password = UserPassword })).EnsureSuccessStatusCode();
        (await browser.PostAsJsonAsync("/api/v1/integrations/sso/link", new { code = linkCode })).EnsureSuccessStatusCode();

        // A sign-in code that has outlived its two minutes is dead, even though it was never used.
        var (_, expiring) = await LaunchAsync(p, subject, unix: Now(1));
        await using (var db = fixture.CreateDbContext(p.WorkspaceId))
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE \"HostLaunchCodes\" SET \"ExpiresAt\" = now() - interval '1 second' WHERE \"UsedAt\" IS NULL AND \"OrganizationId\" = {0}",
                p.WorkspaceId);
        }
        var late = await fixture.CreateClient().PostAsJsonAsync("/api/v1/integrations/sso/exchange", new { code = expiring });
        Assert.Equal(HttpStatusCode.BadRequest, late.StatusCode);
        Assert.False(late.Headers.Contains("Set-Cookie"));

        // A code that was never issued, or is not even a code.
        foreach (var junk in new[] { "", "short", new string('A', 43), new string('z', 500) })
            Assert.Equal(HttpStatusCode.BadRequest,
                (await fixture.CreateClient().PostAsJsonAsync("/api/v1/integrations/sso/exchange", new { code = junk })).StatusCode);

        // When the linked account is deactivated, the host is sent back to linking, never signed in.
        await using (var db = fixture.CreateDbContext(p.WorkspaceId))
        {
            var row = await db.Users.SingleAsync(u => u.Id == user.Id);
            row.IsActive = false;
            await db.SaveChangesAsync();
        }
        var (mode, code) = await LaunchAsync(p, subject, unix: Now(2));
        Assert.Equal("link", mode);
        var attempt = await fixture.CreateClient().PostAsJsonAsync("/api/v1/integrations/sso/exchange", new { code });
        Assert.False(attempt.Headers.Contains("Set-Cookie"));
    }

    [PostgresFact]
    public async Task Sso_SignedLaunch_IsValidated()
    {
        var p = await ProvisionAsync();
        var path = "/api/v1/integrations/sso/launch";
        var good = new { hostPlatform = Host, hostCustomerId = p.Customer, hostProjectId = p.Project, subject = NewSubject() };

        Assert.Equal(HttpStatusCode.Unauthorized, (await fixture.CreateClient().PostAsJsonAsync(path, good)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await PostSignedAsync(fixture.CreateClient(), path, good, secret: "not-the-shared-secret-000000000000000")).StatusCode);

        // A subject must be a pseudonymous token, not an email or a user id with punctuation.
        foreach (var subject in new[] { "short", "has spaces in it 1234567", "a@b.test_____________", new string('a', 129) })
            Assert.Equal(HttpStatusCode.BadRequest,
                (await PostSignedAsync(fixture.CreateClient(), path, good with { subject = subject }, unix: Now(1))).StatusCode);

        // A project the host never connected, and a paused connection, both refuse.
        var unknown = new { hostPlatform = Host, hostCustomerId = Unique("c"), hostProjectId = Unique("p"), subject = NewSubject() };
        Assert.Equal(HttpStatusCode.Forbidden, (await PostSignedAsync(fixture.CreateClient(), path, unknown, unix: Now(2))).StatusCode);

        var who = new { hostPlatform = Host, hostCustomerId = p.Customer, hostProjectId = p.Project };
        (await PostSignedAsync(fixture.CreateClient(), "/api/v1/integrations/connection/pause", who, unix: Now(3))).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Forbidden, (await PostSignedAsync(fixture.CreateClient(), path, good, unix: Now(4))).StatusCode);

        // The return path stays inside this app.
        (await PostSignedAsync(fixture.CreateClient(), "/api/v1/integrations/connection/resume", who, unix: Now(5))).EnsureSuccessStatusCode();
        foreach (var evil in new[] { "//evil.test/x", "https://evil.test", "/\\evil.test", "/login", "/sso/launch" })
        {
            var (_, code) = await LaunchAsync(p, NewSubject(), evil);
            var info = await fixture.CreateClient().PostAsJsonAsync("/api/v1/integrations/sso/exchange", new { code });
            using var json = JsonDocument.Parse(await info.Content.ReadAsStringAsync());
            Assert.Equal("/dashboard", json.RootElement.GetProperty("returnPath").GetString());
        }
    }

    // ---- same login: members created on first launch -------------------------------------------------

    private async Task<Provisioned> ProvisionWithPolicyAsync(bool autoProvision, string? signInUrl = "https://app.chithii.com/apps/helix/continue")
    {
        var customer = Unique("cust");
        var project = Unique("proj");
        var response = await PostSignedAsync(fixture.CreateClient(), "/api/v1/integrations/provision", new
        {
            hostPlatform = Host, hostCustomerId = customer, hostProjectId = project, customerName = "Auto " + customer[^6..],
            autoProvisionMembers = autoProvision, hostSignInUrl = signInUrl, contractVersion = "v1"
        });
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
        using var json = JsonDocument.Parse(text);
        return new Provisioned(json.RootElement.GetProperty("workspaceId").GetGuid(),
            json.RootElement.GetProperty("connectionId").GetGuid(), json.RootElement.GetProperty("apiKey").GetString()!, customer, project);
    }

    private async Task<(string Mode, string Code)> AutoLaunchAsync(Provisioned p, string subject, string? email, string role = "MEMBER",
        bool autoProvision = true, string name = "Nadia Karim")
    {
        var response = await PostSignedAsync(fixture.CreateClient(), "/api/v1/integrations/sso/launch", new
        {
            hostPlatform = Host, hostCustomerId = p.Customer, hostProjectId = p.Project, subject, displayName = name,
            returnPath = "/contacts", email, role, autoProvision,
            requestId = Guid.NewGuid() // unknown to the server; keeps two identical launches from being one replayed request
        });
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, text);
        using var json = JsonDocument.Parse(text);
        var path = json.RootElement.GetProperty("launchPath").GetString()!;
        return (json.RootElement.GetProperty("mode").GetString()!, path[(path.IndexOf("code=", StringComparison.Ordinal) + 5)..]);
    }

    private async Task<List<User>> UsersOf(Guid organizationId)
    {
        await using var db = fixture.CreateDbContext(organizationId);
        return await db.Users.IgnoreQueryFilters().Where(u => u.OrganizationId == organizationId).ToListAsync();
    }

    [PostgresFact]
    public async Task AutoProvision_CreatesExactlyOneUserOnFirstLaunch_AndReusesItAfter()
    {
        var p = await ProvisionWithPolicyAsync(true);
        var subject = NewSubject();
        var email = $"{Guid.NewGuid():N}@nadia.test";

        var (mode, code) = await AutoLaunchAsync(p, subject, email, "OWNER");
        Assert.Equal("signIn", mode);
        var browser = fixture.CreateClient();
        var exchanged = await browser.PostAsJsonAsync("/api/v1/integrations/sso/exchange", new { code });
        Assert.Equal(HttpStatusCode.OK, exchanged.StatusCode);
        using (var json = JsonDocument.Parse(await exchanged.Content.ReadAsStringAsync()))
        {
            Assert.True(json.RootElement.GetProperty("signedIn").GetBoolean());
            Assert.Equal("https://app.chithii.com/apps/helix/continue", json.RootElement.GetProperty("hostSignInUrl").GetString());
        }
        using (var me = JsonDocument.Parse(await browser.GetStringAsync("/api/v1/auth/me")))
        {
            Assert.Equal(email, me.RootElement.GetProperty("user").GetProperty("email").GetString());
            Assert.Equal("Admin", me.RootElement.GetProperty("user").GetProperty("role").GetString());
            Assert.Equal("Nadia Karim", me.RootElement.GetProperty("user").GetProperty("fullName").GetString());
        }
        var users = await UsersOf(p.WorkspaceId);
        var created = Assert.Single(users);
        Assert.Equal("host:" + p.ConnectionId.ToString("N"), created.ExternalIssuer);
        Assert.Equal(subject, created.ExternalSubject);

        // The account opens only through the host: no password anybody knows.
        var guess = await fixture.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { email, password = "Admin@123" });
        Assert.Equal(HttpStatusCode.Unauthorized, guess.StatusCode);

        // Next launch finds the same person; still one user.
        var (mode2, code2) = await AutoLaunchAsync(p, subject, email, "OWNER");
        Assert.Equal("signIn", mode2);
        Assert.Equal(HttpStatusCode.OK, (await fixture.CreateClient().PostAsJsonAsync("/api/v1/integrations/sso/exchange", new { code = code2 })).StatusCode);
        Assert.Single(await UsersOf(p.WorkspaceId));

        // It was audited.
        await using var db = fixture.CreateDbContext(p.WorkspaceId);
        Assert.True(await db.AuditLogs.AnyAsync(a => a.Action == "integration.member_auto_provisioned" && a.EntityId == created.Id));
    }

    [PostgresFact]
    public async Task AutoProvision_MapsRoles_AndNeverCreatesAHigherRoleThanTheCrmHas()
    {
        var p = await ProvisionWithPolicyAsync(true);
        async Task<string> RoleOf(string hostRole)
        {
            var subject = NewSubject();
            var (mode, _) = await AutoLaunchAsync(p, subject, $"{Guid.NewGuid():N}@r.test", hostRole);
            Assert.Equal("signIn", mode);
            return (await UsersOf(p.WorkspaceId)).Single(u => u.ExternalSubject == subject).Role;
        }
        Assert.Equal(Roles.Admin, await RoleOf("OWNER"));
        Assert.Equal(Roles.Admin, await RoleOf("OWNER")); // a second owner is an Admin as well: there is nothing higher
        Assert.Equal(Roles.Admin, await RoleOf("ADMIN"));
        Assert.Equal(Roles.Rep, await RoleOf("MEMBER"));
        Assert.Equal(Roles.Rep, await RoleOf("SUPERUSER")); // anything unknown is the lowest staff role
        Assert.Equal(Roles.Rep, await RoleOf("owner "));    // not an exact word: not an owner
    }

    [PostgresFact]
    public async Task AutoProvision_PolicyOffOrNotRequested_FallsBackToLinking()
    {
        var off = await ProvisionWithPolicyAsync(false);
        var (modeOff, _) = await AutoLaunchAsync(off, NewSubject(), $"{Guid.NewGuid():N}@x.test", "OWNER");
        Assert.Equal("link", modeOff);
        Assert.Empty(await UsersOf(off.WorkspaceId));

        var on = await ProvisionWithPolicyAsync(true);
        var (modeAsk, _) = await AutoLaunchAsync(on, NewSubject(), $"{Guid.NewGuid():N}@x.test", "OWNER", autoProvision: false);
        Assert.Equal("link", modeAsk);
        Assert.Empty(await UsersOf(on.WorkspaceId));

        // A signed re-provision may switch the policy on; nothing else about the project changes.
        var again = await PostSignedAsync(fixture.CreateClient(), "/api/v1/integrations/provision", new
        {
            hostPlatform = Host, hostCustomerId = off.Customer, hostProjectId = off.Project, autoProvisionMembers = true,
            hostSignInUrl = "http://not-loopback.example/continue"
        }, unix: Now(1));
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        var (modeNow, _) = await AutoLaunchAsync(off, NewSubject(), $"{Guid.NewGuid():N}@x.test", "MEMBER");
        Assert.Equal("signIn", modeNow);
        await using var db = fixture.CreateDbContext(off.WorkspaceId);
        var connection = await db.HostConnections.SingleAsync(c => c.Id == off.ConnectionId);
        Assert.True(connection.AutoProvisionMembers);
        Assert.Null(connection.HostSignInUrl); // plain http to a public host is dropped, not stored
    }

    [PostgresFact]
    public async Task AutoProvision_NeverLinksAnExistingAccountByEmail()
    {
        var p = await ProvisionWithPolicyAsync(true);
        var existing = await AddUserAsync(p.WorkspaceId, Roles.Admin);
        var subject = NewSubject();

        var (mode, code) = await AutoLaunchAsync(p, subject, existing.Email.ToUpperInvariant(), "OWNER");
        Assert.Equal("link", mode);
        var attempt = await fixture.CreateClient().PostAsJsonAsync("/api/v1/integrations/sso/exchange", new { code });
        Assert.False(attempt.Headers.Contains("Set-Cookie"));
        Assert.Single(await UsersOf(p.WorkspaceId));
        await using var db = fixture.CreateDbContext(p.WorkspaceId);
        Assert.False(await db.HostIdentityLinks.AnyAsync(l => l.ConnectionId == p.ConnectionId));

        // An account in ANOTHER workspace holding the email is not taken over either (emails are unique across the CRM).
        var other = await ProvisionAsync();
        var elsewhere = await AddUserAsync(other.WorkspaceId);
        var (mode2, _) = await AutoLaunchAsync(p, NewSubject(), elsewhere.Email, "MEMBER");
        Assert.Equal("link", mode2);
        Assert.Single(await UsersOf(p.WorkspaceId));
    }

    [PostgresFact]
    public async Task AutoProvision_ADeactivatedProvisionedUser_IsNotReLinkedOrReplaced()
    {
        var p = await ProvisionWithPolicyAsync(true);
        var subject = NewSubject();
        var email = $"{Guid.NewGuid():N}@gone.test";
        var (mode, _) = await AutoLaunchAsync(p, subject, email, "MEMBER");
        Assert.Equal("signIn", mode);
        var user = Assert.Single(await UsersOf(p.WorkspaceId));

        await using (var db = fixture.CreateDbContext(p.WorkspaceId))
        {
            var row = await db.Users.SingleAsync(u => u.Id == user.Id);
            row.IsActive = false;
            await db.SaveChangesAsync();
        }

        var (mode2, code2) = await AutoLaunchAsync(p, subject, email, "MEMBER");
        Assert.Equal("link", mode2);
        var attempt = await fixture.CreateClient().PostAsJsonAsync("/api/v1/integrations/sso/exchange", new { code = code2 });
        Assert.False(attempt.Headers.Contains("Set-Cookie"));
        Assert.Single(await UsersOf(p.WorkspaceId));
    }
}
