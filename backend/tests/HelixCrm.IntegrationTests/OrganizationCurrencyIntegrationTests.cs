using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HelixCrm.Api.Common;
using Xunit;

namespace HelixCrm.IntegrationTests;

[Collection("postgres")]
public class OrganizationCurrencyIntegrationTests(HelixApiFixture fixture)
{
    [Fact]
    public async Task Seeded_workspace_defaults_to_bdt()
    {
        if (!fixture.Enabled) return;
        var org = await fixture.GetSeededOrganizationAsync();
        Assert.Equal(CurrencyCatalog.Default, org.Currency);
    }

    [Fact]
    public async Task Admin_can_change_currency_and_unknown_is_rejected()
    {
        if (!fixture.Enabled) return;
        var org = await fixture.GetSeededOrganizationAsync();
        var client = await fixture.LoginAsAdminAsync();

        try
        {
            var ok = await client.PutAsJsonAsync("/api/v1/organization", new
            {
                name = org.Name,
                currency = "USD",
                timeZone = org.TimeZone,
                logoUrl = (string?)null,
            });
            ok.EnsureSuccessStatusCode();
            var body = await ok.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("USD", body.GetProperty("currency").GetString());

            var bad = await client.PutAsJsonAsync("/api/v1/organization", new
            {
                name = org.Name,
                currency = "XXX",
                timeZone = org.TimeZone,
                logoUrl = (string?)null,
            });
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

            var after = await client.GetAsync("/api/v1/organization");
            after.EnsureSuccessStatusCode();
            var afterBody = await after.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("USD", afterBody.GetProperty("currency").GetString());
        }
        finally
        {
            await client.PutAsJsonAsync("/api/v1/organization", new
            {
                name = org.Name,
                currency = CurrencyCatalog.Default,
                timeZone = org.TimeZone,
                logoUrl = (string?)null,
            });
        }
    }
}
