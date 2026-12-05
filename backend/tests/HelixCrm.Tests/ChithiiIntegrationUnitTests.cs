using HelixCrm.Api.Common;
using HelixCrm.Api.Features.Integrations;

namespace HelixCrm.Tests;

public class HostSignatureTests
{
    private const string Secret = "unit-test-shared-secret-0123456789abcdef";
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Skew = TimeSpan.FromMinutes(5);

    private static string Stamp(int secondsFromNow = 0) => Now.AddSeconds(secondsFromNow).ToUnixTimeSeconds().ToString();

    [Fact]
    public void ASignatureOverTimestampDotBody_Verifies()
    {
        var ts = Stamp();
        var sig = HostSignature.Sign(Secret, ts, "{\"a\":1}");
        Assert.True(HostSignature.Verify(Secret, ts, "{\"a\":1}", sig, Now, Skew));
    }

    [Fact]
    public void ItMatchesAnIndependentHmacSha256()
    {
        // Known vector computed outside this code base: HMAC-SHA256("k", "1.b").
        using var hmac = new System.Security.Cryptography.HMACSHA256(System.Text.Encoding.UTF8.GetBytes("k"));
        var expected = Convert.ToHexString(hmac.ComputeHash(System.Text.Encoding.UTF8.GetBytes("1.b"))).ToLowerInvariant();
        Assert.Equal(expected, HostSignature.Sign("k", "1", "b"));
    }

    [Fact]
    public void ThePrefixedAndUpperCaseSpellingsAreAccepted()
    {
        var ts = Stamp();
        var sig = HostSignature.Sign(Secret, ts, "x");
        Assert.True(HostSignature.Verify(Secret, ts, "x", "sha256=" + sig, Now, Skew));
        Assert.True(HostSignature.Verify(Secret, ts, "x", sig.ToUpperInvariant(), Now, Skew));
    }

    [Theory]
    [InlineData("tampered")]
    [InlineData("")]
    public void ATamperedBodyIsRefused(string body)
    {
        var ts = Stamp();
        var sig = HostSignature.Sign(Secret, ts, "original");
        Assert.False(HostSignature.Verify(Secret, ts, body, sig, Now, Skew));
    }

    [Fact]
    public void ATamperedTimestampOrSecretIsRefused()
    {
        var ts = Stamp();
        var sig = HostSignature.Sign(Secret, ts, "x");
        Assert.False(HostSignature.Verify(Secret, Stamp(1), "x", sig, Now, Skew));
        Assert.False(HostSignature.Verify("another-secret-another-secret-0000", ts, "x", sig, Now, Skew));
    }

    [Theory]
    [InlineData(-301)]
    [InlineData(301)]
    [InlineData(-86400)]
    public void AnExpiredOrFutureTimestampIsRefusedEvenWithAValidSignature(int offset)
    {
        var ts = Stamp(offset);
        var sig = HostSignature.Sign(Secret, ts, "x");
        Assert.False(HostSignature.Verify(Secret, ts, "x", sig, Now, Skew));
    }

    [Theory]
    [InlineData(-299)]
    [InlineData(0)]
    [InlineData(299)]
    public void ATimestampInsideTheWindowIsAccepted(int offset)
    {
        var ts = Stamp(offset);
        Assert.True(HostSignature.Verify(Secret, ts, "x", HostSignature.Sign(Secret, ts, "x"), Now, Skew));
    }

    [Theory]
    [InlineData(null, "abc")]
    [InlineData("", "abc")]
    [InlineData("12x", "abc")]
    [InlineData("1.5", "abc")]
    public void AMissingOrMalformedTimestampIsRefused(string? ts, string sig)
    {
        Assert.False(HostSignature.Verify(Secret, ts, "x", sig, Now, Skew));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("zz")]
    [InlineData("sha256=")]
    public void AMissingOrMalformedSignatureIsRefused(string? sig)
    {
        Assert.False(HostSignature.Verify(Secret, Stamp(), "x", sig, Now, Skew));
    }

    [Fact]
    public void AnEmptySecretNeverVerifiesAnything()
    {
        var ts = Stamp();
        Assert.False(HostSignature.Verify("", ts, "x", HostSignature.Sign("", ts, "x"), Now, Skew));
    }
}

public class ApiKeyFormatTests
{
    [Fact]
    public void AGeneratedKeyIsUniqueAndOnlyItsHashIsKept()
    {
        var a = IntegrationKeys.Generate();
        var b = IntegrationKeys.Generate();
        Assert.NotEqual(a.Raw, b.Raw);
        Assert.StartsWith("hxk_", a.Raw);
        Assert.Equal(a.Prefix, a.Raw.Split('_')[1]);
        Assert.Equal(64, a.Hash.Length);
        Assert.Equal(a.Hash, IntegrationKeys.Hash(a.Raw));
        Assert.DoesNotContain(a.Raw, a.Hash);
        Assert.True(a.Raw.Length >= 50);
    }

    [Theory]
    [InlineData("hxk_abcdefghij_" + "0123456789012345678901234567890123456789", true)]
    [InlineData("cmk_abcdefghij_0123456789", false)]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.e30.sig", false)]
    [InlineData("", false)]
    [InlineData("hxk_", false)]
    public void OnlyHostKeysLookLikeHostKeys(string value, bool expected)
    {
        Assert.Equal(expected, IntegrationKeys.LooksLikeKey(value));
    }
}

public class PhoneMatchTests
{
    [Theory]
    [InlineData("+1 (415) 555-1000", "14155551000")]
    [InlineData("01711-000 222", "01711000222")]
    [InlineData("  tel: 415.555.1000 ", "4155551000")]
    [InlineData(null, "")]
    public void DigitsAreWhatIsLeftOfANumber(string? raw, string digits)
    {
        Assert.Equal(digits, PhoneMatch.Digits(raw));
    }

    [Theory]
    [InlineData("14155551000", "155551000")]      // last nine
    [InlineData("01711000222", "711000222")]
    [InlineData("8801711000222", "711000222")]    // country code does not matter
    [InlineData("5551000", "5551000")]            // seven digits: all of them
    [InlineData("1234567", "1234567")]
    public void TheSearchKeyIsTheLastNineDigits(string digits, string tail)
    {
        Assert.Equal(tail, PhoneMatch.Tail(digits));
    }

    [Theory]
    [InlineData("")]
    [InlineData("123456")]
    [InlineData("abc")]
    public void TooFewDigitsGiveNoKey(string raw)
    {
        Assert.Null(PhoneMatch.TailOf(raw));
    }

    [Fact]
    public void ALongNumberKeepsOnlyItsTail()
    {
        Assert.Equal("155551000", PhoneMatch.TailOf("+1 (415) 555-1000"));
    }
}

public class MinorUnitTests
{
    [Theory]
    [InlineData(12000.00, "USD", 1200000L, "12000.00")]
    [InlineData(12.5, "usd", 1250L, "12.50")]
    [InlineData(500, "JPY", 500L, "500")]
    [InlineData(1234, "KRW", 1234L, "1234")]
    [InlineData(1.234, "KWD", 1234L, "1.234")]
    [InlineData(0.01, "BDT", 1L, "0.01")]
    public void AmountsAreExactInTheCurrencysOwnMinorUnit(double amount, string currency, long minor, string text)
    {
        var value = (decimal)amount;
        Assert.Equal(minor, Money.ToMinor(value, currency));
        Assert.Equal(text, Money.Text(value, currency));
    }
}

public class ReturnPathTests
{
    [Theory]
    [InlineData("/contacts", "/contacts")]
    [InlineData("/deals/abc?x=1", "/deals/abc?x=1")]
    [InlineData(null, "/dashboard")]
    [InlineData("", "/dashboard")]
    [InlineData("//evil.test/x", "/dashboard")]
    [InlineData("https://evil.test", "/dashboard")]
    [InlineData("javascript:alert(1)", "/dashboard")]
    [InlineData("/\\evil.test", "/dashboard")]
    [InlineData("/login", "/dashboard")]
    [InlineData("/login?next=/x", "/dashboard")]
    [InlineData("/sso/launch", "/dashboard")]
    [InlineData("/sso/launch#code=abc", "/dashboard")]
    public void OnlyAPlainPathInsideThisAppSurvives(string? raw, string expected)
    {
        Assert.Equal(expected, HostSignIn.SafeReturnPath(raw));
    }

    [Fact]
    public void AnOverlongPathIsDropped()
    {
        Assert.Equal("/dashboard", HostSignIn.SafeReturnPath("/" + new string('a', 400)));
    }
}

public class ProductionSecretsGuardTests
{
    private const string Strong = "Host=db;Port=5432;Database=helix_crm;Username=helix;Password=Zk9fQ2mT7vLx3RpA81sWqYd4";

    [Fact]
    public void ProductionRefusesTheDevelopmentPassword()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => ProductionSecretsGuard.Validate(
            "Host=db;Database=helix_crm;Username=helix;Password=helix_dev_password", isDevelopment: false));
        Assert.Contains("POSTGRES_PASSWORD", ex.Message);
    }

    [Theory]
    [InlineData("Host=db;Database=helix_crm;Username=helix")]
    [InlineData("Host=db;Database=helix_crm;Username=helix;Password=")]
    [InlineData("Host=db;Database=helix_crm;Username=helix;Password=short")]
    [InlineData("Host=db;Database=helix_crm;Username=helix;Password=changeme")]
    public void ProductionRefusesAMissingOrWeakPassword(string connection)
    {
        Assert.Throws<InvalidOperationException>(() => ProductionSecretsGuard.Validate(connection, isDevelopment: false));
    }

    [Fact]
    public void ProductionAcceptsAStrongPassword() => ProductionSecretsGuard.Validate(Strong, isDevelopment: false);

    [Fact]
    public void DevelopmentStaysZeroConfig() =>
        ProductionSecretsGuard.Validate("Host=localhost;Database=helix_crm;Username=helix;Password=helix_dev_password", isDevelopment: true);
}
