using System.Net;
using System.Net.Http.Json;

namespace Dotify.Server.Tests;

public class LockoutTests : IClassFixture<DotifyApiFactory>
{
    private readonly DotifyApiFactory _factory;
    public LockoutTests(DotifyApiFactory factory) => _factory = factory;

    private static string UniqueName() => "lock" + Guid.NewGuid().ToString("N")[..12];

    private async Task<string> SignupAsync()
    {
        var name = UniqueName();
        var resp = await _factory.CreateClient().PostAsJsonWithCsrfAsync("/api/auth/signup",
            new { userName = name, email = $"{name}@example.com", password = "Password1!" });
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return name;
    }

    private Task<HttpResponseMessage> LoginAsync(string name, string password) =>
        _factory.CreateClient().PostAsJsonWithCsrfAsync("/api/auth/login",
            new { userName = name, password });

    [Fact]
    public async Task Five_failed_logins_then_the_correct_password_returns_423_account_locked()
    {
        var name = await SignupAsync();

        for (var i = 0; i < 4; i++)
        {
            var bad = await LoginAsync(name, "WrongPass1!");
            Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
        }

        // Identity locks on the attempt that reaches MaxFailedAccessAttempts, so the fifth
        // failure is already reported as locked rather than as bad credentials.
        var fifth = await LoginAsync(name, "WrongPass1!");
        Assert.Equal(HttpStatusCode.Locked, fifth.StatusCode);

        var good = await LoginAsync(name, "Password1!");

        Assert.Equal(HttpStatusCode.Locked, good.StatusCode);
        var body = await good.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.Equal("account_locked", body!["code"].ToString());
    }

    [Fact]
    public async Task Fewer_failures_than_the_limit_leave_the_account_usable()
    {
        var name = await SignupAsync();

        for (var i = 0; i < 4; i++)
        {
            var bad = await LoginAsync(name, "WrongPass1!");
            Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
        }

        var good = await LoginAsync(name, "Password1!");

        Assert.Equal(HttpStatusCode.OK, good.StatusCode);
    }

    [Fact]
    public async Task A_successful_login_resets_the_failure_count()
    {
        var name = await SignupAsync();

        for (var i = 0; i < 3; i++)
        {
            await LoginAsync(name, "WrongPass1!");
        }

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(name, "Password1!")).StatusCode);

        for (var i = 0; i < 4; i++)
        {
            await LoginAsync(name, "WrongPass1!");
        }

        var good = await LoginAsync(name, "Password1!");

        Assert.Equal(HttpStatusCode.OK, good.StatusCode);
    }
}
