using System.Net.Http.Json;

namespace Dotify.Server.Tests;

internal sealed record CsrfTokenResponse(string Token);

// Each call fetches a fresh token on the same client. Request tokens are bound to the current
// identity, so a token cached across a login or logout would be rejected — re-fetching per
// request is also exactly what the SPA has to do.
internal static class CsrfClientExtensions
{
    private const string HeaderName = "X-XSRF-TOKEN";

    internal static async Task<string> GetCsrfTokenAsync(this HttpClient client)
    {
        var resp = await client.GetAsync("/api/auth/csrf");
        resp.EnsureSuccessStatusCode();

        var body = await resp.Content.ReadFromJsonAsync<CsrfTokenResponse>();
        return body!.Token;
    }

    internal static Task<HttpResponseMessage> PostAsJsonWithCsrfAsync<T>(
        this HttpClient client, string url, T body) =>
        client.SendWithCsrfAsync(HttpMethod.Post, url, JsonContent.Create(body));

    internal static Task<HttpResponseMessage> PostWithCsrfAsync(
        this HttpClient client, string url, HttpContent? content) =>
        client.SendWithCsrfAsync(HttpMethod.Post, url, content);

    private static async Task<HttpResponseMessage> SendWithCsrfAsync(
        this HttpClient client, HttpMethod method, string url, HttpContent? content)
    {
        var token = await client.GetCsrfTokenAsync();

        var request = new HttpRequestMessage(method, url) { Content = content };
        request.Headers.Add(HeaderName, token);

        return await client.SendAsync(request);
    }
}
