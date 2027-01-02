using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace SnookerClubApi.Tests;

public class VisitTests(Club club) : IClassFixture<Club>
{
    private async Task<int> RequestId(int tableId) => (await club.BoardTable(tableId)).GetProperty("requests")[0].Int("requestId");

    private async Task<(int TableId, string Qr, HttpClient Phone, int SessionId)> Playing()
    {
        var (table, qr) = await club.NewTable();
        var phone = club.CreateClient();
        await phone.Post($"/api/guest/{qr}/request", new { name = "राम" });
        var session = (await club.Admin.Post($"/api/requests/{await RequestId(table)}/approve")).Int("sessionId");
        return (table, qr, phone, session);
    }

    [Fact]
    public async Task Full_visit_from_scan_to_paid_bill()
    {
        var (table, qr) = await club.NewTable();
        var phone = club.CreateClient();

        // Scanning alone starts nothing
        var view = await phone.Get($"/api/guest/{qr}");
        Assert.Equal("available", view.GetProperty("table").GetProperty("state").GetString());
        Assert.True(view.IsNull("session") && view.IsNull("request"));

        await phone.Post($"/api/guest/{qr}/request", new { name = "राम" });
        Assert.Equal(1, (await phone.Get($"/api/guest/{qr}")).GetProperty("request").Int("status"));
        Assert.True((await club.BoardTable(table)).IsNull("session"));

        var session = (await club.Admin.Post($"/api/requests/{await RequestId(table)}/approve")).Int("sessionId");
        view = await phone.Get($"/api/guest/{qr}");
        Assert.Equal("राम", view.GetProperty("session").GetProperty("guestName").GetString());
        Assert.EndsWith("Z", view.GetProperty("session").GetProperty("startTime").GetString()); // UTC, so the timer is right in Nepal

        await club.PretendStarted(session, 60);
        await phone.Post($"/api/guest/{qr}/request-stop");
        Assert.False((await club.BoardTable(table)).GetProperty("session").IsNull("stopRequestedAt"));
        Assert.Equal(1, (await phone.Get($"/api/guest/{qr}")).GetProperty("session").Int("status")); // still running until confirmed

        var invoiceId = (await club.Admin.Post($"/api/sessions/{session}/stop", new { atRequestedTime = true })).Int("invoiceId");
        Assert.True((await club.BoardTable(table)).IsNull("session")); // free before payment
        var invoice = (await phone.Get($"/api/guest/{qr}")).GetProperty("invoice");
        Assert.InRange(invoice.Money("totalAmount"), 300m, 305m);
        var due = invoice.Money("due");

        await club.Admin.Post($"/api/invoices/{invoiceId}/payments", new { method = 1, amount = 100 });
        Assert.Equal(2, (await club.Admin.Get($"/api/invoices/{invoiceId}")).Int("status"));
        await Http.Refused(HttpStatusCode.BadRequest, () => club.Admin.Post($"/api/invoices/{invoiceId}/payments", new { method = 1, amount = due }));
        await club.Admin.Post($"/api/invoices/{invoiceId}/payments", new { method = 3, amount = due - 100, reference = "QR-1" });
        Assert.Equal(3, (await phone.Get($"/api/guest/{qr}")).GetProperty("invoice").Int("status"));
        Assert.Equal(3, await club.Scalar<int>("SELECT Status FROM TableSessions WHERE SessionId = @session", new { session }));
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/invoices/{invoiceId}/payments", new { method = 1, amount = 1 }));

        // and the same phone can ask to play again
        await phone.Post($"/api/guest/{qr}/request", new { });
        Assert.Equal(1, (await phone.Get($"/api/guest/{qr}")).GetProperty("request").Int("status"));
    }

    [Fact]
    public async Task Another_phone_at_the_table_sees_only_occupied()
    {
        var (_, qr, _, _) = await Playing();
        var stranger = club.CreateClient();
        var view = await stranger.Get($"/api/guest/{qr}");
        Assert.Equal("occupied", view.GetProperty("table").GetProperty("state").GetString());
        Assert.True(view.IsNull("session") && view.IsNull("invoice"));
        await Http.Refused(HttpStatusCode.Forbidden, () => stranger.Post($"/api/guest/{qr}/request-stop"));
        await Http.Refused(HttpStatusCode.Conflict, () => stranger.Post($"/api/guest/{qr}/request", new { }));
    }

    [Fact]
    public async Task Stop_charges_to_the_time_asked_or_to_now()
    {
        var (_, qr, phone, session) = await Playing();
        await club.PretendStarted(session, 60);
        await phone.Post($"/api/guest/{qr}/request-stop");
        await club.Sql("UPDATE TableSessions SET StopRequestedAt = DATEADD(MINUTE, 40, StartTime) WHERE SessionId = @session", new { session });
        await phone.Post($"/api/guest/{qr}/request-stop"); // pressing again does not move the time
        var id = (await club.Admin.Post($"/api/sessions/{session}/stop", new { atRequestedTime = true })).Int("invoiceId");
        Assert.Equal(200m, (await club.Admin.Get($"/api/invoices/{id}")).Money("totalAmount"));

        var (_, qr2, phone2, session2) = await Playing();
        await club.PretendStarted(session2, 60);
        await phone2.Post($"/api/guest/{qr2}/request-stop");
        await club.Sql("UPDATE TableSessions SET StopRequestedAt = DATEADD(MINUTE, 40, StartTime) WHERE SessionId = @session2", new { session2 });
        var id2 = (await club.Admin.Post($"/api/sessions/{session2}/stop", new { atRequestedTime = false })).Int("invoiceId");
        Assert.InRange((await club.Admin.Get($"/api/invoices/{id2}")).Money("totalAmount"), 300m, 305m);
    }

    [Fact]
    public async Task Short_game_pays_the_minimum_by_time_or_by_amount()
    {
        foreach (var (rate, expected) in new (object, decimal)[]
        {
            (new { rateName = "time", ratePerMinute = 5, minimumType = 1, minimumMinutes = 30, minimumAmount = 0 }, 150m),
            (new { rateName = "amount", ratePerMinute = 5, minimumType = 2, minimumMinutes = 0, minimumAmount = 120 }, 120m),
        })
        {
            var (table, _) = await club.NewTable(rate);
            var session = (await club.Admin.Post($"/api/tables/{table}/start", new { })).Int("sessionId");
            var invoice = (await club.Admin.Post($"/api/sessions/{session}/stop", new { atRequestedTime = false })).Int("invoiceId");
            Assert.Equal(expected, (await club.Admin.Get($"/api/invoices/{invoice}")).Money("totalAmount"));
        }
    }

    [Fact]
    public async Task Cancelled_session_needs_a_reason_and_bills_nothing()
    {
        var (table, _, _, session) = await Playing();
        await Http.Refused(HttpStatusCode.BadRequest, () => club.Admin.Post($"/api/sessions/{session}/cancel", new { reason = "  " }));
        await club.Admin.Post($"/api/sessions/{session}/cancel", new { reason = "Wrong table" });
        Assert.True((await club.BoardTable(table)).IsNull("session"));
        Assert.Equal(0, await club.Scalar<int>("SELECT COUNT(*) FROM InvoiceLines WHERE SessionId = @session", new { session }));
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/sessions/{session}/stop", new { atRequestedTime = false }));
    }

    [Fact]
    public async Task Changing_the_rate_does_not_change_a_running_game()
    {
        var (table, _, _, session) = await Playing();
        await club.PretendStarted(session, 59);
        var rateId = await club.Scalar<int>("SELECT TableRateId FROM SnookerTables WHERE TableId = @table", new { table });
        await club.Admin.Put($"/api/config/rates/{rateId}", new { rateName = "dear", ratePerMinute = 50, minimumType = 1, minimumMinutes = 0, minimumAmount = 0 });
        var invoice = (await club.Admin.Post($"/api/sessions/{session}/stop", new { atRequestedTime = false })).Int("invoiceId");
        Assert.InRange((await club.Admin.Get($"/api/invoices/{invoice}")).Money("totalAmount"), 295m, 300m);
    }

    [Fact]
    public async Task Pressing_start_together_starts_one_game()
    {
        var (table, _) = await club.NewTable();
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            try { await club.Admin.Post($"/api/tables/{table}/start", new { }); return HttpStatusCode.OK; }
            catch (HttpRequestException e) { return e.StatusCode!.Value; }
        }));
        Assert.Single(results, HttpStatusCode.OK);
        Assert.Equal(7, results.Count(r => r == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Pressing_stop_or_pay_together_bills_and_pays_once()
    {
        var (_, _, _, session) = await Playing();
        async Task<JsonElement?> Try(Func<Task<JsonElement>> call) { try { return await call(); } catch (HttpRequestException) { return null; } }
        var stops = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Try(() => club.Admin.Post($"/api/sessions/{session}/stop", new { atRequestedTime = false }))));
        var invoice = Assert.Single(stops, s => s is not null)!.Value.Int("invoiceId");
        var pays = await Task.WhenAll(Enumerable.Range(0, 5).Select(async _ =>
        {
            try { await club.Admin.Post($"/api/invoices/{invoice}/payments", new { method = 1, amount = 150 }); return true; } catch (HttpRequestException) { return false; }
        }));
        Assert.Single(pays, true);
        Assert.Equal(0m, (await club.Admin.Get($"/api/invoices/{invoice}")).Money("due"));
    }

    [Fact]
    public async Task Invoice_numbers_have_no_gaps()
    {
        var numbers = new List<int>();
        for (var i = 0; i < 3; i++)
        {
            var (_, _, _, session) = await Playing();
            await club.Admin.Post($"/api/sessions/{session}/stop", new { atRequestedTime = false });
        }
        Assert.Equal(await club.Scalar<int>("SELECT LastNumber FROM DocumentCounters WHERE CounterKey = 'INVOICE'"), await club.Scalar<int>("SELECT COUNT(*) FROM Invoices"));
        Assert.Equal(1, await club.Scalar<int>("SELECT COUNT(*) FROM Invoices WHERE InvoiceNumber = 'INV-00001'"));
    }

    [Fact]
    public async Task Approving_one_customer_turns_the_others_down()
    {
        var (table, qr) = await club.NewTable();
        HttpClient first = club.CreateClient(), second = club.CreateClient();
        await first.Post($"/api/guest/{qr}/request", new { name = "A" });
        await second.Post($"/api/guest/{qr}/request", new { name = "B" });
        await Http.Refused(HttpStatusCode.Conflict, () => second.Post($"/api/guest/{qr}/request", new { name = "B again" }));
        await club.Admin.Post($"/api/requests/{await RequestId(table)}/approve");
        Assert.Equal(1, (await first.Get($"/api/guest/{qr}")).GetProperty("session").Int("status"));
        var request = (await second.Get($"/api/guest/{qr}")).GetProperty("request");
        Assert.Equal(3, request.Int("status"));
        Assert.False(request.IsNull("decisionReason"));
    }

    [Fact]
    public async Task Requests_can_be_cancelled_rejected_or_expire()
    {
        var (table, qr) = await club.NewTable();
        var phone = club.CreateClient();
        await phone.Post($"/api/guest/{qr}/request", new { });
        await phone.Post($"/api/guest/{qr}/cancel-request");
        Assert.Equal(4, (await phone.Get($"/api/guest/{qr}")).GetProperty("request").Int("status"));

        await phone.Post($"/api/guest/{qr}/request", new { });
        await club.Admin.Post($"/api/requests/{await RequestId(table)}/reject", new { reason = "Closing soon" });
        Assert.Equal("Closing soon", (await phone.Get($"/api/guest/{qr}")).GetProperty("request").GetProperty("decisionReason").GetString());

        await phone.Post($"/api/guest/{qr}/request", new { });
        var id = await RequestId(table);
        await club.Sql("UPDATE SessionRequests SET ExpiresAt = DATEADD(MINUTE, -1, SYSUTCDATETIME()) WHERE RequestId = @id", new { id });
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/requests/{id}/approve"));
        Assert.Equal(5, (await phone.Get($"/api/guest/{qr}")).GetProperty("request").Int("status"));
    }

    [Fact]
    public async Task Transfer_moves_the_game_and_frees_the_old_table()
    {
        var (from, qr, phone, session) = await Playing();
        var (to, _) = await club.NewTable();
        await club.Admin.Post($"/api/sessions/{session}/transfer", new { tableId = to });
        Assert.True((await club.BoardTable(from)).IsNull("session"));
        Assert.Equal(session, (await club.BoardTable(to)).GetProperty("session").Int("sessionId"));
        Assert.Equal(session, (await phone.Get($"/api/guest/{qr}")).GetProperty("session").Int("sessionId")); // old QR still shows it
        var (_, _, _, other) = await Playing();
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/sessions/{other}/transfer", new { tableId = to }));
    }

    [Fact]
    public async Task Customer_phones_get_live_updates_but_not_the_staff_feed()
    {
        var (_, _, _, session) = await Playing();
        var (to, _) = await club.NewTable();
        HubConnection Connect(string hub) => new HubConnectionBuilder()
            .WithUrl($"http://localhost/hubs/{hub}", o => { o.HttpMessageHandlerFactory = _ => club.Server.CreateHandler(); o.Transports = HttpTransportType.LongPolling; }).Build();

        await using var phone = Connect("table");
        var told = new SemaphoreSlim(0);
        phone.On("changed", () => { told.Release(); });
        await phone.StartAsync();
        await club.Admin.Post($"/api/sessions/{session}/transfer", new { tableId = to });
        Assert.True(await told.WaitAsync(TimeSpan.FromSeconds(5)));
        await club.Admin.Post($"/api/sessions/{session}/stop", new { atRequestedTime = false });
        Assert.True(await told.WaitAsync(TimeSpan.FromSeconds(5)));

        await using var outsider = Connect("staff");
        await Http.Refused(HttpStatusCode.Unauthorized, () => outsider.StartAsync());
    }

    [Fact]
    public async Task Code_moves_a_game_to_another_phone_once()
    {
        var (_, qr, old, session) = await Playing();
        var code = (await club.Admin.Post($"/api/sessions/{session}/link-code")).GetProperty("code").GetString();
        var wrong = code == "000000" ? "111111" : "000000";
        HttpClient phone = club.CreateClient(), late = club.CreateClient();
        await Http.Refused(HttpStatusCode.BadRequest, () => phone.Post($"/api/guest/{qr}/connect", new { code = wrong }));
        await phone.Post($"/api/guest/{qr}/connect", new { code });
        Assert.Equal(session, (await phone.Get($"/api/guest/{qr}")).GetProperty("session").Int("sessionId"));
        Assert.True((await old.Get($"/api/guest/{qr}")).IsNull("session"));
        await Http.Refused(HttpStatusCode.BadRequest, () => late.Post($"/api/guest/{qr}/connect", new { code }));
    }

    [Fact]
    public async Task Guessing_the_phone_code_is_stopped_after_five_tries()
    {
        var (_, qr, _, session) = await Playing();
        var code = (await club.Admin.Post($"/api/sessions/{session}/link-code")).GetProperty("code").GetString();
        var wrong = code == "000000" ? "111111" : "000000";
        var phone = club.CreateClient();
        for (var i = 0; i < 5; i++) await Http.Refused(HttpStatusCode.BadRequest, () => phone.Post($"/api/guest/{qr}/connect", new { code = wrong }));
        await Http.Refused(HttpStatusCode.BadRequest, () => phone.Post($"/api/guest/{qr}/connect", new { code }));
    }

    [Fact]
    public async Task Out_of_service_or_replaced_qr_cannot_be_used()
    {
        var (table, qr) = await club.NewTable();
        var number = await club.Scalar<string>("SELECT TableNumber FROM SnookerTables WHERE TableId = @table", new { table });
        var rate = await club.Scalar<int>("SELECT TableRateId FROM SnookerTables WHERE TableId = @table", new { table });
        await club.Admin.Put($"/api/config/tables/{table}", new { tableNumber = number, tableRateId = rate, status = 2 });
        var phone = club.CreateClient();
        await Http.Refused(HttpStatusCode.Conflict, () => phone.Post($"/api/guest/{qr}/request", new { }));
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/tables/{table}/start", new { }));
        await club.Admin.Post($"/api/config/tables/{table}/new-qr");
        await Http.Refused(HttpStatusCode.NotFound, () => phone.Get($"/api/guest/{qr}"));
    }

    [Fact]
    public async Task Help_is_shown_once_until_handled()
    {
        var (table, qr) = await club.NewTable();
        var phone = club.CreateClient();
        await phone.Post($"/api/guest/{qr}/help");
        await phone.Post($"/api/guest/{qr}/help");
        var help = (await club.BoardTable(table)).GetProperty("help").Int("helpRequestId");
        await club.Admin.Post($"/api/help/{help}/done");
        Assert.True((await club.BoardTable(table)).IsNull("help"));
    }

    [Fact]
    public async Task Help_follows_a_moved_game()
    {
        var (from, qr, phone, session) = await Playing();
        var (to, _) = await club.NewTable();
        async Task<bool> Asks(int table) => !(await club.BoardTable(table)).IsNull("help");
        async Task Done() => await club.Admin.Post($"/api/help/{(await club.BoardTable(to)).GetProperty("help").Int("helpRequestId")}/done");

        // Asked before the move: it goes along.
        await phone.Post($"/api/guest/{qr}/help");
        await club.Admin.Post($"/api/sessions/{session}/transfer", new { tableId = to });
        Assert.Equal((false, true), (await Asks(from), await Asks(to)));
        await Done();

        // Asked after the move, with the page of the first table still open.
        await phone.Post($"/api/guest/{qr}/help");
        Assert.Equal((false, true), (await Asks(from), await Asks(to)));
        await Done();

        // Asked while looking at the bill.
        await club.Admin.Post($"/api/sessions/{session}/stop", new { atRequestedTime = false });
        await phone.Post($"/api/guest/{qr}/help", new { atMyGame = true });
        Assert.Equal((false, true), (await Asks(from), await Asks(to)));
        await Done();

        // Somebody else, or the same phone back at the first table, means that table.
        await phone.Post($"/api/guest/{qr}/help");
        Assert.Equal((true, false), (await Asks(from), await Asks(to)));
    }

    [Fact]
    public async Task Moving_to_a_table_that_already_asks_for_help_keeps_one_call()
    {
        var (from, qr, phone, session) = await Playing();
        var (to, toQr) = await club.NewTable();
        await phone.Post($"/api/guest/{qr}/help");
        await club.CreateClient().Post($"/api/guest/{toQr}/help");
        await club.Admin.Post($"/api/sessions/{session}/transfer", new { tableId = to });
        Assert.True((await club.BoardTable(from)).IsNull("help"));
        Assert.False((await club.BoardTable(to)).IsNull("help"));
    }

    [Fact]
    public async Task Keep_playing_clears_the_stop_request()
    {
        var (table, qr, phone, session) = await Playing();
        await phone.Post($"/api/guest/{qr}/request-stop");
        await club.Admin.Post($"/api/sessions/{session}/keep-playing");
        Assert.True((await club.BoardTable(table)).GetProperty("session").IsNull("stopRequestedAt"));
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/sessions/{session}/stop", new { atRequestedTime = true }));
    }
}

/// <summary>Uses its own club because these settings affect every bill.</summary>
public class SettingsTests(Club club) : IClassFixture<Club>
{
    [Fact]
    public async Task Tax_and_charge_blocks_apply_and_bad_values_are_refused()
    {
        foreach (var (key, value) in new[] { ("TAX_RATE", "101"), ("TAX_RATE", "abc"), ("CHARGE_BLOCK_MINUTES", "0"), ("PUBLIC_URL", "ftp://x"), ("NOPE", "1") })
            await Http.Refused(HttpStatusCode.BadRequest, () => club.Admin.Put("/api/settings", new Dictionary<string, string> { [key] = value }));

        // A time zone where it is about noon, so that a game from 50 minutes ago is never yesterday's.
        var zone = (DateTime.UtcNow.Hour - 12) switch { 0 => "Etc/GMT", var behind => $"Etc/GMT{behind:+0;-0}" };
        await club.Admin.Put("/api/settings", new Dictionary<string, string> { ["TAX_RATE"] = "13", ["CHARGE_BLOCK_MINUTES"] = "15", ["TIME_ZONE"] = zone });
        var (table, _) = await club.NewTable();
        var session = (await club.Admin.Post($"/api/tables/{table}/start", new { })).Int("sessionId");
        await club.PretendStarted(session, 50);
        var id = (await club.Admin.Post($"/api/sessions/{session}/stop", new { atRequestedTime = false })).Int("invoiceId");
        var invoice = await club.Admin.Get($"/api/invoices/{id}");
        Assert.Equal((300m, 39m, 339m), (invoice.Money("subTotal"), invoice.Money("taxAmount"), invoice.Money("totalAmount"))); // 60 min x 5, + 13%

        await club.Admin.Post($"/api/invoices/{id}/payments", new { method = 1, amount = 39 });
        var today = await club.Admin.Get("/api/today");
        Assert.Equal((39m, 300m, 1), (today.Money("takings"), today.Money("unpaidAmount"), today.Int("sessionsStarted")));
    }
}
