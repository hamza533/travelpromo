using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using TravelApp.Application.Features.Auth;
using TravelApp.Infrastructure.Background;
using TravelApp.Infrastructure.Identity;
using TravelApp.Infrastructure.Security;

namespace TravelApp.Application.Tests;

/// <summary>Settings for hosted demos: direct uploads, quiet background checks, closed sign-up.</summary>
public sealed class DeploymentSettingsTests
{
    private static readonly JwtOptions Jwt = new() { Issuer = "travelapp-api", Audience = "travelapp-web", SigningKey = new string('k', 48) };
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private static UploadPassIssuer Issuer(bool direct, string? url = "https://api.example.test/") =>
        new(Options.Create(Jwt), Options.Create(new UploadOptions { DirectToApi = direct, PublicApiUrl = url }), new FixedClock(Now));

    [Fact]
    public void Without_direct_uploads_no_pass_is_issued()
    {
        Assert.Equal(new UploadPassDto(null, null, null), Issuer(direct: false).Issue(Guid.NewGuid(), Guid.NewGuid()));
        Assert.Null(Issuer(direct: true, url: " ").Issue(Guid.NewGuid(), Guid.NewGuid()).Pass);
    }

    [Fact]
    public void A_pass_is_short_lived_upload_only_and_not_a_sign_in()
    {
        var user = Guid.NewGuid();
        var agency = Guid.NewGuid();
        var dto = Issuer(direct: true).Issue(user, agency);

        Assert.Equal("https://api.example.test/api", dto.Url);
        Assert.Equal(Now.Add(UploadPass.Lifetime), dto.ExpiresAt);
        var token = new JsonWebTokenHandler().ReadJsonWebToken(dto.Pass!);
        Assert.Equal("travelapp-web-upload", Assert.Single(token.Audiences)); // a sign-in expects "travelapp-web"
        Assert.Equal(user.ToString(), token.Subject);
        Assert.Equal(agency.ToString(), token.GetClaim(AppClaimTypes.AgencyId).Value);
        Assert.Equal(UploadPass.AuthMethod, token.GetClaim(AppClaimTypes.AuthMethod).Value);
    }

    [Theory]
    [InlineData(false, 30, 30)]      // normal: every 30 s
    [InlineData(true, 30, 1800)]     // quiet: at most every 30 min
    [InlineData(true, 3600, 3600)]   // already slower than that: unchanged
    public void Quiet_mode_slows_frequent_background_checks(bool quiet, int normalSeconds, int expectedSeconds) =>
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), new BackgroundOptions { QuietMode = quiet }.Pace(TimeSpan.FromSeconds(normalSeconds)));

    [Fact]
    public void Sign_up_is_open_unless_turned_off() => Assert.True(new SignUpOptions().AllowRegistration);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
