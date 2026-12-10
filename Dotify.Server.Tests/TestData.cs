using System.Net;
using System.Net.Http.Json;
using System.Text;
using Dotify.Server.Features.Admin;

namespace Dotify.Server.Tests;

/// <summary>
/// Shared setup for tests that need a populated library. Uploading through the
/// real endpoint rather than seeding the DbContext keeps these tests honest
/// about the shape the upload pipeline actually produces.
/// </summary>
public static class TestData
{
    public const string AdminUserName = "admin";
    public const string AdminPassword = "AdminPass1!";
    public const string ListenerPassword = "Password1!";

    private record UploadResultJson(string FileName, string Status, string? Reason, Guid? TrackId);

    public static async Task<HttpClient> AdminClientAsync(DotifyApiFactory factory)
    {
        var client = factory.CreateClient();
        var resp = await client.PostAsJsonWithCsrfAsync("/api/auth/login",
            new { userName = AdminUserName, password = AdminPassword });

        resp.EnsureSuccessStatusCode();
        return client;
    }

    public static async Task<HttpClient> ListenerClientAsync(DotifyApiFactory factory, string prefix)
    {
        var name = prefix + Guid.NewGuid().ToString("N")[..10];
        var client = factory.CreateClient();
        var resp = await client.PostAsJsonWithCsrfAsync("/api/auth/signup",
            new { userName = name, email = $"{name}@example.com", password = ListenerPassword });

        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return client;
    }

    /// <summary>
    /// Uploads one file and returns its track id, throwing if it was rejected so
    /// a broken fixture fails at the arrange step instead of as a confusing
    /// assertion later.
    /// </summary>
    public static async Task<Guid> UploadTrackAsync(
        HttpClient adminClient, string fileName, string content)
    {
        var part = new ByteArrayContent(Encoding.UTF8.GetBytes(content));
        var form = new MultipartFormDataContent { { part, "files", fileName } };

        var resp = await adminClient.PostWithCsrfAsync("/api/admin/tracks", form);
        resp.EnsureSuccessStatusCode();

        var results = await resp.Content.ReadFromJsonAsync<List<UploadResultJson>>();
        var result = results!.Single();

        if (result.Status != UploadService.Accepted)
        {
            throw new InvalidOperationException(
                $"Fixture upload of '{fileName}' was rejected: {result.Reason}.");
        }

        return result.TrackId!.Value;
    }
}
