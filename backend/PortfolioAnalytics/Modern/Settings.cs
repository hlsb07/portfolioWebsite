namespace PortfolioAnalytics.Modern;

public sealed class SiteSettings
{
    public string[] Origins { get; set; } = ["https://portfolio.jan-huelsbrink.de", "https://app.jan-huelsbrink.de"];
    public string[] KnownProxies { get; set; } = [];
    public string PublicPath { get; set; } = "/portfolio";
    public string KeysPath { get; set; } = "/var/lib/portfolio/keys";
    public int RawDays { get; set; } = 7;
    public int AggregateMonths { get; set; } = 12;
    public bool ReportsEnabled { get; set; }
    public string AdminPasswordHash { get; set; } = "";
    public string AdminAuthenticatorKey { get; set; } = "";
    public string SmtpHost { get; set; } = "smtp.gmail.com";
    public int SmtpPort { get; set; } = 587;
    public string SmtpUsername { get; set; } = "";
    public string SmtpPassword { get; set; } = "";
    public string MailRecipient { get; set; } = "";
    public bool MailEnabled { get; set; }
}

public static class Calendar
{
    public static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
    public static DateOnly Day(DateTime utc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, Berlin));
    public static DateTime DayEnd(DateTime utc) => TimeZoneInfo.ConvertTimeToUtc(Day(utc).AddDays(1).ToDateTime(TimeOnly.MinValue), Berlin);
    public static DateOnly WeekStart(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
}
