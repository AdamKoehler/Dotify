using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Dotify.Server.Tests;

public class CsrfTests : IClassFixture<DotifyApiFactory>
{
    private readonly DotifyApiFactory _factory;
    public CsrfTests(DotifyApiFactory factory) => _factory = factory;

    private static string UniqueName() => "csrf" + Guid.NewGuid().ToString("N")[..12];

    [Fact]
    public async Task Mutation_without_a_token_returns_403_csrf_failed()
    {
        var client = _factory.CreateClient();
        var name = UniqueName();

        var resp = await client.PostAsJsonAsync("/api/auth/signup",
            new { userName = name, email = $"{name}@example.com", password = "Password1!" });

        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        Assert.Equal("application/problem+json", resp.Content.Headers.ContentType?.MediaType);

        var body = await resp.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.Equal(403, ((JsonElement)body!["status"]).GetInt32());
        Assert.Equal("csrf_failed", body["code"].ToString());
    }

    [Fact]
    public async Task Mutation_with_a_token_succeeds()
    {
        var client = _factory.CreateClient();
        var name = UniqueName();

        var resp = await client.PostAsJsonWithCsrfAsync("/api/auth/signup",
            new { userName = name, email = $"{name}@example.com", password = "Password1!" });

        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
    }

    [Fact]
    public async Task Get_requests_need_no_token()
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonWithCsrfAsync("/api/auth/login",
            new { userName = "admin", password = "AdminPass1!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var me = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task A_token_from_a_different_client_is_rejected()
    {
        var tokenHolder = _factory.CreateClient();
        var token = await tokenHolder.GetCsrfTokenAsync();

        var attacker = _factory.CreateClient();
        var name = UniqueName();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/signup")
        {
            Content = JsonContent.Create(
                new { userName = name, email = $"{name}@example.com", password = "Password1!" })
        };
        request.Headers.Add("X-XSRF-TOKEN", token);

        var resp = await attacker.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        var body = await resp.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.Equal("csrf_failed", body!["code"].ToString());
    }

    [Fact]
    public async Task An_authenticated_mutation_without_a_token_returns_403()
    {
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonWithCsrfAsync("/api/auth/login",
            new { userName = "admin", password = "AdminPass1!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var logout = await client.PostAsync("/api/auth/logout", content: null);

        Assert.Equal(HttpStatusCode.Forbidden, logout.StatusCode);
        var body = await logout.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.Equal("csrf_failed", body!["code"].ToString());
    }

    [Fact]
    public async Task A_token_fetched_before_login_is_rejected_after_login()
    {
        var client = _factory.CreateClient();
        var staleToken = await client.GetCsrfTokenAsync();

        var login = await client.PostAsJsonWithCsrfAsync("/api/auth/login",
            new { userName = "admin", password = "AdminPass1!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var logout = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        logout.Headers.Add("X-XSRF-TOKEN", staleToken);
        var resp = await client.SendAsync(logout);

        Assert.Equal(HttpStatusCode.Forbidden, resp.StatusCode);
        var body = await resp.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        Assert.Equal("csrf_failed", body!["code"].ToString());
    }

    [Fact]
    public async Task Csrf_endpoint_returns_a_token_matching_the_XSRF_TOKEN_cookie()
    {
        var client = _factory.CreateClient();

        var resp = await client.GetAsync("/api/auth/csrf");

        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var body = await resp.Content.ReadFromJsonAsync<CsrfTokenResponse>();
        Assert.False(string.IsNullOrWhiteSpace(body!.Token));

        var xsrf = resp.Headers.GetValues("Set-Cookie")
            .Single(c => c.StartsWith("XSRF-TOKEN=", StringComparison.Ordinal));
        Assert.Contains($"XSRF-TOKEN={body.Token}", xsrf);
    }

    [Fact]
    public async Task Csrf_endpoint_sets_a_javascript_readable_XSRF_TOKEN_cookie()
    {
        var client = _factory.CreateClient();

        var resp = await client.GetAsync("/api/auth/csrf");

        var setCookies = resp.Headers.GetValues("Set-Cookie").ToList();
        var xsrf = Assert.Single(setCookies, c => c.StartsWith("XSRF-TOKEN=", StringComparison.Ordinal));

        Assert.DoesNotContain("httponly", xsrf, StringComparison.OrdinalIgnoreCase);
    }
}
