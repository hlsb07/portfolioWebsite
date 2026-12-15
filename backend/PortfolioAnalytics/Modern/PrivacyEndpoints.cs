using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace PortfolioAnalytics.Modern;

public static class PrivacyEndpoints
{
    public const string Version = "2026-12-10-v2";
    private const string DecisionCookie = "portfolio_consent";
    private const string SessionCookie = "portfolio_analysis";
    public static readonly HashSet<string> Sections = ["hero", "ueber-mich", "statements", "projekte", "lebenslauf", "abschluss", "kontakt"];
    public record Decision(bool Accepted);
    public record StartSession(string Device);
    public record StartView(Guid Id, string Page);
    public record Snapshot(Guid Id, long Sequence, long ActiveMs, int MaxScroll, Dictionary<string, long> Sections);
    public record Batch(Snapshot[] Items);

    public static void Map(WebApplication app)
    {
        var privacy = app.MapGroup("/api/privacy").RequireRateLimiting("public");
        privacy.MapGet("/state", (HttpContext c, IDataProtectionProvider dp) => Results.Ok(new { state = ReadDecision(c, dp), version = Version }));
        privacy.MapPost("/consent", async (Decision d, HttpContext c, IDataProtectionProvider dp, PrivacyDbContext db, SiteSettings settings, CancellationToken ct) =>
        {
            // Serialize revocation with event ingestion, including requests already in flight.
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var session = await LockedSession(c, db, ct);
            if (session != null) session.Revoked = true;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            var value = $"{(d.Accepted ? "accepted" : "rejected")}|{Version}|{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}";
            c.Response.Cookies.Append(DecisionCookie, dp.CreateProtector("consent-v2").Protect(value), Cookie(settings, DateTimeOffset.UtcNow.AddDays(182)));
            c.Response.Cookies.Delete(SessionCookie, Cookie(settings));
            // Clear legacy cookies on the same host without reading or retaining them.
            foreach (var name in new[] { "analytics_consent", "analytics_session" }) c.Response.Cookies.Delete(name, new CookieOptions { Path = "/", Secure = true, SameSite = SameSiteMode.Lax });
            return Results.Ok(new { state = d.Accepted ? "accepted" : "rejected", version = Version });
        });

        var analytics = app.MapGroup("/api/analytics").RequireRateLimiting("public");
        analytics.MapPost("/session", async (StartSession request, HttpContext c, IDataProtectionProvider dp, PrivacyDbContext db, SiteSettings settings, CancellationToken ct) =>
        {
            if (ReadDecision(c, dp) != "accepted") return Results.StatusCode(403);
            if (request.Device is not ("desktop" or "mobile" or "tablet" or "unknown")) return Results.BadRequest();
            var now = DateTime.UtcNow;
            var existing = await db.AnalysisSessions.FindAsync([TokenHash(c)], ct);
            if (Valid(existing, now)) return Results.Ok(new { expiresAt = existing!.ExpiresAt });
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var maximum = new[] { now.AddHours(4), Calendar.DayEnd(now) }.Min();
            var session = new AnalysisSession { TokenHash = Hash(token), CreatedAt = now, ExpiresAt = new[] { now.AddMinutes(30), maximum }.Min(), MaximumAt = maximum, Day = Calendar.Day(now), ConsentVersion = Version, Device = request.Device };
            db.AnalysisSessions.Add(session);
            await db.SaveChangesAsync(ct);
            var analysisCookie = Cookie(settings, new DateTimeOffset(session.MaximumAt));
            analysisCookie.IsEssential = false;
            c.Response.Cookies.Append(SessionCookie, token, analysisCookie);
            return Results.Ok(new { expiresAt = session.ExpiresAt });
        });
        analytics.MapPost("/views", async (StartView view, HttpContext c, IDataProtectionProvider dp, PrivacyDbContext db, CancellationToken ct) =>
        {
            if (view.Id == Guid.Empty || view.Page != "portfolio") return Results.BadRequest();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var session = await LockedSession(c, db, ct);
            if (ReadDecision(c, dp) != "accepted" || !Valid(session, DateTime.UtcNow)) return Results.StatusCode(403);
            var existing = await db.PageViews.FindAsync([view.Id], ct);
            if (existing != null) return existing.SessionHash == session!.TokenHash ? Results.NoContent() : Results.StatusCode(403);
            if (await db.PageViews.CountAsync(x => x.SessionHash == session!.TokenHash, ct) >= 100) return Results.StatusCode(429);
            db.PageViews.Add(new PageView { Id = view.Id, SessionHash = session!.TokenHash, Day = session.Day, Page = view.Page, StartedAt = DateTime.UtcNow });
            Touch(session);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Results.NoContent();
        });
        analytics.MapPost("/batch", async (Batch batch, HttpContext c, IDataProtectionProvider dp, PrivacyDbContext db, CancellationToken ct) =>
        {
            if (batch.Items is null || batch.Items.Length is < 1 or > 10 || batch.Items.Any(x => !ValidSnapshot(x))) return Results.BadRequest();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var session = await LockedSession(c, db, ct);
            if (ReadDecision(c, dp) != "accepted" || !Valid(session, DateTime.UtcNow)) return Results.StatusCode(403);
            foreach (var snapshot in batch.Items)
            {
                var view = await db.PageViews.FindAsync([snapshot.Id], ct);
                if (view is null || view.SessionHash != session!.TokenHash) return Results.StatusCode(403);
                if (snapshot.Sequence <= view.Sequence) continue;
                var elapsed = (long)(DateTime.UtcNow - view.StartedAt).TotalMilliseconds + 2000;
                if (snapshot.ActiveMs > elapsed) return Results.BadRequest();
                view.Sequence = snapshot.Sequence;
                view.ActiveMs = Math.Max(view.ActiveMs, snapshot.ActiveMs);
                view.MaxScroll = Math.Max(view.MaxScroll, snapshot.MaxScroll);
                var sections = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, long>>(view.SectionsJson)!;
                foreach (var (key, value) in snapshot.Sections) sections[key] = Math.Max(sections.GetValueOrDefault(key), value);
                view.SectionsJson = System.Text.Json.JsonSerializer.Serialize(sections);
            }
            Touch(session!);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Results.NoContent();
        });
        // Legacy analytics and password-query endpoints deliberately have no routes.
    }

    public static bool ValidSnapshot(Snapshot s) => s is not null && s.Id != Guid.Empty && s.Sequence is > 0 and <= 100000 && s.ActiveMs is >= 0 and <= 14400000 && s.MaxScroll is >= 0 and <= 100 && s.Sections != null && s.Sections.Count <= Sections.Count && s.Sections.All(x => Sections.Contains(x.Key) && x.Value is >= 0 and <= 14400000) && s.Sections.Values.Sum() <= s.ActiveMs + 1000;
    private static bool Valid(AnalysisSession? s, DateTime now) => s is { Revoked: false } && s.ExpiresAt > now && s.MaximumAt > now && s.Day == Calendar.Day(now) && s.ConsentVersion == Version;
    private static void Touch(AnalysisSession s) => s.ExpiresAt = new[] { DateTime.UtcNow.AddMinutes(30), s.MaximumAt }.Min();
    private static CookieOptions Cookie(SiteSettings settings, DateTimeOffset? expires = null) => new() { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = settings.PublicPath + "/api", Expires = expires, IsEssential = true };
    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)));
    private static string TokenHash(HttpContext c) => c.Request.Cookies.TryGetValue(SessionCookie, out var value) && value.Length == 64 ? Hash(value) : "";
    private static async Task<AnalysisSession?> LockedSession(HttpContext c, PrivacyDbContext db, CancellationToken ct)
    {
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock_shared(728341905)", ct);
        var hash = TokenHash(c);
        return (await db.AnalysisSessions.FromSqlInterpolated($"SELECT * FROM portfolio_v2.\"AnalysisSessions\" WHERE \"TokenHash\" = {hash} FOR UPDATE").ToListAsync(ct)).SingleOrDefault();
    }
    private static string ReadDecision(HttpContext c, IDataProtectionProvider dp)
    {
        try
        {
            var parts = dp.CreateProtector("consent-v2").Unprotect(c.Request.Cookies[DecisionCookie] ?? "").Split('|');
            if (parts.Length != 3 || parts[1] != Version || !long.TryParse(parts[2], out var seconds)) return "undecided";
            var issued = DateTimeOffset.FromUnixTimeSeconds(seconds);
            if (issued > DateTimeOffset.UtcNow || issued < DateTimeOffset.UtcNow.AddDays(-182)) return "undecided";
            return parts[0] is "accepted" or "rejected" ? parts[0] : "undecided";
        }
        catch (Exception e) when (e is CryptographicException or FormatException or ArgumentException) { return "undecided"; }
    }
}
