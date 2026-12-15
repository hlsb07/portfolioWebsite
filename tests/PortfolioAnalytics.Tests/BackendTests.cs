using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using PortfolioAnalytics.Modern;
using Xunit;

public class MetricsTests
{
    [Fact] public void ScrollAndEngagementUsePageViewsAndWeightedSums()
    {
        var day = new DateOnly(2026, 12, 10);
        var result = MetricsService.Summarize(day, [new() { SessionHash = "a", MaxScroll = 100, ActiveMs = 1000 }, new() { SessionHash = "a", MaxScroll = 25, ActiveMs = 30000 }]);
        Assert.Equal(2, result.Views); Assert.Equal(1, result.Sessions);
        Assert.Equal(125, result.ScrollSum); Assert.Equal(31000, result.ActiveMs); Assert.Equal(2, result.Engaged);
    }
    [Fact] public void BerlinDayAndWeekFollowLocalCalendar()
    {
        Assert.Equal(new DateOnly(2026, 3, 30), Calendar.Day(new DateTime(2026, 3, 29, 22, 30, 0, DateTimeKind.Utc)));
        Assert.Equal(new DateOnly(2025, 12, 29), Calendar.WeekStart(new DateOnly(2026, 1, 1)));
        Assert.Equal(new DateTime(2026, 3, 29, 22, 0, 0, DateTimeKind.Utc), Calendar.DayEnd(new DateTime(2026, 3, 29, 0, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(new DateOnly(2026, 10, 25), Calendar.Day(new DateTime(2026, 10, 25, 1, 30, 0, DateTimeKind.Utc)));
    }
    [Fact] public void PayloadBoundsRejectUnknownSectionsAndImpossibleDurations()
    {
        Assert.False(PrivacyEndpoints.ValidSnapshot(new(Guid.NewGuid(), 1, 100, 25, new() { ["email"] = 1 })));
        Assert.False(PrivacyEndpoints.ValidSnapshot(new(Guid.NewGuid(), 1, -1, 25, new())));
        Assert.False(PrivacyEndpoints.ValidSnapshot(new(Guid.NewGuid(), 1, 100, 101, new())));
        Assert.True(PrivacyEndpoints.ValidSnapshot(new(Guid.NewGuid(), 1, 1000, 100, new() { ["hero"] = 1000 })));
    }
}

public sealed class TestApplication : WebApplicationFactory<Program>
{
    public TestApplication()
    {
        // Minimal-host configuration is read before ConfigureTestServices. Override the
        // process configuration before the entry point, never contact its default DB.
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", Connection);
        Environment.SetEnvironmentVariable("Site__PublicPath", "");
        Environment.SetEnvironmentVariable("Site__KeysPath", Path.Combine(Path.GetTempPath(), "portfolio-test-keys"));
        Environment.SetEnvironmentVariable("Site__Origins__0", "https://localhost");
        Environment.SetEnvironmentVariable("Site__MailEnabled", "false");
        Environment.SetEnvironmentVariable("Site__ReportsEnabled", "false");
    }
    public static string Connection
    {
        get
        {
            var value = Environment.GetEnvironmentVariable("PORTFOLIO_TEST_DATABASE") ?? throw new InvalidOperationException("PORTFOLIO_TEST_DATABASE auf eine isolierte Testdatenbank setzen.");
            var parsed = new NpgsqlConnectionStringBuilder(value);
            if (parsed.Host is not ("localhost" or "127.0.0.1") || parsed.Database?.StartsWith("portfolio_test", StringComparison.Ordinal) != true) throw new InvalidOperationException("Nur lokale portfolio_test-Datenbanken sind erlaubt.");
            return value;
        }
    }
    protected override void ConfigureWebHost(IWebHostBuilder b)
    {
        b.UseEnvironment("Development");
        b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = Connection, ["Site:PublicPath"] = "", ["Site:KeysPath"] = Path.Combine(Path.GetTempPath(), "portfolio-test-keys"),
            ["Site:Origins:0"] = "https://localhost", ["Site:MailEnabled"] = "false", ["Site:ReportsEnabled"] = "false"
        }));
        b.ConfigureTestServices(s => {
            s.RemoveAll<Microsoft.Extensions.Hosting.IHostedService>();
            s.RemoveAll<IMessageDelivery>();
            s.AddSingleton<IMessageDelivery>(new FakeDelivery());
        });
    }
}

public class HttpAndDatabaseTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    [Fact]
    public async Task OutboxEncryptsContentAndReportRetriesDoNotDuplicate()
    {
        await using var app = new TestApplication();
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PrivacyDbContext>();
        await db.Database.MigrateAsync();
        await db.MailQueue.ExecuteDeleteAsync();
        var settings = scope.ServiceProvider.GetRequiredService<SiteSettings>();
        settings.MailEnabled = true; settings.ReportsEnabled = true;
        var fake = new FakeDelivery();
        var mail = new MailService(db, settings, scope.ServiceProvider.GetRequiredService<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>(), fake, new FixedClock());
        var metrics = new MetricsService(db, settings);
        await mail.QueueReport(metrics, default); await mail.QueueReport(metrics, default);
        Assert.Equal(1, await db.MailQueue.CountAsync());
        await mail.Flush(default); await mail.QueueReport(metrics, default); await mail.Flush(default);
        Assert.Equal(1, fake.Count);
        Assert.Equal("", (await db.MailQueue.SingleAsync()).ProtectedContent);
        await db.MailQueue.ExecuteDeleteAsync(); db.ChangeTracker.Clear();
        mail.Queue(new("Private subject", "Private message", "private@example.invalid")); await db.SaveChangesAsync();
        Assert.DoesNotContain("Private", (await db.MailQueue.SingleAsync()).ProtectedContent);
        fake.Uncertain = true;
        await mail.Flush(default); await mail.Flush(default);
        Assert.Equal("uncertain", (await db.MailQueue.SingleAsync()).State);
        Assert.Equal(2, fake.Count);
        using var client = app.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        client.DefaultRequestHeaders.Add("Origin", "https://localhost"); client.DefaultRequestHeaders.Add("X-Portfolio-Request", "1");
        var contact = new { name = "Local test", email = "test@example.invalid", message = "A purely local contact test.", honeyPot = "" };
        Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync("/api/contact/submit", contact)).StatusCode);
        db.MailQueue.AddRange(Enumerable.Range(0, 100).Select(_ => new MailItem { CreatedAt = DateTime.UtcNow, State = "sent" }));
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsJsonAsync("/api/contact/submit", contact)).StatusCode);
    }
    [Fact]
    public async Task ConsentIsolationRevocationAuthenticationAndAggregation()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("Origin", "https://localhost");
        client.DefaultRequestHeaders.Add("X-Portfolio-Request", "1");
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PrivacyDbContext>();
        await db.Database.ExecuteSqlRawAsync("DROP SCHEMA IF EXISTS portfolio_v2 CASCADE");
        var legacyOptions = new DbContextOptionsBuilder<PortfolioAnalytics.Data.AnalyticsDbContext>().UseNpgsql(TestApplication.Connection)
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.RelationalEventId.PendingModelChangesWarning)).Options;
        await using var legacy = new PortfolioAnalytics.Data.AnalyticsDbContext(legacyOptions);
        await legacy.Database.MigrateAsync();
        var legacyId = Guid.NewGuid().ToString();
        legacy.Sessions.Add(new PortfolioAnalytics.Models.Session { SessionId = legacyId, CreatedAt = DateTime.UtcNow, LastActivity = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddMinutes(30), DeviceCategory = "Desktop" });
        await legacy.SaveChangesAsync();
        await db.Database.MigrateAsync();
        Assert.True(await legacy.Sessions.AnyAsync(x => x.SessionId == legacyId));
        // Dedicated test DB is reset so counters and identity lockout are deterministic.
        await db.Database.ExecuteSqlRawAsync("TRUNCATE portfolio_v2.\"AnalysisSessions\", portfolio_v2.\"DayMetrics\", portfolio_v2.\"MailQueue\", portfolio_v2.\"AspNetUsers\" CASCADE");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/contact/test", new { toEmail = "nobody@example.invalid" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/analytics/stats?password=change-me-in-production")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/analytics/basic", new { path = "/" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/stats")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/analytics/session", new { device = "desktop" })).StatusCode);
        await client.PostAsJsonAsync("/api/privacy/consent", new { accepted = false });
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/analytics/session", new { device = "desktop" })).StatusCode);
        var consent = await client.PostAsJsonAsync("/api/privacy/consent", new { accepted = true });
        Assert.Equal(HttpStatusCode.OK, consent.StatusCode);
        Assert.All(consent.Headers.GetValues("Set-Cookie").Where(x => x.StartsWith("portfolio_")), x => { Assert.Contains("secure", x); Assert.Contains("httponly", x); });
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/analytics/session", new { device = "desktop" })).StatusCode);
        var first = Guid.NewGuid(); var second = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/analytics/views", new { id = first, page = "portfolio" })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/analytics/views", new { id = second, page = "portfolio" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/analytics/views", new { id = Guid.NewGuid(), page = "<img onerror=alert(1)>" })).StatusCode);
        await db.PageViews.ExecuteUpdateAsync(s => s.SetProperty(x => x.StartedAt, DateTime.UtcNow.AddMinutes(-1)));
        var snapshot = new { items = new[] { new { id = first, sequence = 2, activeMs = 30000, maxScroll = 100, sections = new { hero = 30000 } } } };
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/analytics/batch", snapshot)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/analytics/batch", snapshot)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/analytics/batch", new { items = new[] { new { id = first, sequence = 1, activeMs = 1000, maxScroll = 25, sections = new { hero = 1000 } } } })).StatusCode);
        db.ChangeTracker.Clear();
        Assert.Equal(30000, (await db.PageViews.FindAsync(first))!.ActiveMs);
        Assert.Equal(0, (await db.PageViews.FindAsync(second))!.ActiveMs);
        using var stranger = app.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        stranger.DefaultRequestHeaders.Add("Origin", "https://localhost"); stranger.DefaultRequestHeaders.Add("X-Portfolio-Request", "1");
        await stranger.PostAsJsonAsync("/api/privacy/consent", new { accepted = true });
        await stranger.PostAsJsonAsync("/api/analytics/session", new { device = "desktop" });
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.PostAsJsonAsync("/api/analytics/batch", snapshot)).StatusCode);
        await client.PostAsJsonAsync("/api/privacy/consent", new { accepted = false });
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync("/api/analytics/batch", snapshot)).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.PostAsJsonAsync("/api/contact/submit", new { name = "Test", email = "test@example.invalid", message = "Nur ein lokaler Test", honeyPot = "" })).StatusCode);
        Assert.Equal(0, await db.MailQueue.CountAsync());
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = new IdentityUser("admin") { TwoFactorEnabled = true, LockoutEnabled = true };
        await users.CreateAsync(user, "Only-A-Local-Test-Password-123!");
        const string key = "JBSWY3DPEHPK3PXP";
        await users.SetAuthenticationTokenAsync(user, "[AspNetUserStore]", "AuthenticatorKey", key);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/admin/login", new { password = "Only-A-Local-Test-Password-123!", code = "000000" })).StatusCode);
        var token = await client.GetFromJsonAsync<JsonElement>("/api/admin/csrf");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token.GetProperty("token").GetString());
        var otp = Otp(key);
        var signedIn = await client.PostAsJsonAsync("/api/admin/login", new { password = "Only-A-Local-Test-Password-123!", code = otp });
        Assert.Equal(HttpStatusCode.NoContent, signedIn.StatusCode);
        var oldTicket = signedIn.Headers.GetValues("Set-Cookie").First(x => x.StartsWith("portfolio_admin=")).Split(';')[0];
        token = await client.GetFromJsonAsync<JsonElement>("/api/admin/csrf");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN"); client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token.GetProperty("token").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/admin/login", new { password = "Only-A-Local-Test-Password-123!", code = otp })).StatusCode);
        var stats = await client.GetFromJsonAsync<JsonElement>("/api/admin/stats?period=week");
        Assert.Equal(2, stats.GetProperty("views").GetInt32());
        Assert.Equal(50, stats.GetProperty("averageMaxScroll").GetDouble());
        token = await client.GetFromJsonAsync<JsonElement>("/api/admin/csrf");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN"); client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token.GetProperty("token").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/admin/logout", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/stats")).StatusCode);
        using var replay = app.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false });
        replay.DefaultRequestHeaders.Add("Cookie", oldTicket);
        Assert.Equal(HttpStatusCode.Unauthorized, (await replay.GetAsync("/api/admin/stats")).StatusCode);
        var old = Calendar.Day(DateTime.UtcNow).AddDays(-9);
        await db.PageViews.ExecuteUpdateAsync(s => s.SetProperty(x => x.Day, old));
        await db.AnalysisSessions.ExecuteUpdateAsync(s => s.SetProperty(x => x.Day, old).SetProperty(x => x.CreatedAt, DateTime.UtcNow.AddDays(-9)));
        db.ChangeTracker.Clear();
        var metrics = scope.ServiceProvider.GetRequiredService<MetricsService>();
        using var concurrentScope = app.Services.CreateScope();
        var concurrentMetrics = concurrentScope.ServiceProvider.GetRequiredService<MetricsService>();
        await Task.WhenAll(metrics.Maintain(default), concurrentMetrics.Maintain(default));
        await metrics.Maintain(default);
        Assert.Equal(0, await db.PageViews.CountAsync());
        Assert.Equal(1, await db.DayMetrics.CountAsync());
        Assert.Equal(2, (await db.DayMetrics.SingleAsync()).Views);
        var after = JsonSerializer.SerializeToElement(await metrics.Range(old, old, default), Json);
        Assert.Equal(2, after.GetProperty("views").GetInt32());
        // Requests cannot spoof the trusted public origin.
        stranger.DefaultRequestHeaders.Remove("Origin"); stranger.DefaultRequestHeaders.Add("Origin", "https://evil.invalid");
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.PostAsJsonAsync("/api/privacy/consent", new { accepted = true })).StatusCode);
    }
    private static string Otp(string key)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bits = string.Concat(key.Select(x => Convert.ToString(alphabet.IndexOf(x), 2).PadLeft(5, '0')));
        var secret = Enumerable.Range(0, bits.Length / 8).Select(i => Convert.ToByte(bits.Substring(i * 8, 8), 2)).ToArray();
        var step = BitConverter.GetBytes(IPAddress.HostToNetworkOrder(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30));
        var hash = HMACSHA1.HashData(secret, step); var o = hash[^1] & 15;
        var number = ((hash[o] & 127) << 24) | (hash[o + 1] << 16) | (hash[o + 2] << 8) | hash[o + 3];
        return (number % 1000000).ToString("D6");
    }
}

public sealed class FixedClock : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => new(2026, 12, 14, 8, 0, 0, TimeSpan.Zero);
}
public sealed class FakeDelivery : IMessageDelivery
{
    public int Count;
    public bool Uncertain;
    public Task Send(MailService.Content content, CancellationToken ct)
    {
        Count++;
        if (Uncertain) throw new UncertainDeliveryException();
        return Task.CompletedTask;
    }
}
