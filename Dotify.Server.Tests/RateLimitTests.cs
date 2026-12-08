using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;

namespace Dotify.Server.Tests;

public sealed class ThrottledApiFactory : DotifyApiFactory
{
    public const int LoginLimit = 3;
    public const int SignupLimit = 2;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Dotify:Auth:LoginAttemptsPerMinute", LoginLimit.ToString());
        builder.UseSetting("Dotify:Auth:SignupsPerHour", SignupLimit.ToString());
    }
}

public class RateLimitTests : IClassFixture<ThrottledApiFactory>
{
    private readonly ThrottledApiFactory _factory;
    public RateLimitTests(ThrottledApiFactory factory) => _factory = factory;

    private static string UniqueName() => "rl" + Guid.NewGuid().ToString("N")[..12];

    [Fact]
    public async Task Exceeding_the_login_limit_returns_429_with_a_retry_after_header()
    {
        HttpResponseMessage? rejected = null;

        for (var i = 0; i < ThrottledApiFactory.LoginLimit + 1; i++)
        {
            var resp = await _factory.CreateClient().PostAsJsonWithCsrfAsync("/api/auth/login",
                new { userName = UniqueName(), password = "Password1!" });

            if (resp.StatusCode == HttpStatusCode.TooManyRequests)
            {
                rejected = resp;
                break;
            }
        }

        Assert.NotNull(rejected);
        Assert.Equal("application/problem+json", rejected.Content.Headers.ContentType?.MediaType);
        Assert.True(rejected.Headers.Contains("Retry-After"));

        var body = await rejected.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.Equal("rate_limited", body!["code"].ToString());
    }

    [Fact]
    public async Task Exceeding_the_signup_limit_returns_429()
    {
        HttpResponseMessage? rejected = null;

        for (var i = 0; i < ThrottledApiFactory.SignupLimit + 1; i++)
        {
            var name = UniqueName();
            var resp = await _factory.CreateClient().PostAsJsonWithCsrfAsync("/api/auth/signup",
                new { userName = name, email = $"{name}@example.com", password = "Password1!" });

            if (resp.StatusCode == HttpStatusCode.TooManyRequests)
            {
                rejected = resp;
                break;
            }
        }

        Assert.NotNull(rejected);
        var body = await rejected.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.Equal("rate_limited", body!["code"].ToString());
    }
}
