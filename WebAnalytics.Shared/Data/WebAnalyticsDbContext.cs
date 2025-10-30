using Microsoft.EntityFrameworkCore;
using WebAnalytics.Shared.Entities;

namespace WebAnalytics.Shared.Data;

public class WebAnalyticsDbContext : DbContext
{
    public WebAnalyticsDbContext(DbContextOptions<WebAnalyticsDbContext> options)
        : base(options) { }

    public DbSet<User> Users { get; set; }
    public DbSet<RawData> RawData { get; set; }
    public DbSet<DailyStats> DailyStats { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // User configuration
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Email).IsRequired().HasMaxLength(255);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(255);
            entity.Property(e => e.PasswordHash).IsRequired();
            entity.HasIndex(e => e.Email).IsUnique();
        });

        // RawData configuration
        modelBuilder.Entity<RawData>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Page).IsRequired().HasMaxLength(500);
            entity.Property(e => e.PerformanceScore).HasPrecision(5, 2);
            entity.HasIndex(e => new { e.Date, e.Page });
        });

        // DailyStats configuration
        modelBuilder.Entity<DailyStats>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.AvgPerformance).HasPrecision(5, 2);
            entity.HasIndex(e => e.Date).IsUnique();
        });
    }
}
