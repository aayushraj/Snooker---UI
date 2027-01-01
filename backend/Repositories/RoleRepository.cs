using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;

namespace SnookerClubApi.Repositories;

public record PermissionRow(int PermissionId, string PermissionCode, string Module, string? Description);

public class RoleRepository(Db db)
{
    public Task<List<Role>> List() => db.Query<Role>("SELECT * FROM Roles WHERE Status <> 0 ORDER BY HierarchyLevel, RoleName");

    public Task<Role?> Find(int roleId) => db.First<Role>("SELECT * FROM Roles WHERE RoleId = @roleId AND Status <> 0", new { roleId });

    public Task<Role?> FindByName(string name) => db.First<Role>("SELECT * FROM Roles WHERE RoleName = @name AND Status <> 0", new { name });

    public Task<List<PermissionRow>> AllPermissions() => db.Query<PermissionRow>(
        "SELECT PermissionId, PermissionCode, Module, Description FROM Permissions WHERE Status <> 0 ORDER BY PermissionId");

    public Task<List<string>> PermissionsOf(int roleId) => db.Query<string>("""
        SELECT p.PermissionCode FROM RolePermissions rp JOIN Permissions p ON p.PermissionId = rp.PermissionId
        WHERE rp.RoleId = @roleId AND rp.Status <> 0 AND p.Status <> 0
        """, new { roleId });

    public async Task SetPermissions(int roleId, string[] codes, int by)
    {
        // '' keeps the IN list valid when every permission is removed
        var wanted = codes.Append("").ToArray();
        await db.Execute("""
            UPDATE rp SET Status = 0, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME()
            FROM RolePermissions rp JOIN Permissions p ON p.PermissionId = rp.PermissionId
            WHERE rp.RoleId = @roleId AND rp.Status <> 0 AND p.PermissionCode NOT IN @wanted
            """, new { roleId, wanted, by });
        await db.Execute("""
            INSERT INTO RolePermissions (RoleId, PermissionId, CreatedBy, ModifiedBy)
            SELECT @roleId, p.PermissionId, @by, @by FROM Permissions p
            WHERE p.Status <> 0 AND p.PermissionCode IN @wanted
              AND NOT EXISTS (SELECT 1 FROM RolePermissions x WHERE x.RoleId = @roleId AND x.PermissionId = p.PermissionId AND x.Status <> 0)
            """, new { roleId, wanted, by });
    }
}
