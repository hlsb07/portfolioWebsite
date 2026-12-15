using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
namespace PortfolioAnalytics.Modern;

public static class ContactEndpoints
{
    public record Contact(string Name, string Email, string Message, string? HoneyPot);
    public record Feedback(string? HoneyPot);
    public static void Map(WebApplication app)
    {
        app.MapPost("/api/contact/submit", async (Contact contact, MailService mail, PrivacyDbContext db, SiteSettings settings, CancellationToken ct) =>
        {
            if (!settings.MailEnabled) return Results.Json(new { success = false, message = "Kontaktformular derzeit nicht verfügbar. Bitte direkt per E-Mail kontaktieren." }, statusCode: 503);
            if (!string.IsNullOrEmpty(contact.HoneyPot)) return Accepted();
            if (string.IsNullOrWhiteSpace(contact.Name) || contact.Name.Length is < 2 or > 100 || contact.Name.Any(char.IsControl) || string.IsNullOrWhiteSpace(contact.Email) || contact.Email.Length > 254 || !new EmailAddressAttribute().IsValid(contact.Email) || contact.Email.Any(char.IsControl) || string.IsNullOrWhiteSpace(contact.Message) || contact.Message.Length is < 10 or > 5000 || contact.Message.Any(ch => char.IsControl(ch) && ch is not ('\n' or '\r' or '\t'))) return Results.BadRequest(new { success = false, message = "Bitte Name, E-Mail und Nachricht prüfen." });
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            if (!await WithinDailyLimit(db, ct)) return Results.StatusCode(429);
            mail.Queue(new("Neue Kontaktanfrage über das Portfolio", $"Name: {contact.Name}\n\n{contact.Message}", contact.Email));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Accepted();
        }).RequireRateLimiting("contact");
        app.MapPost("/api/feedback", async (Feedback feedback, MailService mail, PrivacyDbContext db, SiteSettings settings, CancellationToken ct) =>
        {
            if (!settings.MailEnabled) return Results.StatusCode(503);
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            if (!await WithinDailyLimit(db, ct)) return Results.StatusCode(429);
            if (string.IsNullOrEmpty(feedback.HoneyPot))
            {
                mail.Queue(new("Portfolio Feedback", "Ein Besucher hat bewusst auf Bewerbung angesehen geklickt. Es wurden keine Geräteinformationen erhoben.", null));
                await db.SaveChangesAsync(ct);
            }
            await tx.CommitAsync(ct);
            return Accepted();
        }).RequireRateLimiting("contact");
    }
    private static async Task<bool> WithinDailyLimit(PrivacyDbContext db, CancellationToken ct)
    {
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(728341904)", ct);
        return await db.MailQueue.CountAsync(x => x.CreatedAt >= DateTime.UtcNow.AddHours(-24) && !x.UniqueKey.StartsWith("weekly:"), ct) < 100;
    }
    private static IResult Accepted() => Results.Json(new { success = true, message = "Vielen Dank! Die Nachricht wurde zur Zustellung angenommen." }, statusCode: 202);
}
