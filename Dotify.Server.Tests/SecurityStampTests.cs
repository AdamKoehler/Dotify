using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace Dotify.Server.Tests;

// Production config revalidates security stamps every 5 minutes, so inside a test that finishes
// in milliseconds the validator never re-checks: a revocation assertion would pass whether or not
// the code revokes anything, and a "still signed in" assertion would pass even with
// RefreshSignInAsync removed. Zero forces a check on every request, which is what makes the
// assertions in this class mean something.
public sealed class EagerStampApiFactory : DotifyApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
            services.Configure<SecurityStampValidatorOptions>(
                o => o.ValidationInterval = TimeSpan.Zero));
    }
}

public class SecurityStampTests : IClassFixture<EagerStampApiFactory>
{
    private const string OriginalPassword = "Password1!";
    private const string NewPassword = "Password2@";

    private readonly EagerStampApiFactory _factory;
    public SecurityStampTests(EagerStampApiFactory factory) => _factory = factory;

    private static string UniqueName() => "stamp" + Guid.NewGuid().ToString("N")[..12];

    private sealed record NewUser(string Name, string Email, HttpClient Client);

    private async Task<NewUser> SignupAsync()
    {
        var name = UniqueName();
        var email = $"{name}@example.com";
        var client = _factory.CreateClient();

        var resp = await client.PostAsJsonWithCsrfAsync("/api/auth/signup",
            new { userName = name, email, password = OriginalPassword });
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);

        return new NewUser(name, email, client);
    }

    private async Task<HttpClient> SecondSessionAsync(string name, string password)
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonWithCsrfAsync("/api/auth/login",
            new { userName = name, password });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);

        return client;
    }

    private static (string UserId, string Token) LinkParts(string body)
    {
        var url = body.Split((char[])['\n', '\r', ' '], StringSplitOptions.RemoveEmptyEntries)
            .Single(part => part.Contains("/reset-password?", StringComparison.Ordinal));

        var query = QueryHelpers.ParseQuery(new Uri(url).Query);
        return (query["userId"]!, query["token"]!);
    }

    [Fact]
    public async Task Changing_a_password_keeps_the_callers_own_session_alive()
    {
        var user = await SignupAsync();

        var change = await user.Client.PostAsJsonWithCsrfAsync("/api/auth/password/change",
            new { currentPassword = OriginalPassword, newPassword = NewPassword });
        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);

        var me = await user.Client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task Changing_a_password_revokes_other_sessions()
    {
        var user = await SignupAsync();
        var elsewhere = await SecondSessionAsync(user.Name, OriginalPassword);

        var change = await user.Client.PostAsJsonWithCsrfAsync("/api/auth/password/change",
            new { currentPassword = OriginalPassword, newPassword = NewPassword });
        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);

        var me = await elsewhere.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task Resetting_a_password_revokes_existing_sessions()
    {
        var user = await SignupAsync();
        var elsewhere = await SecondSessionAsync(user.Name, OriginalPassword);

        Assert.Equal(HttpStatusCode.NoContent, (await _factory.CreateClient()
            .PostAsJsonWithCsrfAsync("/api/auth/password/forgot", new { email = user.Email }))
            .StatusCode);

        var (userId, token) = LinkParts(_factory.Emails.LastTo(user.Email).Body);
        Assert.Equal(HttpStatusCode.NoContent, (await _factory.CreateClient()
            .PostAsJsonWithCsrfAsync("/api/auth/password/reset",
                new { userId, token, newPassword = NewPassword })).StatusCode);

        // A reset is the account-recovery path: whoever held a session before it must lose it.
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await elsewhere.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await user.Client.GetAsync("/api/auth/me")).StatusCode);
    }
}
