using SnookerClubApi.Auth;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services;

public record SaveUser(string? Username, string? FullName, string? Mobile, int RoleId, int Status, string? Password);

/// <summary>Users and roles. Everyone manages only ranks below their own.</summary>
public class UserService(Db db, UserRepository users, RoleRepository roles, AuditRepository audit, TimeProvider time)
{
    public async Task<object> List(CurrentUser me)
    {
        var all = await users.List();
        return all.Select(u => new
        {
            u.UserId, u.Username, u.FullName, u.Mobile, u.LastLoginDate, u.Status, u.RoleId, u.RoleName,
            CanManage = u.HierarchyLevel > me.Level,
        });
    }

    public Task<int> Create(SaveUser input, CurrentUser me) => db.InTransaction(async () =>
    {
        var role = await RoleBelow(input.RoleId, me);
        var username = AccountService.CleanUsername(input.Username);
        if (await users.FindByUsername(username) is not null) throw AppException.Conflict("That username is already taken.");
        var id = await users.Create(username, AccountService.HashPassword(input.Password),
            Text.Required(input.FullName, "Full name", 100), Text.Optional(input.Mobile, "Mobile", 20), role.RoleId, mustChange: true, me.UserId);
        await audit.Write("Users", id, AuditAction.Insert, new { username, role = role.RoleName }, me.UserId);
        return id;
    });

    public Task Update(int userId, SaveUser input, CurrentUser me) => db.InTransaction(async () =>
    {
        await UserBelow(userId, me);
        var role = await RoleBelow(input.RoleId, me);
        if (input.Status is < 1 or > 3) throw AppException.Invalid("Choose a valid status.");
        var fullName = Text.Required(input.FullName, "Full name", 100);
        await users.Update(userId, fullName, Text.Optional(input.Mobile, "Mobile", 20), role.RoleId, input.Status, me.UserId);
        if (input.Status != 1) await users.RevokeAllTokens(userId, time.Now());
        await audit.Write("Users", userId, AuditAction.Update, new { fullName, role = role.RoleName, input.Status }, me.UserId);
    });

    public Task ResetPassword(int userId, string? password, CurrentUser me) => db.InTransaction(async () =>
    {
        await UserBelow(userId, me);
        await users.SetPassword(userId, AccountService.HashPassword(password), mustChange: true, me.UserId);
        await users.RevokeAllTokens(userId, time.Now());
        await audit.Write("Users", userId, AuditAction.Update, new { password = "reset" }, me.UserId);
    });

    public async Task<object> Roles(CurrentUser me)
    {
        var result = new List<object>();
        foreach (var role in await roles.List())
        {
            var full = role.HierarchyLevel <= Permissions.FullAccessLevel;
            result.Add(new
            {
                role.RoleId, role.RoleName, FullAccess = full, CanManage = role.HierarchyLevel > me.Level,
                Permissions = full ? [] : await roles.PermissionsOf(role.RoleId),
            });
        }
        return new { roles = result, permissions = await roles.AllPermissions() };
    }

    public Task SetPermissions(int roleId, string[]? codes, CurrentUser me) => db.InTransaction(async () =>
    {
        var role = await RoleBelow(roleId, me);
        if (role.HierarchyLevel <= Permissions.FullAccessLevel) throw AppException.Invalid($"{role.RoleName} always has every permission.");
        codes ??= [];
        var before = await roles.PermissionsOf(roleId);
        if (codes.Except(before).Except(me.Permissions).Any()) throw AppException.Forbidden("You can only give permissions that you have yourself.");
        await roles.SetPermissions(roleId, codes, me.UserId);
        await audit.Write("RolePermissions", roleId, AuditAction.Update,
            new { role = role.RoleName, added = codes.Except(before), removed = before.Except(codes) }, me.UserId);
    });

    private async Task<Role> RoleBelow(int roleId, CurrentUser me)
    {
        var role = await roles.Find(roleId) ?? throw AppException.Invalid("Choose a role.");
        if (role.HierarchyLevel <= me.Level) throw AppException.Forbidden($"You cannot manage the {role.RoleName} role.");
        return role;
    }

    private async Task UserBelow(int userId, CurrentUser me)
    {
        var rows = (await users.List()).Where(u => u.UserId == userId).ToList();
        if (rows.Count == 0) throw AppException.NotFound("User not found.");
        if (rows.Any(u => u.HierarchyLevel <= me.Level)) throw AppException.Forbidden("You can only manage users ranked below you.");
    }
}
