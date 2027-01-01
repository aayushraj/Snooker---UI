using SnookerClubApi.Auth;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;

namespace SnookerClubApi.Repositories;

public class UserRow
{
    public int UserId { get; set; }
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Mobile { get; set; }
    public DateTime? LastLoginDate { get; set; }
    public int Status { get; set; }
    public int RoleId { get; set; }
    public string RoleName { get; set; } = "";
    public int HierarchyLevel { get; set; }
}

public class UserRepository(Db db)
{
    private const int SystemUserId = 1;

    public async Task<bool> AnyoneCanLogIn() =>
        await db.First<int>("SELECT COUNT(*) FROM Users WITH (UPDLOCK, HOLDLOCK) WHERE PasswordHash IS NOT NULL AND Status <> 0") > 0;

    public Task<User?> FindByUsername(string username) =>
        db.First<User>("SELECT * FROM Users WHERE Username = @username AND Status <> 0", new { username });

    public Task<User?> Find(int userId) =>
        db.First<User>("SELECT * FROM Users WHERE UserId = @userId AND Status <> 0", new { userId });

    public async Task<CurrentUser?> FindByToken(string tokenHash, DateTime now)
    {
        var user = await db.First<User>("""
            SELECT u.* FROM RefreshTokens t JOIN Users u ON u.UserId = t.UserId
            WHERE t.TokenHash = @tokenHash AND t.RevokedAt IS NULL AND t.ExpiresAt > @now AND u.Status = 1
            """, new { tokenHash, now });
        if (user is null) return null;

        var roles = await db.Query<Role>("""
            SELECT r.* FROM UserRoles ur JOIN Roles r ON r.RoleId = ur.RoleId
            WHERE ur.UserId = @UserId AND ur.Status <> 0 AND r.Status <> 0
            """, new { user.UserId });
        var level = roles.Count == 0 ? int.MaxValue : roles.Min(r => r.HierarchyLevel);
        var permissions = level <= Permissions.FullAccessLevel
            ? await db.Query<string>("SELECT PermissionCode FROM Permissions WHERE Status <> 0")
            : await db.Query<string>("""
                SELECT DISTINCT p.PermissionCode FROM UserRoles ur
                JOIN Roles r ON r.RoleId = ur.RoleId AND r.Status <> 0
                JOIN RolePermissions rp ON rp.RoleId = ur.RoleId AND rp.Status <> 0
                JOIN Permissions p ON p.PermissionId = rp.PermissionId AND p.Status <> 0
                WHERE ur.UserId = @UserId AND ur.Status <> 0
                """, new { user.UserId });
        return new CurrentUser(user.UserId, user.Username, user.FullName, level, user.MustChangePassword,
            roles.Select(r => r.RoleName).ToArray(), permissions.ToArray());
    }

    public Task<List<UserRow>> List() => db.Query<UserRow>("""
        SELECT u.UserId, u.Username, u.FullName, u.Mobile, u.LastLoginDate, u.Status, r.RoleId, r.RoleName, r.HierarchyLevel
        FROM Users u
        JOIN UserRoles ur ON ur.UserId = u.UserId AND ur.Status <> 0
        JOIN Roles r ON r.RoleId = ur.RoleId
        WHERE u.Status <> 0 ORDER BY r.HierarchyLevel, u.FullName
        """);

    public async Task<int> Create(string username, string passwordHash, string fullName, string? mobile, int roleId, bool mustChange, int? by)
    {
        var createdBy = by ?? SystemUserId;
        var id = await db.Insert("""
            INSERT INTO Users (Username, PasswordHash, FullName, Mobile, MustChangePassword, CreatedBy, ModifiedBy)
            VALUES (@username, @passwordHash, @fullName, @mobile, @mustChange, @createdBy, @createdBy)
            """, new { username, passwordHash, fullName, mobile, mustChange, createdBy });
        await AddRole(id, roleId, createdBy);
        return id;
    }

    private Task AddRole(int userId, int roleId, int by) => db.Execute(
        "INSERT INTO UserRoles (UserId, RoleId, CreatedBy, ModifiedBy) VALUES (@userId, @roleId, @by, @by)", new { userId, roleId, by });

    public async Task Update(int userId, string fullName, string? mobile, int roleId, int status, int by)
    {
        await db.Execute("""
            UPDATE Users SET FullName = @fullName, Mobile = @mobile, Status = @status, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME()
            WHERE UserId = @userId
            """, new { userId, fullName, mobile, status, by });
        var removed = await db.Execute("""
            UPDATE UserRoles SET Status = 0, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME()
            WHERE UserId = @userId AND RoleId <> @roleId AND Status <> 0
            """, new { userId, roleId, by });
        if (removed > 0) await AddRole(userId, roleId, by);
    }

    public Task SetPassword(int userId, string passwordHash, bool mustChange, int by) => db.Execute("""
        UPDATE Users SET PasswordHash = @passwordHash, MustChangePassword = @mustChange, FailedLoginCount = 0, LockedUntil = NULL,
            ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE UserId = @userId
        """, new { userId, passwordHash, mustChange, by });

    public Task RecordFailedLogin(int userId, int maxFailures, DateTime lockUntil) => db.Execute("""
        UPDATE Users SET
            LockedUntil = CASE WHEN FailedLoginCount + 1 >= @maxFailures THEN @lockUntil ELSE LockedUntil END,
            FailedLoginCount = CASE WHEN FailedLoginCount + 1 >= @maxFailures THEN 0 ELSE FailedLoginCount + 1 END
        WHERE UserId = @userId
        """, new { userId, maxFailures, lockUntil });

    public async Task RecordLogin(int userId, string tokenHash, DateTime now, DateTime expiresAt)
    {
        await db.Execute("UPDATE Users SET FailedLoginCount = 0, LockedUntil = NULL, LastLoginDate = @now WHERE UserId = @userId", new { userId, now });
        await db.Execute("INSERT INTO RefreshTokens (UserId, TokenHash, ExpiresAt) VALUES (@userId, @tokenHash, @expiresAt)", new { userId, tokenHash, expiresAt });
    }

    public Task RevokeToken(string tokenHash, DateTime now) =>
        db.Execute("UPDATE RefreshTokens SET RevokedAt = @now WHERE TokenHash = @tokenHash AND RevokedAt IS NULL", new { tokenHash, now });

    public Task RevokeAllTokens(int userId, DateTime now) =>
        db.Execute("UPDATE RefreshTokens SET RevokedAt = @now WHERE UserId = @userId AND RevokedAt IS NULL", new { userId, now });
}
