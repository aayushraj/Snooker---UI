using Microsoft.AspNetCore.Hosting;
using SnookerClubApi.Infrastructure;

namespace SnookerClubApi.Tests;

public class BackupTests(Club club) : IClassFixture<Club>
{
    [Fact]
    public void Old_backups_are_thinned_out()
    {
        string[] names =
        [
            "SnookerClub-20270110-090000.bak", "SnookerClub-20270110-130000.bak", // today
            "SnookerClub-20270109-090000.bak", "SnookerClub-20270109-130000.bak", // yesterday
            "SnookerClub-20270108-130000.bak", "SnookerClub-20270108-090000.bak",
            "SnookerClub-20261201-130000.bak", // too old
            "SnookerClub-my own copy.bak", "before-restore-20200101-000000.bak",
        ];
        Assert.Equal(["SnookerClub-20261201-130000.bak", "SnookerClub-20270108-090000.bak"],
            Backups.NoLongerNeeded(names, new DateOnly(2027, 1, 10)).Order());
    }

    [Fact]
    public async Task Without_a_folder_nothing_is_reported() =>
        Assert.NotEqual(System.Text.Json.JsonValueKind.Object, (await club.Admin.Get("/api/backup")).ValueKind);

    [Fact]
    public async Task A_failed_backup_is_reported()
    {
        // No SQL Server can write to a folder that does not exist.
        await using var app = club.WithWebHostBuilder(b => b.UseSetting("Backup:Folder", "/no/such/folder"));
        var client = app.CreateClient();
        await client.Post("/api/login", new { username = "boss", password = Club.Password });
        for (var i = 0; i < 50; i++)
        {
            var status = await client.Get("/api/backup");
            if (!status.IsNull("problem")) return;
            await Task.Delay(100);
        }
        Assert.Fail("The failure was not reported.");
    }
}
