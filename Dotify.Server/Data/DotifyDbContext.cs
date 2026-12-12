using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Dotify.Server.Data;

public class DotifyDbContext(DbContextOptions<DotifyDbContext> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<Artist> Artists => Set<Artist>();
    public DbSet<Album> Albums => Set<Album>();
    public DbSet<Track> Tracks => Set<Track>();
    public DbSet<Playlist> Playlists => Set<Playlist>();
    public DbSet<PlaylistTrack> PlaylistTracks => Set<PlaylistTrack>();
    public DbSet<Favorite> Favorites => Set<Favorite>();
    public DbSet<ImportJob> ImportJobs => Set<ImportJob>();
    public DbSet<ImportJobFile> ImportJobFiles => Set<ImportJobFile>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<Artist>().HasIndex(a => a.Name).IsUnique();
        b.Entity<Album>().HasIndex(a => new { a.ArtistId, a.Title }).IsUnique();
        b.Entity<Track>().HasIndex(t => t.AudioHash).IsUnique();
        // SQL Server forbids multiple cascade paths: Artist -> Track exists both directly and
        // via Album. Keep the Album chain cascading; the direct FK must not cascade.
        b.Entity<Track>()
            .HasOne(t => t.Artist).WithMany().HasForeignKey(t => t.ArtistId)
            .OnDelete(DeleteBehavior.NoAction);
        b.Entity<PlaylistTrack>().HasKey(pt => new { pt.PlaylistId, pt.TrackId });
        b.Entity<PlaylistTrack>()
            .HasOne<Playlist>().WithMany(p => p.Tracks).HasForeignKey(pt => pt.PlaylistId)
            .OnDelete(DeleteBehavior.Cascade);
        b.Entity<Favorite>().HasKey(f => new { f.UserId, f.TrackId });

        // Unconstrained string? maps to nvarchar(max), which is stored off-row
        // and cannot be indexed.
        b.Entity<Album>().Property(a => a.License).HasMaxLength(100);
        b.Entity<Album>().Property(a => a.LicenseUrl).HasMaxLength(500);
        b.Entity<Album>().Property(a => a.Attribution).HasMaxLength(300);
        b.Entity<Album>().Property(a => a.SourceUrl).HasMaxLength(500);
        b.Entity<Track>().Property(t => t.License).HasMaxLength(100);
        b.Entity<Track>().Property(t => t.LicenseUrl).HasMaxLength(500);
        b.Entity<Track>().Property(t => t.Attribution).HasMaxLength(300);
        b.Entity<Track>().Property(t => t.SourceUrl).HasMaxLength(500);

        // The real guarantee behind "skip a known item before downloading". The
        // service check in front of it is what turns a violation into a 409.
        b.Entity<ImportJob>().HasIndex(j => new { j.SourceName, j.ItemIdentifier }).IsUnique();
        b.Entity<ImportJob>().Property(j => j.SourceName).HasMaxLength(50);
        b.Entity<ImportJob>().Property(j => j.ItemIdentifier).HasMaxLength(200);
        b.Entity<ImportJob>().Property(j => j.ItemTitle).HasMaxLength(300);
        b.Entity<ImportJob>().Property(j => j.Error).HasMaxLength(1000);
        b.Entity<ImportJob>()
            .HasMany(j => j.Files).WithOne().HasForeignKey(f => f.ImportJobId)
            .OnDelete(DeleteBehavior.Cascade);
        b.Entity<ImportJobFile>().Property(f => f.FileName).HasMaxLength(400);
        b.Entity<ImportJobFile>().Property(f => f.Status).HasMaxLength(20);
        b.Entity<ImportJobFile>().Property(f => f.Reason).HasMaxLength(200);
    }
}
