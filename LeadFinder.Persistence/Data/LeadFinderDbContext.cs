using LeadFinder.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace LeadFinder.Persistence.Data;

public sealed class LeadFinderDbContext(DbContextOptions<LeadFinderDbContext> options) : DbContext(options)
{
    public DbSet<SearchRunEntity> SearchRuns => Set<SearchRunEntity>();
    public DbSet<SolicitorEntity> Solicitors => Set<SolicitorEntity>();
    public DbSet<LocationJobEntity> LocationJobs => Set<LocationJobEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SearchRunEntity>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RequestedLocationsCsv).IsRequired();
            entity.Property(x => x.RequestFingerprint).IsRequired();
            entity.Property(x => x.IdempotencyKey).HasMaxLength(200);
            entity.Property(x => x.Status).HasConversion<int>();
            entity.HasIndex(x => x.IdempotencyKey).IsUnique();
            entity.HasMany(x => x.Solicitors)
                .WithOne(x => x.Run)
                .HasForeignKey(x => x.RunId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(x => x.LocationJobs)
                .WithOne(x => x.Run)
                .HasForeignKey(x => x.RunId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SolicitorEntity>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(300).IsRequired();
            entity.Property(x => x.SearchLocation).HasMaxLength(100).IsRequired();
            entity.HasIndex(x => new { x.RunId, x.Name, x.SearchLocation, x.Phone });
        });

        modelBuilder.Entity<LocationJobEntity>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Location).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Status).HasConversion<int>();
            entity.HasIndex(x => new { x.RunId, x.Location }).IsUnique();
        });
    }
}

public sealed class SearchRunEntity
{
    public Guid Id { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public SearchRunStatus Status { get; set; }
    public string RequestedLocationsCsv { get; set; } = string.Empty;
    public string RequestFingerprint { get; set; } = string.Empty;
    public string? IdempotencyKey { get; set; }
    public string? ErrorMessage { get; set; }
    public List<SolicitorEntity> Solicitors { get; set; } = new();
    public List<LocationJobEntity> LocationJobs { get; set; } = new();
}

public sealed class LocationJobEntity
{
    public Guid Id { get; set; }
    public Guid RunId { get; set; }
    public SearchRunEntity? Run { get; set; }
    public string Location { get; set; } = string.Empty;
    public SearchRunStatus Status { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
}

public sealed class SolicitorEntity
{
    public Guid Id { get; set; }
    public Guid RunId { get; set; }
    public SearchRunEntity? Run { get; set; }

    public string Name { get; set; } = string.Empty;
    public string SearchLocation { get; set; } = string.Empty;
    public string? ListedLocation { get; set; }
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Website { get; set; }
    public decimal? Rating { get; set; }
    public int? ReviewCount { get; set; }
    public string? ProfileUrl { get; set; }
}
