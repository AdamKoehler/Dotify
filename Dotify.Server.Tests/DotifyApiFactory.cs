using Dotify.Server.Features.Admin;
using Dotify.Server.Features.Auth;
using Dotify.Server.Features.Import;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.MsSql;

namespace Dotify.Server.Tests;

public class DotifyApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _sql = new MsSqlBuilder().Build();
    public string DataRoot { get; } =
        Path.Combine(Path.GetTempPath(), "dotify-tests", Guid.NewGuid().ToString("N"));
    public FakeEmailSender Emails { get; } = new();
    public FakeTagReader Tags { get; } = new();
    public FakeImportSource Imports { get; } = new();

    public async Task InitializeAsync() => await _sql.StartAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(DataRoot);
        var conn = new SqlConnectionStringBuilder(_sql.GetConnectionString())
        {
            InitialCatalog = "dotify"
        };
        builder.UseSetting("ConnectionStrings:dotify", conn.ConnectionString);
        builder.UseSetting("Dotify:DataRoot", DataRoot);
        builder.UseSetting("Dotify:Admin:UserName", "admin");
        builder.UseSetting("Dotify:Admin:Email", "admin@dotify.local");
        builder.UseSetting("Dotify:Admin:Password", "AdminPass1!");
        builder.UseSetting("Dotify:PublicBaseUrl", "http://localhost:5173");

        // Raised so a class performing many logins is not throttled. Lockout is deliberately
        // left at its real value: LockoutTests depends on MaxFailedAccessAttempts being 5.
        builder.UseSetting("Dotify:Auth:LoginAttemptsPerMinute", "10000");
        builder.UseSetting("Dotify:Auth:SignupsPerHour", "10000");
        builder.UseSetting("Dotify:Auth:PasswordResetsPerHour", "10000");
        builder.UseSetting("Dotify:Auth:ConfirmationResendsPerHour", "10000");

        // The runner polls, and a test that queues a job then waits for it would
        // otherwise spend the production 5 seconds per iteration.
        builder.UseSetting("Dotify:Import:PollSeconds", "1");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);

            // Substituted so upload fixtures can be arbitrary bytes instead of
            // validly encoded audio.
            services.RemoveAll<ITagReader>();
            services.AddSingleton<ITagReader>(Tags);

            // Substituted so tests need no network. The real source's parsing and
            // selection rules are covered by ArchiveOrgFormatSelectionTests.
            services.RemoveAll<IImportSource>();
            services.AddSingleton<IImportSource>(Imports);
        });
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _sql.DisposeAsync();
        try { Directory.Delete(DataRoot, recursive: true); } catch { }
    }
}
