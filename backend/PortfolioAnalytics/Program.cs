using System.Net;
using System.Security.Cryptography;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using PortfolioAnalytics.Modern;

if (args.Contains("--admin-setup"))
{
    Console.Write("Neues Adminpasswort (mindestens 16 Zeichen): ");
    var password = "";
    while (true) { var key = Console.ReadKey(true); if (key.Key == ConsoleKey.Enter) break;
        if (key.Key == ConsoleKey.Backspace) { if (password.Length > 0) password = password[..^1]; }
        else if (!char.IsControl(key.KeyChar)) password += key.KeyChar; }
    Console.WriteLine();
    if (password.Length < 16) throw new InvalidOperationException("Passwort zu kurz.");
    Console.WriteLine("Site__AdminPasswordHash=" + new PasswordHasher<IdentityUser>().HashPassword(new(), password));
    const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    var bytes = RandomNumberGenerator.GetBytes(20);
    var bits = string.Concat(bytes.Select(x => Convert.ToString(x, 2).PadLeft(8, '0')));
    var secret = string.Concat(Enumerable.Range(0, bits.Length / 5).Select(i => alphabet[Convert.ToInt32(bits.Substring(i * 5, 5), 2)]));
    Console.WriteLine("Site__AdminAuthenticatorKey=" + secret);
    Console.WriteLine("TOTP im Authenticator als Portfolio / admin eintragen. Diese Ausgabe wie ein Passwort schützen.");
    return;
}

var builder = WebApplication.CreateBuilder(args);
var site = builder.Configuration.GetSection("Site").Get<SiteSettings>() ?? new();
// Backward-compatible Google SMTP variable names; never print their values.
site.SmtpHost = Environment.GetEnvironmentVariable("SMTP_HOST") ?? site.SmtpHost;
if (int.TryParse(Environment.GetEnvironmentVariable("SMTP_PORT"), out var smtpPort)) site.SmtpPort = smtpPort;
site.SmtpUsername = Environment.GetEnvironmentVariable("SMTP_USERNAME") ?? site.SmtpUsername;
site.SmtpPassword = Environment.GetEnvironmentVariable("SMTP_PASSWORD") ?? site.SmtpPassword;
site.MailRecipient = Environment.GetEnvironmentVariable("SMTP_RECIPIENT_EMAIL") ?? site.MailRecipient;
if (site.RawDays is < 1 or > 7 || site.AggregateMonths is < 1 or > 12) throw new InvalidOperationException("Ungültige Datenschutzfristen.");
if (site.PublicPath != "" && (!site.PublicPath.StartsWith('/') || site.PublicPath.EndsWith('/'))) throw new InvalidOperationException("Ungültiger PublicPath.");
if (site.Origins.Length == 0 || site.Origins.Any(x => !Uri.TryCreate(x, UriKind.Absolute, out var u) || (u.Scheme != "https" && !builder.Environment.IsDevelopment()))) throw new InvalidOperationException("Site:Origins muss erlaubte HTTPS-Ursprünge enthalten.");
if (site.MailEnabled && (site.SmtpHost != "smtp.gmail.com" || site.SmtpPort is not (465 or 587) || !System.Net.Mail.MailAddress.TryCreate(site.SmtpUsername, out _) || !System.Net.Mail.MailAddress.TryCreate(site.MailRecipient, out _) || string.IsNullOrEmpty(site.SmtpPassword))) throw new InvalidOperationException("Google SMTP ist unvollständig konfiguriert.");
var connection = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Datenbankverbindung fehlt.");
if (!builder.Environment.IsDevelopment() && connection.Contains("your_secure_password_here")) throw new InvalidOperationException("Datenbankplatzhalter ersetzen.");
// Local dev stacks run over plain HTTP; production always requires Secure cookies.
var cookieSecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
builder.Services.AddSingleton(site);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddDbContext<PrivacyDbContext>(o => o.UseNpgsql(connection, pg => pg.MigrationsHistoryTable("__EFMigrationsHistory", "portfolio_v2")));
builder.Services.AddIdentityCore<IdentityUser>(o => { o.Lockout.MaxFailedAccessAttempts = 5; o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15); })
    .AddEntityFrameworkStores<PrivacyDbContext>().AddSignInManager().AddDefaultTokenProviders();
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddCookie(IdentityConstants.ApplicationScheme, o =>
{
    o.Cookie.Name = "portfolio_admin"; o.Cookie.HttpOnly = true; o.Cookie.SecurePolicy = cookieSecurePolicy;
    o.Cookie.SameSite = SameSiteMode.Strict; o.Cookie.Path = site.PublicPath + "/";
    o.ExpireTimeSpan = TimeSpan.FromMinutes(30); o.SlidingExpiration = false;
    o.Events.OnValidatePrincipal = async c =>
    {
        var signIn = c.HttpContext.RequestServices.GetRequiredService<SignInManager<IdentityUser>>();
        if (await signIn.ValidateSecurityStampAsync(c.Principal) == null)
        {
            c.RejectPrincipal();
            await c.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
        }
    };
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; };
});
builder.Services.AddAuthorization();
builder.Services.AddAntiforgery(o => { o.HeaderName = "X-CSRF-TOKEN"; o.Cookie.Name = "portfolio_csrf"; o.Cookie.SecurePolicy = cookieSecurePolicy; o.Cookie.SameSite = SameSiteMode.Strict; o.Cookie.Path = site.PublicPath + "/api"; });
Directory.CreateDirectory(site.KeysPath);
if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(site.KeysPath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
builder.Services.AddDataProtection().SetApplicationName("PortfolioV2").PersistKeysToFileSystem(new DirectoryInfo(site.KeysPath));
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear(); o.KnownProxies.Clear();
    foreach (var address in site.KnownProxies) o.KnownProxies.Add(IPAddress.Parse(address));
    o.ForwardLimit = 1;
});
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    foreach (var (name, limit, seconds) in new[] { ("public", 120, 60), ("contact", 3, 600), ("login", 5, 900) })
        o.AddPolicy(name, c => RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new() { PermitLimit = limit, Window = TimeSpan.FromSeconds(seconds), QueueLimit = 0, AutoReplenishment = true }));
});
builder.Services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(o => o.SerializerOptions.UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow);
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 16384);
builder.Services.AddScoped<MetricsService>();
builder.Services.AddScoped<MailService>();
builder.Services.AddScoped<IMessageDelivery, GoogleDelivery>();
builder.Services.AddHostedService<MaintenanceWorker>();
var app = builder.Build();

if (args.Contains("--migrate") || args.Contains("--initialize-admin"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<PrivacyDbContext>();
    if (args.Contains("--migrate")) await db.Database.MigrateAsync();
    if (args.Contains("--initialize-admin"))
    {
        if (site.AdminPasswordHash.Length < 40 || site.AdminAuthenticatorKey.Length < 16 || site.AdminAuthenticatorKey.Any(c => !"ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".Contains(c))) throw new InvalidOperationException("Adminhash und TOTP-Schlüssel fehlen.");
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = await users.FindByNameAsync("admin");
        if (user != null) throw new InvalidOperationException("Admin existiert bereits. Änderungen bewusst über geschützte Wartung ausführen.");
        user = new IdentityUser("admin") { PasswordHash = site.AdminPasswordHash, TwoFactorEnabled = true, LockoutEnabled = true };
        var created = await users.CreateAsync(user);
        if (!created.Succeeded) throw new InvalidOperationException("Admin konnte nicht angelegt werden.");
        if (!(await users.SetAuthenticationTokenAsync(user, "[AspNetUserStore]", "AuthenticatorKey", site.AdminAuthenticatorKey)).Succeeded) throw new InvalidOperationException("Authenticator konnte nicht eingerichtet werden.");
    }
    return;
}

if (site.KnownProxies.Length > 0) app.UseForwardedHeaders();
app.Use(async (c, next) =>
{
    try { await next(c); }
    catch (Microsoft.AspNetCore.Antiforgery.AntiforgeryValidationException) { c.Response.StatusCode = 400; }
});
app.UseExceptionHandler(a => a.Run(async c => { c.Response.StatusCode = c.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error is Microsoft.AspNetCore.Antiforgery.AntiforgeryValidationException ? 400 : 500; await c.Response.WriteAsJsonAsync(new { message = "Interner Fehler. Bitte später erneut versuchen." }); }));
app.Use(async (c, next) =>
{
    c.Response.Headers.CacheControl = "no-store";
    c.Response.Headers.XContentTypeOptions = "nosniff";
    // Same-origin credentials and a non-simple header are required for every mutation.
    if (HttpMethods.IsPost(c.Request.Method) || HttpMethods.IsDelete(c.Request.Method))
    {
        var origin = c.Request.Headers.Origin.ToString();
        if (!site.Origins.Contains(origin, StringComparer.OrdinalIgnoreCase) || c.Request.Headers["X-Portfolio-Request"] != "1") { c.Response.StatusCode = 403; return; }
    }
    await next(c);
});
app.UseRouting();
app.Use(async (c, next) =>
{
    var started = System.Diagnostics.Stopwatch.GetTimestamp();
    var requestId = Guid.NewGuid().ToString("N");
    c.Response.Headers["X-Request-ID"] = requestId;
    try { await next(c); }
    catch (Microsoft.AspNetCore.Antiforgery.AntiforgeryValidationException) { c.Response.StatusCode = 400; throw; }
    catch { c.Response.StatusCode = 500; throw; }
    finally
    {
        var route = (c.GetEndpoint() as Microsoft.AspNetCore.Routing.RouteEndpoint)?.RoutePattern.RawText ?? "unmatched";
        if (!route.StartsWith("/health")) app.Logger.LogInformation("HTTP {Method} {Route} {Status} {ElapsedMs}ms {RequestId}", c.Request.Method, route, c.Response.StatusCode, System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds, requestId);
    }
});
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/health/live", () => Results.Ok(new { status = "alive" }));
app.MapGet("/health/ready", async (PrivacyDbContext db, CancellationToken ct) => await db.Database.CanConnectAsync(ct) && !(await db.Database.GetPendingMigrationsAsync(ct)).Any() ? Results.Ok(new { status = "ready" }) : Results.StatusCode(503));
app.MapGet("/health", () => Results.Ok(new { status = "alive" }));
PrivacyEndpoints.Map(app);
AdminEndpoints.Map(app);
ContactEndpoints.Map(app);
app.Run();

public partial class Program { }
