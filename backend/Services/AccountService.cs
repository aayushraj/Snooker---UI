using Microsoft.AspNetCore.Identity;
using SnookerClubApi.Auth;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services;

/// <summary>First-run setup, login and passwords.</summary>
public class AccountService(Db db, UserRepository users, RoleRepository roles, AuditRepository audit, TimeProvider time)
{
    private const int MaxFailures = 5;
    private static readonly TimeSpan LockTime = TimeSpan.FromMinutes(15);
    private static readonly PasswordHasher<string> Hasher = new();
    private static readonly string DummyHash = Hasher.HashPassword("", "no-such-user");

    public Task<bool> SetupNeeded() => db.InTransaction(async () => !await users.AnyoneCanLogIn());

    public Task CreateFirstSuperAdmin(string? username, string? fullName, string? password) => db.InTransaction(async () =>
    {
        if (await users.AnyoneCanLogIn()) throw AppException.Conflict("The system is already set up. Please log in.");
        var role = await roles.FindByName("SuperAdmin") ?? throw new InvalidOperationException("SuperAdmin role is missing.");
        var id = await users.Create(CleanUsername(username), HashPassword(password), Text.Required(fullName, "Full name", 100), null, role.RoleId, mustChange: false, by: null);
        await audit.Write("Users", id, AuditAction.Insert, new { username, role = role.RoleName }, id);
    });

    /// <returns>The token to put in the login cookie.</returns>
    public async Task<string> Login(string? username, string? password)
    {
        var user = await users.FindByUsername(username?.Trim() ?? "");
        // Always check a hash, so a wrong username takes as long as a wrong password.
        var check = Hasher.VerifyHashedPassword("", user?.PasswordHash ?? DummyHash, password ?? "");
        var wrong = AppException.Invalid("Wrong username or password.");
        if (user?.PasswordHash is null) throw wrong;

        var now = time.Now();
        if (user.LockedUntil > now) throw new AppException(429, "Too many wrong attempts. Try again in 15 minutes.");
        if (check == PasswordVerificationResult.Failed)
        {
            await users.RecordFailedLogin(user.UserId, MaxFailures, now + LockTime);
            throw wrong;
        }
        if (user.Status != 1) throw AppException.Forbidden("This account is not active. Ask your manager.");

        var token = Tokens.New();
        await users.RecordLogin(user.UserId, Tokens.Hash(token), now, now + StaffAuthentication.LoginLifetime);
        return token;
    }

    public Task Logout(string token) => users.RevokeToken(Tokens.Hash(token), time.Now());

    public Task ChangePassword(CurrentUser me, string? current, string? next) => db.InTransaction(async () =>
    {
        var user = await users.Find(me.UserId) ?? throw AppException.NotFound("User not found.");
        if (Hasher.VerifyHashedPassword("", user.PasswordHash!, current ?? "") == PasswordVerificationResult.Failed)
            throw AppException.Invalid("The current password is wrong.");
        if (current == next) throw AppException.Invalid("Choose a password different from the current one.");
        await users.SetPassword(me.UserId, HashPassword(next), mustChange: false, me.UserId);
        await users.RevokeAllTokens(me.UserId, time.Now());
        await audit.Write("Users", me.UserId, AuditAction.Update, new { password = "changed by user" }, me.UserId);
    });

    public static string HashPassword(string? password)
    {
        if (password is null || password.Length is < 8 or > 100) throw AppException.Invalid("The password must be 8 to 100 characters.");
        return Hasher.HashPassword("", password);
    }

    public static string CleanUsername(string? username)
    {
        var name = Text.Required(username, "Username", 50);
        if (!name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or '-'))
            throw AppException.Invalid("Use only letters, numbers, dots, dashes and underscores in the username.");
        return name;
    }
}

public static class Text
{
    public static string Required(string? value, string field, int max)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text)) throw AppException.Invalid($"{field} is required.");
        if (text.Length > max) throw AppException.Invalid($"{field} can have at most {max} characters.");
        return text;
    }

    public static string? Optional(string? value, string field, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : Required(value, field, max);
}
