using SnookerClubApi.Auth;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Services;

namespace SnookerClubApi.Endpoints;

public static class AccountEndpoints
{
    public record SetupInput(string? Username, string? FullName, string? Password);
    public record LoginInput(string? Username, string? Password);
    public record PasswordInput(string? CurrentPassword, string? NewPassword);

    public static void MapAccount(this IEndpointRouteBuilder api)
    {
        // First run: only from the club PC itself, so nobody on the internet can claim the system.
        api.MapGet("/setup", async (HttpContext http, AccountService accounts) =>
            new { needed = await accounts.SetupNeeded(), allowedHere = IsThisPc(http) });
        api.MapPost("/setup", async (SetupInput input, HttpContext http, AccountService accounts) =>
        {
            if (!IsThisPc(http)) throw AppException.Forbidden("Open http://localhost:5000 on the club PC to set up the system.");
            await accounts.CreateFirstSuperAdmin(input.Username, input.FullName, input.Password);
            SetCookie(http, await accounts.Login(input.Username, input.Password));
        }).RequireRateLimiting("login");

        api.MapPost("/login", async (LoginInput input, HttpContext http, AccountService accounts) =>
            SetCookie(http, await accounts.Login(input.Username, input.Password))).RequireRateLimiting("login");

        api.MapPost("/logout", async (HttpContext http, AccountService accounts) =>
        {
            if (http.Request.Cookies[StaffAuthentication.Cookie] is { } token) await accounts.Logout(token);
            http.Response.Cookies.Delete(StaffAuthentication.Cookie);
        });

        api.MapGet("/me", (HttpContext http) =>
        {
            var me = http.StaffUser();
            return new { me.Username, me.FullName, me.Roles, me.MustChangePassword, me.Permissions };
        }).RequireAuthorization();

        api.MapPost("/me/password", async (PasswordInput input, HttpContext http, AccountService accounts) =>
        {
            var me = http.StaffUser();
            await accounts.ChangePassword(me, input.CurrentPassword, input.NewPassword);
            SetCookie(http, await accounts.Login(me.Username, input.NewPassword)); // other devices are signed out
        }).RequireAuthorization().RequireRateLimiting("login");
    }

    private static bool IsThisPc(HttpContext http) =>
        http.Connection.RemoteIpAddress is { } ip && System.Net.IPAddress.IsLoopback(ip)
        && http.Request.Host.Host is "localhost" or "127.0.0.1" or "[::1]";

    private static void SetCookie(HttpContext http, string token) =>
        http.Response.Cookies.Append(StaffAuthentication.Cookie, token, new CookieOptions
        {
            HttpOnly = true, SameSite = SameSiteMode.Strict, Secure = http.Request.IsHttps, MaxAge = StaffAuthentication.LoginLifetime,
        });
}
