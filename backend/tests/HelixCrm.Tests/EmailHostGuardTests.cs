using System.Net;
using HelixCrm.Api.Features.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace HelixCrm.Tests;

public class EmailHostGuardTests
{
    private static EmailHostGuard Guard(bool allowPrivate = false) => new(
        new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Email:AllowPrivateHosts"] = allowPrivate.ToString().ToLowerInvariant()
            }).Build(),
        NullLogger<EmailHostGuard>.Instance);

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("10.0.0.5")]
    [InlineData("172.16.0.1")]
    [InlineData("172.31.255.254")]
    [InlineData("192.168.1.1")]
    [InlineData("169.254.1.1")]
    [InlineData("100.64.0.1")]
    [InlineData("0.0.0.0")]
    [InlineData("192.0.2.1")]
    [InlineData("::1")]
    [InlineData("fe80::1")]
    [InlineData("fc00::1")]
    [InlineData("2001:db8::1")]
    [InlineData("::ffff:127.0.0.1")]
    [InlineData("[::1]")]
    [InlineData("224.0.0.1")]
    [InlineData("239.255.255.250")]
    [InlineData("255.255.255.255")]
    [InlineData("64:ff9b::a00:1")]
    public async Task BlocksPrivateAndSpecialPurposeHosts(string host)
    {
        await Assert.ThrowsAsync<EmailHostBlockedException>(() => Guard().EnsureAllowedAsync(host));
    }

    [Theory]
    [InlineData("smtp.acme.test")]
    [InlineData("mail.example.com")]
    [InlineData("93.184.216.34")]
    [InlineData("2606:2800:220:1:248:1893:25c8:1946")]
    [InlineData("")]
    [InlineData(null)]
    public async Task AllowsPublicAndEmptyHosts(string? host)
    {
        await Guard().EnsureAllowedAsync(host);
    }

    [Fact]
    public async Task AllowPrivateHostsBypassesTheGuard()
    {
        await Guard(allowPrivate: true).EnsureAllowedAsync("127.0.0.1");
        Assert.Null(await Guard(allowPrivate: true).ResolveAllowedAsync("127.0.0.1"));
    }

    [Fact]
    public async Task NAT64AddressOfAPublicHostIsAllowed()
    {
        await Guard().EnsureAllowedAsync("64:ff9b::5db8:d822"); // 93.184.216.34
    }

    [Fact]
    public async Task ResolveReturnsTheVettedAddressesToDial()
    {
        var addresses = await Guard().ResolveAllowedAsync("93.184.216.34");
        Assert.Equal([IPAddress.Parse("93.184.216.34")], addresses);
    }

    [Fact]
    public async Task ResolveFailsClosedForUnresolvableNames()
    {
        // The transport must not fall back to letting MailKit resolve the name itself.
        await Assert.ThrowsAnyAsync<Exception>(() => Guard().ResolveAllowedAsync("does-not-exist.invalid"));
    }
}