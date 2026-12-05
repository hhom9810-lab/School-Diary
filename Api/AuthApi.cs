using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using SchoolDiary.Web.Data;
using SchoolDiary.Web.Services;

namespace SchoolDiary.Web.Api;

public record LoginRequest(string Login, string Password);
public record PasswordRequest(string OldPassword, string NewPassword);

public static class AuthApi
{
    // Защита от подбора пароля: 5 ошибок — пауза 5 минут
    private static readonly ConcurrentDictionary<string, (int Count, DateTime Until)> Failures = new();

    public static async Task ValidateSession(CookieValidatePrincipalContext context)
    {
        var db = context.HttpContext.RequestServices.GetRequiredService<DiaryDb>();
        int id = context.Principal!.UserId();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == id);
        if (user is null || !user.IsActive || user.Role != context.Principal!.Role() || context.Principal!.FindFirstValue("stamp") != Stamp(user))
            context.RejectPrincipal();
    }

    // После смены или сброса пароля старые сессии становятся недействительными
    private static string Stamp(User u) => u.PasswordHash[..12];

    private static Task SignIn(HttpContext http, User user)
    {
        var identity = new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim("stamp", Stamp(user)),
        }, CookieAuthenticationDefaults.AuthenticationScheme);
        return http.SignInAsync(new ClaimsPrincipal(identity));
    }

    public static void MapAuth(this IEndpointRouteBuilder app)
    {
        app.MapPost("/login", async (LoginRequest req, DiaryDb db, HttpContext http) =>
        {
            string login = (req.Login ?? "").Trim().ToLowerInvariant();
            if (Failures.TryGetValue(login, out var f) && f.Count >= 5 && f.Until > DateTime.UtcNow)
                return Helpers.Error("too_many_attempts", 429);
            var user = await db.Users.FirstOrDefaultAsync(u => u.Login == login);
            if (user is null || !user.IsActive || !Passwords.Verify(req.Password ?? "", user.PasswordHash))
            {
                Failures.AddOrUpdate(login, _ => (1, DateTime.UtcNow.AddMinutes(5)),
                    (_, old) => (old.Until < DateTime.UtcNow ? 1 : old.Count + 1, DateTime.UtcNow.AddMinutes(5)));
                return Helpers.Error("bad_login", 401);
            }
            Failures.TryRemove(login, out _);
            await SignIn(http, user);
            return Results.Ok(new { ok = true });
        });

        app.MapPost("/logout", async (HttpContext http) => { await http.SignOutAsync(); return Results.Ok(new { ok = true }); });

        app.MapGet("/demo", (IConfiguration cfg) => Results.Ok(new { show = cfg.GetValue<bool>("Demo:ShowAccounts") }));

        app.MapPost("/password", async (PasswordRequest req, DiaryDb db, HttpContext http) =>
        {
            int id = http.User.UserId();
            var user = await db.Users.FirstAsync(u => u.Id == id);
            if (!Passwords.Verify(req.OldPassword ?? "", user.PasswordHash)) return Helpers.Error("wrong_password");
            if ((req.NewPassword ?? "").Length < 6) return Helpers.Error("short_password");
            user.PasswordHash = Passwords.Hash(req.NewPassword!);
            db.Log(http.User, "password", user.Login);
            await db.SaveChangesAsync();
            await SignIn(http, user);
            return Results.Ok(new { ok = true });
        }).RequireAuthorization();
    }
}
