using System.Text.Json;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using MimeKit;

namespace PortfolioAnalytics.Modern;

public sealed class MailService(PrivacyDbContext db, SiteSettings settings, IDataProtectionProvider protection, IMessageDelivery delivery, TimeProvider clock, ILogger<MailService>? logger = null)
{
    private IDataProtector Protector => protection.CreateProtector("mail-outbox-v2");
    public record Content(string Subject, string Body, string? ReplyTo);
    public void Queue(Content content, string? uniqueKey = null)
    {
        db.MailQueue.Add(new() { UniqueKey = uniqueKey ?? Guid.NewGuid().ToString(), CreatedAt = clock.GetUtcNow().UtcDateTime, NextAttempt = clock.GetUtcNow().UtcDateTime, ProtectedContent = Protector.Protect(JsonSerializer.Serialize(content)) });
    }
    public async Task Flush(CancellationToken ct)
    {
        // A crash during SMTP leaves an uncertain delivery, never an automatic duplicate.
        await db.MailQueue.Where(x => x.State == "sending" && x.NextAttempt < clock.GetUtcNow().UtcDateTime.AddMinutes(-10))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.State, "uncertain").SetProperty(x => x.ProtectedContent, ""), ct);
        await db.MailQueue.Where(x => x.CreatedAt < clock.GetUtcNow().UtcDateTime.AddHours(-24) && !x.UniqueKey.StartsWith("weekly:")).ExecuteDeleteAsync(ct);
        await db.MailQueue.Where(x => x.CreatedAt < clock.GetUtcNow().UtcDateTime.AddDays(-30)).ExecuteDeleteAsync(ct);
        if (!settings.MailEnabled) return;
        MailItem? item;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            item = (await db.MailQueue.FromSqlInterpolated($"SELECT * FROM portfolio_v2.\"MailQueue\" WHERE \"State\" = 'pending' AND \"NextAttempt\" <= {clock.GetUtcNow().UtcDateTime} ORDER BY \"CreatedAt\" LIMIT 1 FOR UPDATE SKIP LOCKED").ToListAsync(ct)).SingleOrDefault();
            if (item == null) return;
            item.State = "sending"; item.Attempts++; item.NextAttempt = clock.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        try
        {
            var content = JsonSerializer.Deserialize<Content>(Protector.Unprotect(item.ProtectedContent))!;
            await delivery.Send(content, ct);
            item.State = "sent"; item.ProtectedContent = "";
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            item.State = ex is UncertainDeliveryException ? "uncertain" : item.Attempts >= 3 ? "failed" : "pending";
            item.NextAttempt = clock.GetUtcNow().UtcDateTime.AddMinutes(5 * item.Attempts);
            if (item.State != "pending") item.ProtectedContent = "";
            logger?.LogWarning("Mail delivery state {State}, attempt {Attempt}; no automatic retry after uncertain delivery", item.State, item.Attempts);
        }
        await db.SaveChangesAsync(ct);
    }
    public async Task QueueReport(MetricsService metrics, CancellationToken ct)
    {
        if (!settings.ReportsEnabled || !settings.MailEnabled) return;
        var now = TimeZoneInfo.ConvertTimeFromUtc(clock.GetUtcNow().UtcDateTime, Calendar.Berlin);
        var day = DateOnly.FromDateTime(now);
        var week = Calendar.WeekStart(day);
        if (day == week && now.Hour < 8) return;
        var previousWeek = week.AddDays(-7);
        var key = "weekly:" + previousWeek.ToString("yyyy-MM-dd");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(728341903)", ct);
        if (await db.MailQueue.AnyAsync(x => x.UniqueKey == key, ct)) return;
        var current = await metrics.Days(previousWeek, week.AddDays(-1), ct);
        var previous = await metrics.Days(previousWeek.AddDays(-7), previousWeek.AddDays(-1), ct);
        var views = current.Sum(x => x.Views);
        var body = $"Portfolio Wochenbericht {previousWeek:dd.MM.yyyy} bis {week.AddDays(-1):dd.MM.yyyy}\n\n" +
            $"Seitenansichten mit Zustimmung: {views}\nVorwoche: {previous.Sum(x => x.Views)}\n" +
            $"Sitzungen mit Zustimmung: {current.Sum(x => x.Sessions)}\n" +
            $"Durchschnittliche aktive Sekunden: {(views == 0 ? 0 : current.Sum(x => x.ActiveMs) / 1000d / views):F1}\n" +
            $"Durchschnittliche maximale Scrolltiefe: {(views == 0 ? 0 : current.Sum(x => x.ScrollSum) / (double)views):F1}%\n\n" +
            "Die Werte beschreiben ausschließlich zustimmende Besuche, keine eindeutigen Personen und keine Gesamtaufrufe ohne Zustimmung.";
        var details = JsonSerializer.SerializeToElement(await metrics.Range(previousWeek, week.AddDays(-1), ct));
        foreach (var device in details.GetProperty("devices").EnumerateArray()) body += $"\nGerät {device.GetProperty("device").GetString()}: {device.GetProperty("sessions").GetInt64()} Sitzungen";
        foreach (var section in details.GetProperty("sections").EnumerateArray()) body += $"\nAbschnitt {section.GetProperty("section").GetString()}: {section.GetProperty("activeSeconds").GetDouble():F0} aktive Sekunden";
        Queue(new("Portfolio Wochenbericht", body, null), key);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
}

public sealed class MaintenanceWorker(IServiceScopeFactory scopes, ILogger<MaintenanceWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var metrics = scope.ServiceProvider.GetRequiredService<MetricsService>();
                try { await metrics.Maintain(stoppingToken); }
                finally
                {
                    // Bound raw retention even when aggregation is repeatedly unavailable.
                    var db = scope.ServiceProvider.GetRequiredService<PrivacyDbContext>();
                    var settings = scope.ServiceProvider.GetRequiredService<SiteSettings>();
                    await db.AnalysisSessions.Where(x => x.CreatedAt < DateTime.UtcNow.AddDays(-settings.RawDays)).ExecuteDeleteAsync(stoppingToken);
                }
                var mail = scope.ServiceProvider.GetRequiredService<MailService>();
                await mail.QueueReport(metrics, stoppingToken);
                await mail.Flush(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogWarning("Maintenance failed ({ErrorType}); retry in one minute", ex.GetType().Name); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}

public interface IMessageDelivery
{
    Task Send(MailService.Content content, CancellationToken ct);
}
public sealed class UncertainDeliveryException : Exception { }
public sealed class GoogleDelivery(SiteSettings settings) : IMessageDelivery
{
    public async Task Send(MailService.Content content, CancellationToken ct)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress("Jan Hülsbrink Portfolio", settings.SmtpUsername));
        message.To.Add(MailboxAddress.Parse(settings.MailRecipient));
        if (content.ReplyTo != null) message.ReplyTo.Add(MailboxAddress.Parse(content.ReplyTo));
        message.Subject = content.Subject;
        message.Body = new TextPart("plain") { Text = content.Body };
        using var smtp = new SmtpClient { Timeout = 15000 };
        await smtp.ConnectAsync(settings.SmtpHost, settings.SmtpPort, settings.SmtpPort == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, ct);
        await smtp.AuthenticateAsync(settings.SmtpUsername, settings.SmtpPassword, ct);
        try { var result = await smtp.SendAsync(message, ct); if (!result.AcceptedRecipients.Any()) throw new UncertainDeliveryException(); }
        catch { throw new UncertainDeliveryException(); }
    }
}
