using Artisans.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Artisans.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Trade> Trades => Set<Trade>();
    public DbSet<ServiceArea> ServiceAreas => Set<ServiceArea>();
    public DbSet<ArtisanProfile> ArtisanProfiles => Set<ArtisanProfile>();
    public DbSet<ProfilePhoto> ProfilePhotos => Set<ProfilePhoto>();
    public DbSet<IdDocument> IdDocuments => Set<IdDocument>();
    public DbSet<ContactEvent> ContactEvents => Set<ContactEvent>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<OtpChallenge> OtpChallenges => Set<OtpChallenge>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<SearchEvent> SearchEvents => Set<SearchEvent>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.HasIndex(x => x.Phone).IsUnique();
            e.Property(x => x.Phone).HasMaxLength(20).IsRequired();
            e.Property(x => x.Name).HasMaxLength(120);
            e.HasOne(x => x.ArtisanProfile)
                .WithOne(x => x.User)
                .HasForeignKey<ArtisanProfile>(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Trade>(e =>
        {
            e.HasIndex(x => x.Slug).IsUnique();
            e.Property(x => x.Name).HasMaxLength(60).IsRequired();
            e.Property(x => x.Slug).HasMaxLength(60).IsRequired();
        });

        b.Entity<ServiceArea>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(80).IsRequired();
            e.Property(x => x.Region).HasMaxLength(80);
            e.HasIndex(x => new { x.Name, x.Region }).IsUnique();
        });

        b.Entity<ArtisanProfile>(e =>
        {
            e.Property(x => x.DisplayName).HasMaxLength(120).IsRequired();
            e.Property(x => x.Bio).HasMaxLength(1000);
            e.Property(x => x.WhatsAppNumber).HasMaxLength(20).IsRequired();
            e.Property(x => x.RejectionReason).HasMaxLength(500);
            // Hot path for search: list approved, available artisans in a trade (SR-10, SR-12).
            e.HasIndex(x => new { x.Status, x.IsAvailable, x.TradeId });
            e.HasOne(x => x.Trade).WithMany(t => t.Artisans).HasForeignKey(x => x.TradeId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ServiceArea).WithMany(a => a.Artisans).HasForeignKey(x => x.ServiceAreaId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ProfilePhoto>(e =>
        {
            e.Property(x => x.FileKey).HasMaxLength(300).IsRequired();
            e.Property(x => x.PreviewKey).HasMaxLength(300).IsRequired();
            e.HasOne(x => x.ArtisanProfile).WithMany(p => p.Photos)
                .HasForeignKey(x => x.ArtisanProfileId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<IdDocument>(e =>
        {
            e.Property(x => x.FileKey).HasMaxLength(300).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
            e.HasOne(x => x.ArtisanProfile).WithMany(p => p.IdDocuments)
                .HasForeignKey(x => x.ArtisanProfileId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ContactEvent>(e =>
        {
            e.HasIndex(x => new { x.ArtisanProfileId, x.CreatedAt });
            e.HasIndex(x => new { x.CustomerId, x.ArtisanProfileId });
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ArtisanProfile).WithMany(p => p.ContactEvents)
                .HasForeignKey(x => x.ArtisanProfileId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Review>(e =>
        {
            // One review per customer per artisan (SR-21).
            e.HasIndex(x => new { x.CustomerId, x.ArtisanProfileId }).IsUnique();
            e.Property(x => x.Comment).HasMaxLength(600);
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ArtisanProfile).WithMany(p => p.Reviews)
                .HasForeignKey(x => x.ArtisanProfileId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Report>(e =>
        {
            e.Property(x => x.Reason).HasMaxLength(600).IsRequired();
            e.HasIndex(x => x.Status);
            e.HasOne(x => x.Reporter).WithMany().HasForeignKey(x => x.ReporterId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<OtpChallenge>(e =>
        {
            e.Property(x => x.Phone).HasMaxLength(20).IsRequired();
            e.Property(x => x.CodeHash).IsRequired();
            e.HasIndex(x => new { x.Phone, x.ConsumedAt });
        });

        b.Entity<AuditLog>(e =>
        {
            e.Property(x => x.Action).HasMaxLength(80).IsRequired();
            e.Property(x => x.TargetType).HasMaxLength(40).IsRequired();
            e.Property(x => x.Details).HasMaxLength(1000);
            e.HasIndex(x => x.CreatedAt);
        });

        b.Entity<SearchEvent>(e =>
        {
            e.Property(x => x.TradeSlug).HasMaxLength(60);
            e.HasIndex(x => x.CreatedAt);
        });

        // SQLite (dev/test) has no native DateTimeOffset and cannot ORDER BY one. Store it as a
        // sortable binary value there. PostgreSQL (production) keeps native timestamptz.
        if (Database.IsSqlite())
        {
            var converter = new DateTimeOffsetToBinaryConverter();
            foreach (var entity in b.Model.GetEntityTypes())
                foreach (var property in entity.GetProperties())
                    if (property.ClrType == typeof(DateTimeOffset) || property.ClrType == typeof(DateTimeOffset?))
                        property.SetValueConverter(converter);
        }
    }
}
