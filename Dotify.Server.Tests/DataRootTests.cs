using Dotify.Server.Data;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace Dotify.Server.Tests;

public class DataRootTests
{
    private sealed class StubEnvironment : IHostEnvironment
    {
        public string ApplicationName { get; set; } = "Dotify.API";
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; } = Path.Combine("C:", "src", "Dotify.Server");
        public IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    [Fact]
    public void Configured_data_root_wins()
    {
        var options = new DotifyOptions { DataRoot = Path.Combine("D:", "media") };

        Assert.Equal(Path.Combine("D:", "media"), options.ResolveDataRoot(new StubEnvironment()));
    }

    [Fact]
    public void Default_data_root_is_outside_the_content_root()
    {
        var env = new StubEnvironment();
        var resolved = new DotifyOptions().ResolveDataRoot(env);

        Assert.DoesNotContain(env.ContentRootPath, resolved, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Default_data_root_cannot_collide_with_the_source_Data_folder()
    {
        var resolved = new DotifyOptions().ResolveDataRoot(new StubEnvironment());

        Assert.Equal(
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Dotify",
                "data"),
            resolved);
    }
}
