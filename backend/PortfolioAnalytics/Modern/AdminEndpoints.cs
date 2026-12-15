using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace PortfolioAnalytics.Modern;

public static class AdminEndpoints
{
    public record Login(string Password, string Code);
    public static void Map(WebApplication app)
    {
        var admin = app.MapGroup("/api/admin");
        admin.MapGet("/check", () => Results.NoContent()).RequireAuthorization();
        admin.MapGet("/csrf", (HttpContext c, IAntiforgery csrf) => Results.Ok(new { token = csrf.GetAndStoreTokens(c).RequestToken })).RequireRateLimiting("public");
        admin.MapPost("/login", async (Login login, HttpContext c, IAntiforgery csrf, UserManager<IdentityUser> users, SignInManager<IdentityUser> signIn, PrivacyDbContext db) =>
        {
            await csrf.ValidateRequestAsync(c);
            if (login.Password is null || login.Password.Length > 256 || login.Code is null || login.Code.Length != 6) return Results.BadRequest();
            // Serialize account lockout and TOTP replay checks across application instances.
            await using var tx = await db.Database.BeginTransactionAsync();
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(728341901)");
            var user = await users.FindByNameAsync("admin");
            if (user is null) return Results.Unauthorized();
            if (await users.IsLockedOutAsync(user)) return Results.Unauthorized();
            var valid = await users.CheckPasswordAsync(user, login.Password) && await users.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultAuthenticatorProvider, login.Code);
            var previous = await users.GetAuthenticationTokenAsync(user, "Portfolio", "LastOtp");
            if (previous != null && previous.StartsWith(login.Code + ":") && long.TryParse(previous.Split(':')[1], out var last) && DateTimeOffset.UtcNow.ToUnixTimeSeconds() - last < 180) valid = false;
            if (!valid)
            {
                await users.AccessFailedAsync(user);
                await tx.CommitAsync();
                return Results.Unauthorized();
            }
            if (!(await users.ResetAccessFailedCountAsync(user)).Succeeded) return Results.StatusCode(409);
            if (!(await users.SetAuthenticationTokenAsync(user, "Portfolio", "LastOtp", login.Code + ":" + DateTimeOffset.UtcNow.ToUnixTimeSeconds())).Succeeded) return Results.StatusCode(409);
            await tx.CommitAsync();
            await signIn.SignInAsync(user, isPersistent: false, authenticationMethod: "totp");
            return Results.NoContent();
        }).RequireRateLimiting("login");
        admin.MapPost("/logout", async (HttpContext c, IAntiforgery csrf, UserManager<IdentityUser> users) => {
            await csrf.ValidateRequestAsync(c);
            var user = await users.GetUserAsync(c.User);
            if (user != null && !(await users.UpdateSecurityStampAsync(user)).Succeeded) return Results.StatusCode(409);
            await c.SignOutAsync(IdentityConstants.ApplicationScheme);
            return Results.NoContent();
        }).RequireAuthorization();
        admin.MapGet("/stats", async (string? period, MetricsService metrics, CancellationToken ct) =>
        {
            var days = period switch { "today" => 1, "week" or null => 7, "month" => 30, _ => 0 };
            if (days == 0) return Results.BadRequest();
            var today = Calendar.Day(DateTime.UtcNow);
            return Results.Ok(await metrics.Range(today.AddDays(1 - days), today, ct));
        }).RequireAuthorization().RequireRateLimiting("public");
    }
}
