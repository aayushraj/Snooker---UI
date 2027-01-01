using System.Net;

namespace SnookerClubApi.Tests;

public class AccessTests(Club club) : IClassFixture<Club>
{
    private Task<int> Role(string name) => club.Scalar<int>("SELECT RoleId FROM Roles WHERE RoleName = @name", new { name });

    [Fact]
    public async Task Setup_works_only_once() =>
        await Http.Refused(HttpStatusCode.Conflict, () => club.CreateClient().Post("/api/setup", new { username = "x", fullName = "X", password = Club.Password }));

    [Fact]
    public async Task Setup_is_refused_from_another_computer()
    {
        var outside = club.CreateClient();
        outside.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.9");
        await Http.Refused(HttpStatusCode.Forbidden, () => outside.Post("/api/setup", new { username = "x", fullName = "X", password = Club.Password }));
    }

    [Theory]
    [InlineData("/api/board")]
    [InlineData("/api/invoices")]
    [InlineData("/api/users")]
    [InlineData("/api/settings")]
    [InlineData("/api/me")]
    public async Task Strangers_see_nothing(string url) => await Http.Refused(HttpStatusCode.Unauthorized, () => club.CreateClient().Get(url));

    [Fact]
    public async Task Temporary_password_must_be_changed_first()
    {
        await club.Admin.Post("/api/users", new { username = "newbie", fullName = "New", roleId = await Role("Staff"), password = "temporary1", status = 1 });
        var client = club.CreateClient();
        await client.Post("/api/login", new { username = "newbie", password = "temporary1" });
        Assert.True((await client.Get("/api/me")).GetProperty("mustChangePassword").GetBoolean());
        await Http.Refused(HttpStatusCode.Forbidden, () => client.Get("/api/board"));
        await client.Post("/api/me/password", new { currentPassword = "temporary1", newPassword = Club.Password });
        await client.Get("/api/board");
    }

    [Fact]
    public async Task Staff_work_the_counter_but_change_no_setup()
    {
        var staff = await club.LogInAs("Staff", "staff1");
        await staff.Get("/api/board");
        await staff.Get("/api/invoices");
        foreach (var url in new[] { "/api/users", "/api/settings", "/api/config/tables", "/api/today" })
            await Http.Refused(HttpStatusCode.Forbidden, () => staff.Get(url));
    }

    [Fact]
    public async Task Owner_creates_staff_but_never_admins_or_owners()
    {
        var owner = await club.LogInAs("Owner", "owner1");
        await owner.Post("/api/users", new { username = "byowner", fullName = "S", roleId = await Role("Staff"), password = "temporary1", status = 1 });
        foreach (var role in new[] { "Owner", "Admin", "SuperAdmin" })
            await Http.Refused(HttpStatusCode.Forbidden, async () =>
                await owner.Post("/api/users", new { username = "bad" + role, fullName = "S", roleId = await Role(role), password = "temporary1", status = 1 }));

        // nor promote staff, nor touch someone above
        var staffId = await club.Scalar<int>("SELECT UserId FROM Users WHERE Username = 'byowner'");
        await Http.Refused(HttpStatusCode.Forbidden, async () => await owner.Put($"/api/users/{staffId}", new { fullName = "S", roleId = await Role("Admin"), status = 1 }));
        var bossId = await club.Scalar<int>("SELECT UserId FROM Users WHERE Username = 'boss'");
        await Http.Refused(HttpStatusCode.Forbidden, () => owner.Post($"/api/users/{bossId}/password", new { password = "hijacked1" }));
    }

    [Fact]
    public async Task Suspending_a_user_signs_them_out_at_once()
    {
        var staff = await club.LogInAs("Staff", "leaver");
        var id = await club.Scalar<int>("SELECT UserId FROM Users WHERE Username = 'leaver'");
        await club.Admin.Put($"/api/users/{id}", new { fullName = "Leaver", roleId = await Role("Staff"), status = 3 });
        await Http.Refused(HttpStatusCode.Unauthorized, () => staff.Get("/api/board"));
        await Http.Refused(HttpStatusCode.Forbidden, () => club.CreateClient().Post("/api/login", new { username = "leaver", password = Club.Password }));
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account()
    {
        await club.LogInAs("Staff", "locked");
        var client = club.CreateClient();
        for (var i = 0; i < 5; i++)
            await Http.Refused(HttpStatusCode.BadRequest, () => client.Post("/api/login", new { username = "locked", password = "wrong" }));
        await Http.Refused(HttpStatusCode.TooManyRequests, () => client.Post("/api/login", new { username = "locked", password = Club.Password }));
    }

    [Fact]
    public async Task Role_permissions_can_be_changed_and_apply_at_once()
    {
        var admin = await club.LogInAs("Admin", "admin1");
        var owner = await club.LogInAs("Owner", "owner2");
        await owner.Get("/api/today");
        var ownerRole = (await admin.Get("/api/roles")).GetProperty("roles").EnumerateArray().Single(r => r.GetProperty("roleName").GetString() == "Owner");
        var before = ownerRole.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()!).ToArray();

        await admin.Put($"/api/roles/{await Role("Owner")}/permissions", new { permissions = before.Except(["REPORT.VIEW"]) });
        await Http.Refused(HttpStatusCode.Forbidden, () => owner.Get("/api/today"));
        await admin.Put($"/api/roles/{await Role("Owner")}/permissions", new { permissions = before });
        await owner.Get("/api/today");

        await Http.Refused(HttpStatusCode.Forbidden, async () => await admin.Put($"/api/roles/{await Role("Admin")}/permissions", new { permissions = before }));
        await Http.Refused(HttpStatusCode.Forbidden, async () => await owner.Put($"/api/roles/{await Role("Staff")}/permissions", new { permissions = before }));
    }

    [Fact]
    public async Task Logging_out_ends_the_login()
    {
        var staff = await club.LogInAs("Staff", "goodbye");
        var tokens = await club.Scalar<int>("SELECT COUNT(*) FROM RefreshTokens t JOIN Users u ON u.UserId = t.UserId WHERE u.Username = 'goodbye' AND RevokedAt IS NULL");
        Assert.Equal(1, tokens);
        await staff.Post("/api/logout");
        await Http.Refused(HttpStatusCode.Unauthorized, () => staff.Get("/api/me"));
        Assert.Equal(0, await club.Scalar<int>("SELECT COUNT(*) FROM RefreshTokens t JOIN Users u ON u.UserId = t.UserId WHERE u.Username = 'goodbye' AND RevokedAt IS NULL"));
    }
}
