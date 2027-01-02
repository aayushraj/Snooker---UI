using System.Net;
using System.Text.Json;

namespace SnookerClubApi.Tests;

/// <summary>Charging by frame, and moving between tables with different rates.</summary>
public class RateTests(Club club) : IClassFixture<Club>
{
    private static object Minute(decimal price, int minimum = 0) => new { rateName = "minute", chargeBy = 1, ratePerMinute = price, minimumType = 1, minimumMinutes = minimum, minimumAmount = 0 };
    private static object Frame(decimal price) => new { rateName = "frame", chargeBy = 2, ratePerMinute = 0, ratePerFrame = price, minimumType = 1, minimumMinutes = 0, minimumAmount = 0 };
    private static readonly object Both = new { rateName = "both", chargeBy = 3, ratePerMinute = 5, ratePerFrame = 120, minimumType = 1, minimumMinutes = 30, minimumAmount = 0 };

    private async Task<int> Start(int table, object? body = null) => (await club.Admin.Post($"/api/tables/{table}/start", body ?? new { })).Int("sessionId");

    private async Task<JsonElement> Stop(int session, object? body = null) =>
        await club.Admin.Get($"/api/invoices/{(await club.Admin.Post($"/api/sessions/{session}/stop", body ?? new { atRequestedTime = false })).Int("invoiceId")}");

    private async Task<bool> Move(int session, int table, object? body = null) =>
        (await club.Admin.Post($"/api/sessions/{session}/transfer", body ?? new { tableId = table })).GetProperty("rateChanged").GetBoolean();

    private static string[] Lines(JsonElement invoice) =>
        [.. invoice.GetProperty("lines").EnumerateArray().Select(l => $"{l.GetProperty("description").GetString()!.Split(": ")[1]} = {l.Money("lineTotal"):0}")];

    [Fact]
    public async Task A_game_by_frame_charges_the_frames()
    {
        var (table, _) = await club.NewTable(Frame(120));
        var session = await Start(table);
        await club.Admin.Post($"/api/sessions/{session}/frames", new { frames = 2 });
        Assert.Equal(240m, (await club.BoardTable(table)).GetProperty("session").Money("estimatedCharge"));
        Assert.Equal(["3 frames = 360"], Lines(await Stop(session, new { atRequestedTime = false, frames = 3 })));
    }

    [Fact]
    public async Task Frames_must_be_counted_before_the_bill()
    {
        var (table, _) = await club.NewTable(Frame(120));
        var session = await Start(table);
        await Http.Refused(HttpStatusCode.BadRequest, () => Stop(session));
        await Http.Refused(HttpStatusCode.BadRequest, () => Stop(session, new { frames = -1 }));
        var (other, _) = await club.NewTable(Minute(5));
        var byMinute = await Start(other);
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/sessions/{byMinute}/frames", new { frames = 2 }));
        await Http.Refused(HttpStatusCode.Conflict, () => Start(table, new { chargeBy = 1 }));
    }

    [Fact]
    public async Task The_customer_chooses_minute_or_frame()
    {
        var (table, qr) = await club.NewTable(Both);
        var phone = club.CreateClient();
        await phone.Post($"/api/guest/{qr}/request", new { name = "Sita", chargeBy = 2 });
        var request = (await club.BoardTable(table)).GetProperty("requests")[0];
        Assert.Equal(2, request.Int("chargeBy"));
        await club.Admin.Post($"/api/requests/{request.Int("requestId")}/approve");
        Assert.Equal(2, (await phone.Get($"/api/guest/{qr}")).GetProperty("session").Int("chargeBy"));

        var (single, singleQr) = await club.NewTable(Minute(5));
        await Http.Refused(HttpStatusCode.Conflict, () => club.CreateClient().Post($"/api/guest/{singleQr}/request", new { chargeBy = 2 }));
        Assert.Equal(1, (await club.BoardTable(single)).Int("chargeBy"));
    }

    [Fact]
    public async Task Moving_to_another_rate_charges_each_part_at_its_own_price()
    {
        var (from, qr) = await club.NewTable(Minute(5, minimum: 30));
        var (to, _) = await club.NewTable(Minute(8, minimum: 30));
        var phone = club.CreateClient();
        await phone.Post($"/api/guest/{qr}/request", new { });
        var session = (await club.Admin.Post($"/api/requests/{(await club.BoardTable(from)).GetProperty("requests")[0].Int("requestId")}/approve")).Int("sessionId");
        await club.Sql("UPDATE TableSessions SET StartTime = DATEADD(SECOND, -1170, StartTime) WHERE SessionId = @session", new { session }); // 19.5 minutes
        Assert.True(await Move(session, to));

        // The customer is told what it was and what it is now.
        var mine = (await phone.Get($"/api/guest/{qr}")).GetProperty("session");
        Assert.Equal(8m, mine.Money("ratePerMinute"));
        Assert.Equal((5m, 100m), (mine.GetProperty("parts")[0].Money("ratePerMinute"), mine.GetProperty("parts")[0].Money("amount")));

        await club.Sql("UPDATE TableSessions SET StartTime = DATEADD(SECOND, -1200, StartTime) WHERE SessionId = @session", new { session }); // 39.5 in all
        Assert.Equal(["played 20 min = 100", "played 20 min = 160"], Lines(await Stop(session)));
    }

    [Fact]
    public async Task Moving_to_the_same_rate_or_price_changes_nothing()
    {
        var (from, _) = await club.NewTable(Minute(5));
        var rate = await club.Scalar<int>("SELECT TableRateId FROM SnookerTables WHERE TableId = @from", new { from });
        var same = (await club.Admin.Post("/api/config/tables", new { tableNumber = "S1", tableRateId = rate, status = 1 })).GetInt32();
        var (equal, _) = await club.NewTable(Minute(5));
        var session = await Start(from);
        await club.Admin.Put($"/api/config/rates/{rate}", Minute(50)); // a new price is for new games
        Assert.False(await Move(session, same));
        Assert.Equal(5m, (await club.BoardTable(same)).GetProperty("session").Money("ratePerMinute"));
        Assert.False(await Move(session, equal));
        Assert.Single(Lines(await Stop(session)));
    }

    [Fact]
    public async Task Moving_between_frame_and_minute()
    {
        var (frame, _) = await club.NewTable(Frame(120));
        var (minute, _) = await club.NewTable(Minute(5));
        var (both, _) = await club.NewTable(Both);
        var session = await Start(frame);
        Assert.True(await Move(session, minute, new { tableId = minute, frames = 2 }));
        await club.PretendStarted(session, 10);
        Assert.True(await Move(session, both, new { tableId = both, chargeBy = 2 }));
        var lines = Lines(await Stop(session, new { frames = 1 }));
        Assert.Equal(("2 frames = 240", "1 frame = 120"), (lines[0], lines[2]));
        Assert.Matches("played 1[01] min = 5[05]", lines[1]);
    }

    [Fact]
    public async Task A_rate_needs_a_sensible_price()
    {
        await Http.Refused(HttpStatusCode.BadRequest, () => club.NewTable(Frame(-1)));
        await Http.Refused(HttpStatusCode.BadRequest, () => club.NewTable(new { rateName = "x", chargeBy = 4, ratePerMinute = 5, minimumType = 1 }));
    }
}
