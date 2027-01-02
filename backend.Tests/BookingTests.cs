using System.Net;
using System.Text.Json;

namespace SnookerClubApi.Tests;

/// <summary>Each test gets a club of its own, because there is one waiting list for everybody.</summary>
public class BookingTests : IAsyncLifetime
{
    private readonly Club club = new();
    public Task InitializeAsync() => club.InitializeAsync();
    public Task DisposeAsync() => ((IAsyncLifetime)club).DisposeAsync();

    private async Task<HttpClient> Joined(string qr, string name, bool anyTable = true)
    {
        var phone = club.CreateClient();
        await phone.Post($"/api/guest/{qr}/waiting/join", new { name, anyTable });
        return phone;
    }

    private async Task<JsonElement[]> List() => [.. (await club.Admin.Get("/api/board")).GetProperty("waiting").EnumerateArray()];
    private async Task<int> IdOf(string name) => (await List()).Single(w => w.GetProperty("guestName").GetString() == name).Int("waitingId");
    private async Task<string[]> Names() => [.. (await List()).Select(w => w.GetProperty("guestName").GetString()!)];
    private static async Task<JsonElement> Mine(HttpClient phone, string qr) => (await phone.Get($"/api/guest/{qr}")).GetProperty("waiting");
    private static async Task<string> State(HttpClient phone, string qr) => (await phone.Get($"/api/guest/{qr}")).GetProperty("table").GetProperty("state").GetString()!;
    private async Task<int> Start(int table) => (await club.Admin.Post($"/api/tables/{table}/start")).Int("sessionId");
    private Task Invite(int entry, int table) => club.Admin.Post($"/api/waiting/{entry}/invite", new { tableId = table });
    private async Task<int> RequestAt(int table) => (await club.BoardTable(table)).GetProperty("requests")[0].Int("requestId");

    /// <summary>A reservation that starts this many minutes from now. The club keeps Kathmandu time.</summary>
    private async Task<int> Reserve(int table, int inMinutes, int minutes = 60, string name = "Hari")
    {
        var id = (await club.Admin.Post("/api/reservations", Booking(table, Math.Max(inMinutes, 1), minutes, name))).GetInt32();
        if (inMinutes < 1) await club.Sql("UPDATE TableReservations SET StartTime = DATEADD(MINUTE, @by, StartTime), EndTime = DATEADD(MINUTE, @by, EndTime) WHERE ReservationId = @id", new { id, by = inMinutes - 1 });
        return id;
    }
    private static object Booking(int table, int inMinutes, int minutes = 60, string? name = "Hari", string? mobile = "98 4100 0000") => new
    {
        tableId = table, minutes, guestName = name, mobile,
        start = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow.AddMinutes(inMinutes), TimeZoneInfo.FindSystemTimeZoneById("Asia/Kathmandu")).ToString("yyyy-MM-dd'T'HH:mm"),
    };

    [Fact]
    public async Task From_waiting_to_playing()
    {
        var (table, qr) = await club.NewTable();
        var session = await Start(table);
        var ram = await Joined(qr, "Ram");
        var sita = await Joined(qr, "सीता", anyTable: false);
        Assert.Equal((0, 1), ((await Mine(ram, qr)).Int("ahead"), (await Mine(sita, qr)).Int("ahead")));
        await Http.Refused(HttpStatusCode.Conflict, async () => await Invite(await IdOf("Ram"), table)); // still in use
        await club.Admin.Post($"/api/sessions/{session}/stop", new { atRequestedTime = false });

        await Invite(await IdOf("Ram"), table);
        Assert.Equal(2, (await Mine(ram, qr)).Int("status"));
        Assert.Equal("held", await State(sita, qr));
        await Http.Refused(HttpStatusCode.Conflict, () => sita.Post($"/api/guest/{qr}/request", new { }));
        await Http.Refused(HttpStatusCode.Conflict, () => Start(table)); // also for the staff
        await Http.Refused(HttpStatusCode.Conflict, async () => await Invite(await IdOf("सीता"), table));

        await ram.Post($"/api/guest/{qr}/waiting/accept");
        Assert.Equal(1, (await ram.Get($"/api/guest/{qr}")).GetProperty("request").Int("status"));
        Assert.True((await club.BoardTable(table)).IsNull("session")); // accepting does not start the time
        await club.Admin.Post($"/api/requests/{await RequestAt(table)}/approve");
        Assert.Equal(1, (await ram.Get($"/api/guest/{qr}")).GetProperty("session").Int("status"));
        Assert.Equal(["सीता"], await Names());
        Assert.Equal(0, (await Mine(sita, qr)).Int("ahead"));
    }

    [Fact]
    public async Task An_invitation_that_is_not_accepted_runs_out()
    {
        var (table, qr) = await club.NewTable();
        var ram = await Joined(qr, "Ram");
        await Invite(await IdOf("Ram"), table);
        await club.Sql("UPDATE WaitingList SET ExpiresAt = DATEADD(MINUTE, -1, SYSUTCDATETIME())");
        await Http.Refused(HttpStatusCode.Conflict, () => ram.Post($"/api/guest/{qr}/waiting/accept"));
        Assert.Equal(6, (await Mine(ram, qr)).Int("status"));
        await Start(table); // free for others again
        Assert.Equal(6, (await club.Admin.Get("/api/waiting/history"))[0].Int("status"));
        var (_, qr2) = await club.NewTable();
        await ram.Post($"/api/guest/{qr2}/waiting/join", new { name = "Ram", anyTable = true }); // may join again
        // A missed turn is not mentioned any more after asking for a table.
        await ram.Post($"/api/guest/{qr2}/waiting/leave");
        await club.Sql("UPDATE WaitingList SET Status = 6, ModifiedDate = DATEADD(MINUTE, -1, ModifiedDate)");
        Assert.Equal(6, (await Mine(ram, qr2)).Int("status"));
        await ram.Post($"/api/guest/{qr2}/request", new { });
        Assert.True((await ram.Get($"/api/guest/{qr2}")).IsNull("waiting"));
    }

    [Fact]
    public async Task Nobody_jumps_the_queue_at_a_free_table()
    {
        var (table, qr) = await club.NewTable();
        var ram = await Joined(qr, "Ram");
        var late = club.CreateClient();
        Assert.Equal("waitingList", await State(late, qr));
        await Http.Refused(HttpStatusCode.Conflict, () => late.Post($"/api/guest/{qr}/request", new { name = "Late" }));
        // The first in line may simply ask, and keeps the place if the staff do not answer.
        Assert.Equal("available", await State(ram, qr));
        await ram.Post($"/api/guest/{qr}/request", new { });
        await ram.Post($"/api/guest/{qr}/cancel-request");
        Assert.Equal(1, (await Mine(ram, qr)).Int("status"));
        // Turned down means off the list.
        await ram.Post($"/api/guest/{qr}/request", new { });
        await club.Admin.Post($"/api/requests/{await RequestAt(table)}/reject", new { reason = "Closed soon" });
        Assert.Empty(await Names());
    }

    [Fact]
    public async Task Waiting_for_one_table_does_not_block_another()
    {
        var (_, qr1) = await club.NewTable();
        var (_, qr2) = await club.NewTable();
        await Joined(qr1, "Ram", anyTable: false);
        var gita = await Joined(qr2, "Gita", anyTable: false);
        Assert.Equal(0, (await Mine(gita, qr2)).Int("ahead"));
        var both = await Joined(qr1, "Shyam");
        Assert.Equal(2, (await Mine(both, qr1)).Int("ahead"));
    }

    [Fact]
    public async Task Staff_manage_the_list()
    {
        var (table, qr) = await club.NewTable();
        foreach (var name in new[] { "A", "B", "C" }) await club.Admin.Post("/api/waiting", new { guestName = name });
        await club.Admin.Post($"/api/waiting/{await IdOf("C")}/move", new { up = true });
        Assert.Equal(["A", "C", "B"], await Names());
        await Http.Refused(HttpStatusCode.Conflict, async () => await club.Admin.Post($"/api/waiting/{await IdOf("A")}/move", new { up = true }));
        await Invite(await IdOf("A"), table);
        await club.Admin.Post($"/api/waiting/{await IdOf("A")}/take-back");
        Assert.Equal(["A", "C", "B"], await Names());
        await club.Admin.Post($"/api/waiting/{await IdOf("A")}/remove");
        // Without a phone the staff start directly; a start by mistake gives the place back.
        var session = (await club.Admin.Post($"/api/waiting/{await IdOf("C")}/start", new { tableId = table })).Int("sessionId");
        Assert.Equal("C", (await club.BoardTable(table)).GetProperty("session").GetProperty("guestName").GetString());
        Assert.Equal(["B"], await Names());
        await club.Admin.Post($"/api/sessions/{session}/cancel", new { reason = "Mistake" });
        Assert.Equal(["C", "B"], await Names());
        await Http.Refused(HttpStatusCode.BadRequest, () => club.Admin.Post("/api/waiting", new { guestName = " " }));
        await Http.Refused(HttpStatusCode.Unauthorized, () => club.CreateClient().Post("/api/waiting", new { guestName = "X" }));
    }

    [Fact]
    public async Task One_place_per_phone_and_leaving_ends_the_request()
    {
        var (table, qr) = await club.NewTable();
        var ram = await Joined(qr, "Ram");
        await Http.Refused(HttpStatusCode.Conflict, () => ram.Post($"/api/guest/{qr}/waiting/join", new { name = "Ram", anyTable = true }));
        await Http.Refused(HttpStatusCode.Forbidden, () => club.CreateClient().Post($"/api/guest/{qr}/waiting/leave"));
        await Http.Refused(HttpStatusCode.BadRequest, () => club.CreateClient().Post($"/api/guest/{qr}/waiting/join", new { anyTable = true }));
        await Invite(await IdOf("Ram"), table);
        await ram.Post($"/api/guest/{qr}/waiting/accept");
        await Http.Refused(HttpStatusCode.Conflict, async () => await club.Admin.Post($"/api/waiting/{await IdOf("Ram")}/take-back"));
        await ram.Post($"/api/guest/{qr}/waiting/leave");
        Assert.Empty(await Names());
        Assert.Empty((await club.BoardTable(table)).GetProperty("requests").EnumerateArray());
    }

    [Fact]
    public async Task A_reserved_table_is_kept_free_shortly_before()
    {
        var (soon, qr) = await club.NewTable();
        var (later, laterQr) = await club.NewTable();
        var (other, _) = await club.NewTable();
        var reservation = await Reserve(soon, 20);
        await Reserve(later, 90);
        var phone = club.CreateClient();
        Assert.Equal(("reserved", "available"), (await State(phone, qr), await State(phone, laterQr)));
        Assert.DoesNotContain("Hari", (await phone.Get($"/api/guest/{qr}")).GetRawText()); // customers do not learn whose it is
        await Http.Refused(HttpStatusCode.Conflict, () => phone.Post($"/api/guest/{qr}/request", new { }));
        await Http.Refused(HttpStatusCode.Conflict, () => Start(soon));
        var playing = await Start(other);
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/sessions/{playing}/transfer", new { tableId = soon, rateChangeConfirmed = true }));
        await Start(later);

        var session = (await club.Admin.Post($"/api/reservations/{reservation}/start")).Int("sessionId");
        Assert.Equal("Hari", (await club.BoardTable(soon)).GetProperty("session").GetProperty("guestName").GetString());
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/reservations/{reservation}/start"));
        await club.Admin.Post($"/api/sessions/{session}/cancel", new { reason = "Mistake" });
        Assert.Equal(reservation, (await club.BoardTable(soon)).GetProperty("reservation").Int("reservationId")); // reserved again
    }

    [Fact]
    public async Task The_customer_says_it_is_their_reservation_and_staff_check()
    {
        var (table, qr) = await club.NewTable();
        var phone = club.CreateClient();
        await Http.Refused(HttpStatusCode.Conflict, () => phone.Post($"/api/guest/{qr}/request", new { myReservation = true }));
        var reservation = await Reserve(table, 10);
        await phone.Post($"/api/guest/{qr}/request", new { myReservation = true });
        Assert.Equal(reservation, (await club.BoardTable(table)).GetProperty("requests")[0].Int("reservationId"));
        await club.Admin.Post($"/api/requests/{await RequestAt(table)}/approve");
        Assert.Equal("Hari", (await club.BoardTable(table)).GetProperty("session").GetProperty("guestName").GetString());
        Assert.Equal(1, (await phone.Get($"/api/guest/{qr}")).GetProperty("session").Int("status"));
        Assert.Equal(2, await club.Scalar<byte>("SELECT Status FROM TableReservations WHERE ReservationId = @reservation", new { reservation }));
    }

    [Fact]
    public async Task A_cancelled_reservation_cannot_be_started()
    {
        var (table, qr) = await club.NewTable();
        var reservation = await Reserve(table, 10);
        await club.CreateClient().Post($"/api/guest/{qr}/request", new { myReservation = true });
        await club.Admin.Post($"/api/reservations/{reservation}/cancel", new { reason = "Called off" });
        await Http.Refused(HttpStatusCode.Conflict, async () => await club.Admin.Post($"/api/requests/{await RequestAt(table)}/approve"));
        Assert.Equal(3, await club.Scalar<byte>("SELECT Status FROM TableReservations WHERE ReservationId = @reservation", new { reservation }));
    }

    [Fact]
    public async Task A_late_customer_loses_the_hold_and_then_the_reservation()
    {
        var (table, qr) = await club.NewTable();
        var reservation = await Reserve(table, -16); // the club waits 15 minutes
        Assert.True((await club.BoardTable(table)).GetProperty("reservation").GetProperty("isLate").GetBoolean());
        Assert.Equal("available", await State(club.CreateClient(), qr));
        await club.Admin.Post($"/api/reservations/{reservation}/no-show");
        var (second, _) = await club.NewTable();
        await Reserve(second, -61);
        Assert.True((await club.BoardTable(second)).IsNull("reservation"));
        Assert.Equal(2, (await club.Admin.Get("/api/reservations")).EnumerateArray().Count(r => r.Int("status") == 4));
    }

    [Fact]
    public async Task Reservations_do_not_overlap_and_are_checked()
    {
        var (table, _) = await club.NewTable();
        var (other, _) = await club.NewTable();
        Task Save(object body) => club.Admin.Post("/api/reservations", body);
        var first = await Reserve(table, 120);
        await Http.Refused(HttpStatusCode.Conflict, () => Save(Booking(table, 150)));
        await Http.Refused(HttpStatusCode.Conflict, () => Save(Booking(table, 61)));
        await Save(Booking(table, 180)); // straight after
        await Save(Booking(other, 120));
        await Http.Refused(HttpStatusCode.BadRequest, () => Save(Booking(other, -60)));
        await Http.Refused(HttpStatusCode.BadRequest, () => Save(Booking(other, 60 * 24 * 8)));
        await Http.Refused(HttpStatusCode.BadRequest, () => Save(Booking(other, 300, minutes: 5)));
        await Http.Refused(HttpStatusCode.BadRequest, () => Save(Booking(other, 300, mobile: "call me")));
        await Http.Refused(HttpStatusCode.BadRequest, () => Save(Booking(other, 300, name: "")));
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Put($"/api/reservations/{first}", Booking(other, 120)));
        await club.Admin.Put($"/api/reservations/{first}", Booking(table, 110)); // may overlap with itself
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/reservations/{first}/no-show")); // not started yet
        await Http.Refused(HttpStatusCode.BadRequest, () => club.Admin.Post($"/api/reservations/{first}/cancel", new { reason = "" }));
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Delete($"/api/config/tables/{table}"));
        await club.Admin.Post($"/api/reservations/{first}/cancel", new { reason = "Called off" });
        await Save(Booking(table, 115, minutes: 60));
    }

    [Fact]
    public async Task Two_people_reserving_at_once_get_one_reservation()
    {
        var (table, _) = await club.NewTable();
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(async _ =>
        {
            try { await club.Admin.Post("/api/reservations", Booking(table, 120)); return 1; }
            catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.Conflict) { return 0; }
        }));
        Assert.Equal(1, results.Sum());
    }

    [Fact]
    public async Task Staff_have_the_bookings_but_the_board_shows_no_phone_numbers()
    {
        var (table, _) = await club.NewTable();
        await Reserve(table, 20);
        var staff = await club.LogInAs("Staff", "counter");
        Assert.Equal("98 4100 0000", (await staff.Get("/api/reservations"))[0].GetProperty("mobile").GetString());
        Assert.DoesNotContain("4100", (await staff.Get("/api/board")).GetRawText());
    }
}
