using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace PortfolioAnalytics.Modern;

public sealed class MetricsService(PrivacyDbContext db, SiteSettings settings)
{
    public static DayMetric Summarize(DateOnly day, IEnumerable<PageView> source, IEnumerable<AnalysisSession>? sessions = null)
    {
        var views = source.ToArray();
        var sections = new Dictionary<string, long>();
        foreach (var view in views)
            foreach (var (key, value) in JsonSerializer.Deserialize<Dictionary<string, long>>(view.SectionsJson)!)
                sections[key] = sections.GetValueOrDefault(key) + value;
        var hashes = views.Select(x => x.SessionHash).ToHashSet();
        var devices = (sessions ?? []).Where(x => hashes.Contains(x.TokenHash)).GroupBy(x => x.Device).ToDictionary(x => x.Key, x => x.LongCount());
        return new() { DevicesJson = JsonSerializer.Serialize(devices), Day = day, Views = views.LongLength, Sessions = views.Select(x => x.SessionHash).Distinct().LongCount(), ActiveMs = views.Sum(x => x.ActiveMs), ScrollSum = views.Sum(x => (long)x.MaxScroll), Engaged = views.LongCount(x => x.ActiveMs >= 10000 || x.MaxScroll >= 75), SectionsJson = JsonSerializer.Serialize(sections) };
    }

    public async Task<object> Range(DateOnly start, DateOnly end, CancellationToken ct)
    {
        var days = await Days(start, end, ct);
        var views = days.Sum(x => x.Views);
        var devices = new Dictionary<string, long>();
        foreach (var day in days)
            foreach (var (key, value) in JsonSerializer.Deserialize<Dictionary<string, long>>(day.DevicesJson)!) devices[key] = devices.GetValueOrDefault(key) + value;
        var sectionTime = new Dictionary<string, long>();
        foreach (var day in days)
            foreach (var (key, value) in JsonSerializer.Deserialize<Dictionary<string, long>>(day.SectionsJson)!) sectionTime[key] = sectionTime.GetValueOrDefault(key) + value;
        return new
        {
            scope = "Nur Seitenansichten mit Analysezustimmung; keine eindeutigen Personen.", start, end,
            views, sessions = days.Sum(x => x.Sessions),
            averageActiveSeconds = views == 0 ? 0 : days.Sum(x => x.ActiveMs) / 1000d / views,
            averageMaxScroll = views == 0 ? 0 : days.Sum(x => x.ScrollSum) / (double)views,
            engagementRate = views == 0 ? 0 : 100d * days.Sum(x => x.Engaged) / views,
            devices = devices.Where(x => x.Value >= 5).Select(x => new { device = x.Key, sessions = x.Value }),
            trend = days.Select(x => new { day = x.Day, views = x.Views, sessions = x.Sessions }),
            // Suppress sparse breakdowns. No browser/device cross-tabulation or visitor list.
            sections = views < 5 ? [] : sectionTime.Select(x => new { section = x.Key, activeSeconds = x.Value / 1000d }).ToArray()
        };
    }

    public async Task<List<DayMetric>> Days(DateOnly start, DateOnly end, CancellationToken ct)
    {
        await using var read = db.Database.CurrentTransaction == null ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct) : null;
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock_shared(728341905)", ct);
        var aggregates = await db.DayMetrics.AsNoTracking().Where(x => x.Day >= start && x.Day <= end).ToListAsync(ct);
        var finalized = aggregates.Select(x => x.Day).ToArray();
        var raw = await db.PageViews.AsNoTracking().Where(x => x.Day >= start && x.Day <= end && !finalized.Contains(x.Day)).ToListAsync(ct);
        var sessions = await db.AnalysisSessions.AsNoTracking().Where(x => x.Day >= start && x.Day <= end).ToListAsync(ct);
        aggregates.AddRange(raw.GroupBy(x => x.Day).Select(g => Summarize(g.Key, g, sessions)));
        if (read != null) await read.CommitAsync(ct);
        return aggregates.OrderBy(x => x.Day).ToList();
    }

    public async Task Maintain(CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(728341902)", ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(728341905)", ct);
        var today = Calendar.Day(DateTime.UtcNow);
        var finalized = await db.DayMetrics.Select(x => x.Day).Distinct().ToArrayAsync(ct);
        var days = await db.PageViews.Where(x => x.Day < today && !finalized.Contains(x.Day)).Select(x => x.Day).Distinct().ToListAsync(ct);
        foreach (var day in days)
        {
            var raw = await db.PageViews.AsNoTracking().Where(x => x.Day == day).ToListAsync(ct);
            db.DayMetrics.Add(Summarize(day, raw, await db.AnalysisSessions.AsNoTracking().Where(x => x.Day == day).ToListAsync(ct)));
        }
        await db.SaveChangesAsync(ct);
        await db.AnalysisSessions.Where(x => x.CreatedAt < DateTime.UtcNow.AddDays(-settings.RawDays)).ExecuteDeleteAsync(ct);
        await db.DayMetrics.Where(x => x.Day < today.AddMonths(-settings.AggregateMonths)).ExecuteDeleteAsync(ct);
        await tx.CommitAsync(ct);
    }
}
