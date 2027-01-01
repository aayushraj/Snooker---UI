using SnookerClubApi.Auth;
using SnookerClubApi.Repositories;
using SnookerClubApi.Services;

namespace SnookerClubApi.Endpoints;

/// <summary>Set-up by owners and administrators: tables, rates, settings, users and roles.</summary>
public static class ConfigEndpoints
{
    public record PasswordInput(string? Password);
    public record PermissionsInput(string[]? Permissions);

    public static void MapConfig(this IEndpointRouteBuilder api)
    {
        var tables = api.MapGroup("/config").RequirePermission(Permissions.TableManage);
        tables.MapGet("/tables", async (TableRepository t) => (await t.List()).Select(x => new
            { x.TableId, x.TableNumber, x.TableName, x.Label, x.TableRateId, x.RateName, x.Status, x.QrCode }));
        tables.MapPost("/tables", (SaveTable input, HttpContext http, ConfigService c) => c.SaveTable(null, input, http.StaffUser()));
        tables.MapPut("/tables/{id:int}", (int id, SaveTable input, HttpContext http, ConfigService c) => c.SaveTable(id, input, http.StaffUser()));
        tables.MapDelete("/tables/{id:int}", (int id, HttpContext http, ConfigService c) => c.DeleteTable(id, http.StaffUser()));
        tables.MapPost("/tables/{id:int}/new-qr", (int id, HttpContext http, ConfigService c) => c.ReplaceQr(id, http.StaffUser()));
        tables.MapGet("/rates", (TableRepository t) => t.Rates());
        tables.MapPost("/rates", (SaveRate input, HttpContext http, ConfigService c) => c.SaveRate(null, input, http.StaffUser()));
        tables.MapPut("/rates/{id:int}", (int id, SaveRate input, HttpContext http, ConfigService c) => c.SaveRate(id, input, http.StaffUser()));
        tables.MapDelete("/rates/{id:int}", (int id, HttpContext http, ConfigService c) => c.DeleteRate(id, http.StaffUser()));

        // Every signed-in user needs these to draw the screens.
        api.MapGet("/club", async (SettingRepository s) => new
        {
            Name = await s.Get(SettingRepository.ClubName), Currency = await s.Get(SettingRepository.Currency),
            TimeZone = await s.Get(SettingRepository.TimeZone), PublicUrl = await s.Get(SettingRepository.PublicUrl),
        }).RequireAuthorization();
        api.MapGet("/settings", (SettingRepository s) => s.List()).RequirePermission(Permissions.SettingsManage);
        api.MapPut("/settings", (Dictionary<string, string?> input, HttpContext http, ConfigService c) =>
            c.SaveSettings(input, http.StaffUser())).RequirePermission(Permissions.SettingsManage);

        var users = api.MapGroup("/users").RequirePermission(Permissions.UserManage);
        users.MapGet("/", (HttpContext http, UserService u) => u.List(http.StaffUser()));
        users.MapPost("/", async (SaveUser input, HttpContext http, UserService u) => new { userId = await u.Create(input, http.StaffUser()) });
        users.MapPut("/{id:int}", (int id, SaveUser input, HttpContext http, UserService u) => u.Update(id, input, http.StaffUser()));
        users.MapPost("/{id:int}/password", (int id, PasswordInput input, HttpContext http, UserService u) => u.ResetPassword(id, input.Password, http.StaffUser()));

        api.MapGet("/roles", (HttpContext http, UserService u) => u.Roles(http.StaffUser())).RequirePermission(Permissions.UserManage);
        api.MapPut("/roles/{id:int}/permissions", (int id, PermissionsInput input, HttpContext http, UserService u) =>
            u.SetPermissions(id, input.Permissions, http.StaffUser())).RequirePermission(Permissions.RoleManage);
    }
}
