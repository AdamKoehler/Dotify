using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace Dotify.Server.Tests;

public class EmailConfirmationTests : IClassFixture<DotifyApiFactory>
{
    private readonly DotifyApiFactory _factory;
    public EmailConfirmationTests(DotifyApiFactory factory) => _factory = factory;

    private static string UniqueName() => "conf" + Guid.NewGuid().ToString("N")[..12];

    private record MeResponse(string UserName, string Email, bool IsAdmin, bool EmailConfirmed);

    private sealed record NewUser(string Name, string Email, HttpClient Client);

    private async Task<NewUser> SignupAsync()
    {
        var name = UniqueName();
        var email = $"{name}@example.com";
        var client = _factory.CreateClient();

        var resp = await client.PostAsJsonWithCsrfAsync("/api/auth/signup",
            new { userName = name, email, password = "Password1!" });
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);

        return new NewUser(name, email, client);
    }

    // The emailed link targets the SPA, so the test parses it the way the SPA page would.
    private static (string UserId, string Token) LinkParts(string body)
    {
        var url = body.Split((char[])['\n', '\r', ' '], StringSplitOptions.RemoveEmptyEntries)
            .Single(part => part.Contains("/confirm-email?", StringComparison.Ordinal));

        var query = QueryHelpers.ParseQuery(new Uri(url).Query);
        return (query["userId"]!, query["token"]!);
    }

    [Fact]
    public async Task Signup_sends_a_confirmation_email_carrying_a_usable_link()
    {
        var user = await SignupAsync();

        var mail = _factory.Emails.LastTo(user.Email);

        Assert.Contains("/confirm-email?", mail.Body, StringComparison.Ordinal);
        var (userId, token) = LinkParts(mail.Body);
        Assert.False(string.IsNullOrWhiteSpace(userId));
        Assert.False(string.IsNullOrWhiteSpace(token));
    }

    [Fact]
    public async Task A_new_signup_starts_unconfirmed_but_can_still_log_in()
    {
        var user = await SignupAsync();

        var me = await user.Client.GetFromJsonAsync<MeResponse>("/api/auth/me");
        Assert.False(me!.EmailConfirmed);

        var login = await _factory.CreateClient().PostAsJsonWithCsrfAsync("/api/auth/login",
            new { userName = user.Name, password = "Password1!" });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Confirming_with_the_emailed_token_flips_emailConfirmed_on_me()
    {
        var user = await SignupAsync();
        var (userId, token) = LinkParts(_factory.Emails.LastTo(user.Email).Body);

        var confirm = await _factory.CreateClient().PostAsJsonWithCsrfAsync(
            "/api/auth/email/confirm", new { userId, token });

        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);

        var me = await user.Client.GetFromJsonAsync<MeResponse>("/api/auth/me");
        Assert.True(me!.EmailConfirmed);
    }

    [Fact]
    public async Task A_tampered_token_returns_400_invalid_token()
    {
        var user = await SignupAsync();
        var (userId, token) = LinkParts(_factory.Emails.LastTo(user.Email).Body);

        var confirm = await _factory.CreateClient().PostAsJsonWithCsrfAsync(
            "/api/auth/email/confirm", new { userId, token = token + "x" });

        Assert.Equal(HttpStatusCode.BadRequest, confirm.StatusCode);
        var body = await confirm.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.Equal("invalid_token", body!["code"].ToString());
    }

    [Fact]
    public async Task An_unknown_user_id_returns_invalid_token_not_404()
    {
        var confirm = await _factory.CreateClient().PostAsJsonWithCsrfAsync(
            "/api/auth/email/confirm",
            new { userId = Guid.NewGuid().ToString(), token = "whatever" });

        Assert.Equal(HttpStatusCode.BadRequest, confirm.StatusCode);
        var body = await confirm.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.Equal("invalid_token", body!["code"].ToString());
    }

    [Fact]
    public async Task Confirming_does_not_require_being_signed_in()
    {
        var user = await SignupAsync();
        var (userId, token) = LinkParts(_factory.Emails.LastTo(user.Email).Body);

        // A fresh client carries no identity cookie, which is the real flow: the user clicks
        // the link in a mail app, possibly in another browser.
        var anonymous = _factory.CreateClient();
        var confirm = await anonymous.PostAsJsonWithCsrfAsync(
            "/api/auth/email/confirm", new { userId, token });

        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);
    }

    [Fact]
    public async Task Resend_sends_a_second_usable_link()
    {
        var user = await SignupAsync();
        var first = LinkParts(_factory.Emails.LastTo(user.Email).Body);

        var resend = await user.Client.PostWithCsrfAsync("/api/auth/email/resend", content: null);
        Assert.Equal(HttpStatusCode.NoContent, resend.StatusCode);

        var second = LinkParts(_factory.Emails.LastTo(user.Email).Body);
        Assert.Equal(first.UserId, second.UserId);

        var confirm = await _factory.CreateClient().PostAsJsonWithCsrfAsync(
            "/api/auth/email/confirm",
            new { userId = second.UserId, token = second.Token });

        Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);
    }

    [Fact]
    public async Task Resend_requires_authentication()
    {
        var resp = await _factory.CreateClient()
            .PostWithCsrfAsync("/api/auth/email/resend", content: null);

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        var body = await resp.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.Equal("not_authenticated", body!["code"].ToString());
    }

    [Fact]
    public async Task Resend_on_an_already_confirmed_account_is_a_no_op()
    {
        var user = await SignupAsync();
        var (userId, token) = LinkParts(_factory.Emails.LastTo(user.Email).Body);
        Assert.Equal(HttpStatusCode.NoContent, (await _factory.CreateClient()
            .PostAsJsonWithCsrfAsync("/api/auth/email/confirm", new { userId, token })).StatusCode);

        var before = _factory.Emails.Sent.Count(e => e.To == user.Email);

        var resend = await user.Client.PostWithCsrfAsync("/api/auth/email/resend", content: null);

        Assert.Equal(HttpStatusCode.NoContent, resend.StatusCode);
        Assert.Equal(before, _factory.Emails.Sent.Count(e => e.To == user.Email));
    }
}
