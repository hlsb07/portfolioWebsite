using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PortfolioAnalytics.Modern;

public sealed class PrivacyDbContext(DbContextOptions<PrivacyDbContext> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<AnalysisSession> AnalysisSessions => Set<AnalysisSession>();
    public DbSet<PageView> PageViews => Set<PageView>();
    public DbSet<DayMetric> DayMetrics => Set<DayMetric>();
    public DbSet<MailItem> MailQueue => Set<MailItem>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.HasDefaultSchema("portfolio_v2");
        b.Entity<AnalysisSession>().HasKey(x => x.TokenHash);
        b.Entity<AnalysisSession>().Property(x => x.TokenHash).HasMaxLength(64);
        b.Entity<AnalysisSession>().HasIndex(x => x.ExpiresAt);
        b.Entity<PageView>().HasKey(x => x.Id);
        b.Entity<PageView>().HasIndex(x => new { x.SessionHash, x.Day });
        b.Entity<PageView>().HasIndex(x => x.Day);
        b.Entity<PageView>().Property(x => x.SectionsJson).HasColumnType("jsonb");
        b.Entity<PageView>().HasOne<AnalysisSession>().WithMany().HasForeignKey(x => x.SessionHash).OnDelete(DeleteBehavior.Cascade);
        b.Entity<DayMetric>().HasKey(x => new { x.Day, x.Page });
        b.Entity<DayMetric>().Property(x => x.SectionsJson).HasColumnType("jsonb");
        b.Entity<DayMetric>().Property(x => x.DevicesJson).HasColumnType("jsonb");
        b.Entity<MailItem>().HasKey(x => x.Id);
        b.Entity<MailItem>().HasIndex(x => x.UniqueKey).IsUnique();
        b.Entity<MailItem>().HasIndex(x => x.CreatedAt);
    }
}

// EF design commands never need production credentials or start background jobs.
public sealed class PrivacyDbFactory : IDesignTimeDbContextFactory<PrivacyDbContext>
{
    public PrivacyDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<PrivacyDbContext>()
        .UseNpgsql("Host=localhost;Database=portfolio_design;Username=design", pg => pg.MigrationsHistoryTable("__EFMigrationsHistory", "portfolio_v2")).Options);
}

public sealed class AnalysisSession
{
    public string TokenHash { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime MaximumAt { get; set; }
    public DateOnly Day { get; set; }
    public string ConsentVersion { get; set; } = "";
    public string Device { get; set; } = "unknown";
    public bool Revoked { get; set; }
}

public sealed class PageView
{
    public Guid Id { get; set; }
    public string SessionHash { get; set; } = "";
    public DateOnly Day { get; set; }
    public string Page { get; set; } = "portfolio";
    public long Sequence { get; set; }
    public long ActiveMs { get; set; }
    public int MaxScroll { get; set; }
    public string SectionsJson { get; set; } = "{}";
    public DateTime StartedAt { get; set; }
}

public sealed class DayMetric
{
    public DateOnly Day { get; set; }
    public string Page { get; set; } = "portfolio";
    public long Views { get; set; }
    public long Sessions { get; set; }
    public long ActiveMs { get; set; }
    public long ScrollSum { get; set; }
    public long Engaged { get; set; }
    public string DevicesJson { get; set; } = "{}";
    public string SectionsJson { get; set; } = "{}";
}

public sealed class MailItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UniqueKey { get; set; } = Guid.NewGuid().ToString();
    public string ProtectedContent { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime NextAttempt { get; set; }
    public string State { get; set; } = "pending";
    public int Attempts { get; set; }
}
