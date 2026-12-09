using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

namespace Dotify.Server.Tests;

public class PasswordTests : IClassFixture<DotifyApiFactory>
{
    private const string OriginalPassword = "Password1!";
    private const string NewPassword = "Password2@";

    private readonly DotifyApiFactory _factory;
    public PasswordTests(DotifyApiFactory factory) => _factory = factory;

    private static string UniqueName() => "pass" + Guid.NewGuid().ToString("N")[..12];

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

    private Task<HttpResponseMessage> LoginAsync(string name, string password) =>
        _factory.CreateClient().PostAsJsonWithCsrfAsync("/api/auth/login",
            new { userName = name, password });

    private Task<HttpResponseMessage> ForgotAsync(string email) =>
        _factory.CreateClient().PostAsJsonWithCsrfAsync("/api/auth/password/forgot", new { email });

    private Task<HttpResponseMessage> ResetAsync(string userId, string token, string newPassword) =>
        _factory.CreateClient().PostAsJsonWithCsrfAsync("/api/auth/password/reset",
            new { userId, token, newPassword });

    // The emailed link targets the SPA, so the test parses it the way the SPA page would.
    private static (string UserId, string Token) LinkParts(string body)
    {
        var url = body.Split((char[])['\n', '\r', ' '], StringSplitOptions.RemoveEmptyEntries)
            .Single(part => part.Contains("/reset-password?", StringComparison.Ordinal));

        var query = QueryHelpers.ParseQuery(new Uri(url).Query);
        return (query["userId"]!, query["token"]!);
    }

    private static async Task<JsonElement> ProblemOf(HttpResponseMessage resp) =>
        await resp.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task AssertCode(HttpResponseMessage resp, string code) =>
        Assert.Equal(code, (await ProblemOf(resp)).GetProperty("code").GetString());

    // Field errors land in HttpValidationProblemDetails, which serializes them under "errors".
    private static async Task AssertFieldErrored(HttpResponseMessage resp, string field)
    {
        var problem = await ProblemOf(resp);

        Assert.Equal("invalid_input", problem.GetProperty("code").GetString());
        Assert.True(
            problem.GetProperty("errors").TryGetProperty(field, out _),
            $"Expected a validation error on '{field}', got: {problem.GetProperty("errors")}");
    }

    [Fact]
    public async Task Changing_the_password_retires_the_old_one_and_activates_the_new_one()
    {
        var user = await SignupAsync();

        var change = await user.Client.PostAsJsonWithCsrfAsync("/api/auth/password/change",
            new { currentPassword = OriginalPassword, newPassword = NewPassword });

        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await LoginAsync(user.Name, OriginalPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(user.Name, NewPassword)).StatusCode);
    }

    [Fact]
    public async Task A_wrong_current_password_is_reported_against_the_CurrentPassword_field()
    {
        var user = await SignupAsync();

        var change = await user.Client.PostAsJsonWithCsrfAsync("/api/auth/password/change",
            new { currentPassword = "NotMyPassword1!", newPassword = NewPassword });

        Assert.Equal(HttpStatusCode.BadRequest, change.StatusCode);
        await AssertFieldErrored(change, "CurrentPassword");

        // The original password must still work: a rejected change must not be a partial one.
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(user.Name, OriginalPassword)).StatusCode);
    }

    [Fact]
    public async Task A_new_password_violating_policy_is_reported_against_the_NewPassword_field()
    {
        var user = await SignupAsync();

        var change = await user.Client.PostAsJsonWithCsrfAsync("/api/auth/password/change",
            new { currentPassword = OriginalPassword, newPassword = "short" });

        Assert.Equal(HttpStatusCode.BadRequest, change.StatusCode);
        await AssertFieldErrored(change, "NewPassword");
    }

    // Session lifetime after a change or reset lives in SecurityStampTests: it needs a
    // zero-length stamp validation interval, which this class's factory does not set.

    [Fact]
    public async Task Changing_a_password_requires_authentication()
    {
        var resp = await _factory.CreateClient().PostAsJsonWithCsrfAsync(
            "/api/auth/password/change",
            new { currentPassword = OriginalPassword, newPassword = NewPassword });

        Assert.Equal(HttpStatusCode.Unauthorized, resp.StatusCode);
        await AssertCode(resp, "not_authenticated");
    }

    [Fact]
    public async Task Forgot_then_reset_lets_the_user_log_in_with_the_new_password()
    {
        var user = await SignupAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await ForgotAsync(user.Email)).StatusCode);

        var mail = _factory.Emails.LastTo(user.Email);
        Assert.Contains("/reset-password?", mail.Body, StringComparison.Ordinal);

        var (userId, token) = LinkParts(mail.Body);
        var reset = await ResetAsync(userId, token, NewPassword);

        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(user.Name, NewPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await LoginAsync(user.Name, OriginalPassword)).StatusCode);
    }

    [Fact]
    public async Task Forgot_for_an_unknown_email_returns_204_and_sends_nothing()
    {
        var unknown = $"{UniqueName()}@example.com";

        var resp = await ForgotAsync(unknown);

        Assert.Equal(HttpStatusCode.NoContent, resp.StatusCode);
        Assert.False(_factory.Emails.AnyTo(unknown));
    }

    [Fact]
    public async Task Forgot_with_a_blank_email_returns_400_invalid_input()
    {
        var resp = await ForgotAsync("   ");

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
        await AssertFieldErrored(resp, "Email");
    }

    [Fact]
    public async Task Forgot_sends_to_an_address_that_was_never_confirmed()
    {
        // Signup leaves the address unconfirmed, and this app lets unconfirmed users log in, so
        // the reset path must not strand them either.
        var user = await SignupAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await ForgotAsync(user.Email)).StatusCode);

        Assert.Contains("/reset-password?", _factory.Emails.LastTo(user.Email).Body,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_tampered_reset_token_returns_400_invalid_token()
    {
        var user = await SignupAsync();
        await ForgotAsync(user.Email);
        var (userId, token) = LinkParts(_factory.Emails.LastTo(user.Email).Body);

        var reset = await ResetAsync(userId, token + "x", NewPassword);

        Assert.Equal(HttpStatusCode.BadRequest, reset.StatusCode);
        await AssertCode(reset, "invalid_token");

        // A rejected reset must leave the existing password alone.
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(user.Name, OriginalPassword)).StatusCode);
    }

    [Fact]
    public async Task An_unknown_user_id_returns_invalid_token_not_404()
    {
        var reset = await ResetAsync(Guid.NewGuid().ToString(), "whatever", NewPassword);

        Assert.Equal(HttpStatusCode.BadRequest, reset.StatusCode);
        await AssertCode(reset, "invalid_token");
    }

    [Fact]
    public async Task A_reset_rejects_a_new_password_that_violates_policy()
    {
        var user = await SignupAsync();
        await ForgotAsync(user.Email);
        var (userId, token) = LinkParts(_factory.Emails.LastTo(user.Email).Body);

        var reset = await ResetAsync(userId, token, "short");

        Assert.Equal(HttpStatusCode.BadRequest, reset.StatusCode);
        await AssertFieldErrored(reset, "NewPassword");
    }

    [Fact]
    public async Task A_locked_out_user_can_log_in_immediately_after_resetting()
    {
        var user = await SignupAsync();

        // MaxFailedAccessAttempts is 5 and DotifyApiFactory leaves it at the real value.
        for (var i = 0; i < 5; i++)
        {
            await LoginAsync(user.Name, "WrongPass1!");
        }

        Assert.Equal(HttpStatusCode.Locked, (await LoginAsync(user.Name, OriginalPassword)).StatusCode);

        await ForgotAsync(user.Email);
        var (userId, token) = LinkParts(_factory.Emails.LastTo(user.Email).Body);
        Assert.Equal(HttpStatusCode.NoContent, (await ResetAsync(userId, token, NewPassword)).StatusCode);

        // Identity's ResetPasswordAsync does not touch lockout state. Without clearing it, the
        // recovery path recovers nothing for the full lockout window.
        var login = await LoginAsync(user.Name, NewPassword);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task A_reset_token_cannot_be_replayed()
    {
        var user = await SignupAsync();
        await ForgotAsync(user.Email);
        var (userId, token) = LinkParts(_factory.Emails.LastTo(user.Email).Body);

        Assert.Equal(HttpStatusCode.NoContent,
            (await ResetAsync(userId, token, NewPassword)).StatusCode);

        var replay = await ResetAsync(userId, token, "Password3#");

        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
        await AssertCode(replay, "invalid_token");
    }
}
