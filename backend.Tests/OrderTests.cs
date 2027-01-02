using System.Net;
using System.Text.Json;

namespace SnookerClubApi.Tests;

public class OrderTests(Club club) : IClassFixture<Club>
{
    private static int _n;

    /// <summary>Tea at 50 and momo at 180.50, in a category of their own.</summary>
    private async Task<(int Tea, int Momo)> Menu()
    {
        var category = (await club.Admin.Post("/api/config/menu/categories", new { categoryName = $"खाना {Interlocked.Increment(ref _n)}" })).GetInt32();
        async Task<int> Item(string name, decimal price) =>
            (await club.Admin.Post("/api/config/menu/items", new { categoryId = category, itemName = name, sellingPrice = price })).GetInt32();
        return (await Item("चिया", 50), await Item("Momo", 180.50m));
    }

    private static object Order(decimal total, params (int Id, int Quantity)[] items) => Named(null, total, items);
    private static object Named(string? name, decimal total, params (int Id, int Quantity)[] items) =>
        new { name, total, items = items.Select(i => new { itemId = i.Id, quantity = i.Quantity }) };

    private async Task<JsonElement[]> Open() => [.. (await club.Admin.Get("/api/board")).GetProperty("orders").EnumerateArray()];
    private async Task<JsonElement> OrderAt(int table)
    {
        var label = (await club.BoardTable(table)).GetProperty("label").GetString();
        return (await Open()).Last(o => o.GetProperty("tableLabel").GetString() == label);
    }
    private static async Task<JsonElement[]> Mine(HttpClient phone, string qr) => [.. (await phone.Get($"/api/guest/{qr}")).GetProperty("orders").EnumerateArray()];
    private Task Accept(int order) => club.Admin.Post($"/api/orders/{order}/status", new { status = 2 });

    private async Task<(int Table, string Qr, HttpClient Phone, int Session)> Playing(HttpClient? existing = null)
    {
        var (table, qr) = await club.NewTable();
        var phone = existing ?? club.CreateClient();
        await phone.Post($"/api/guest/{qr}/request", new { name = "राम" });
        var request = (await club.BoardTable(table)).GetProperty("requests")[0].Int("requestId");
        return (table, qr, phone, (await club.Admin.Post($"/api/requests/{request}/approve")).Int("sessionId"));
    }

    private async Task<JsonElement> Stop(int session) =>
        await club.Admin.Get($"/api/invoices/{(await club.Admin.Post($"/api/sessions/{session}/stop", new { atRequestedTime = false })).Int("invoiceId")}");

    [Fact]
    public async Task Food_ordered_while_playing_is_on_the_bill_of_the_game()
    {
        var (tea, momo) = await Menu();
        var (table, qr, phone, session) = await Playing();
        await phone.Post($"/api/guest/{qr}/orders", Order(280.50m, (tea, 2), (momo, 1)));
        var order = await OrderAt(table);
        Assert.Equal(("राम", 1, 280.50m), (order.GetProperty("guestName").GetString(), order.Int("status"), order.Money("total")));
        Assert.Equal(0m, (await phone.Get($"/api/guest/{qr}")).GetProperty("session").Money("ordersTotal")); // not agreed yet

        await Http.Refused(HttpStatusCode.Conflict, () => Stop(session)); // nobody answered the order
        await Accept(order.Int("orderId"));
        Assert.Equal(280.50m, (await phone.Get($"/api/guest/{qr}")).GetProperty("session").Money("ordersTotal"));
        await club.Admin.Post("/api/orders", new { sessionId = session, total = 50, items = new[] { new { itemId = tea, quantity = 1 } } }); // told to the staff

        var invoice = await Stop(session);
        Assert.Equal(150m + 330.50m, invoice.Money("totalAmount"));
        var lines = invoice.GetProperty("lines").EnumerateArray().ToArray();
        Assert.Equal(("चिया", 3m, 150m), (lines[1].GetProperty("description").GetString(), lines[1].Money("quantity"), lines[1].Money("lineTotal")));
        Assert.Equal(3, lines.Length);

        // Billed but not brought yet: both sides still see it until it is served.
        Assert.Equal(2, (await Mine(phone, qr)).Length);
        foreach (var o in await Open()) if (o.GetProperty("billed").GetBoolean()) await club.Admin.Post($"/api/orders/{o.Int("orderId")}/status", new { status = 4 });
        Assert.Empty(await Mine(phone, qr));
        Assert.DoesNotContain(await Open(), o => o.Int("orderId") == order.Int("orderId"));
    }

    [Fact]
    public async Task Someone_waiting_orders_and_pays_without_playing()
    {
        var (tea, momo) = await Menu();
        var (table, qr) = await club.NewTable();
        var phone = club.CreateClient();
        await Http.Refused(HttpStatusCode.BadRequest, () => phone.Post($"/api/guest/{qr}/orders", Order(50, (tea, 1)))); // who is it for?
        await phone.Post($"/api/guest/{qr}/orders", Named("Gita", 50, (tea, 1)));
        await phone.Post($"/api/guest/{qr}/orders", Named("Gita", 180.50m, (momo, 1)));
        var orders = (await Mine(phone, qr)).Select(o => o.Int("orderId")).ToArray();
        Assert.Equal(2, orders.Length);
        await Accept(orders[0]);
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/orders/{orders[0]}/bill")); // the other is not answered
        await club.Admin.Post($"/api/orders/{orders[1]}/status", new { status = 4 });
        var id = (await club.Admin.Post($"/api/orders/{orders[0]}/bill")).Int("invoiceId");
        var invoice = await club.Admin.Get($"/api/invoices/{id}");
        Assert.Equal(("Gita", 230.50m), (invoice.GetProperty("customerName").GetString(), invoice.Money("totalAmount")));
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/orders/{orders[1]}/bill"));
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/orders/{orders[1]}/cancel", new { reason = "x" }));
        await club.Admin.Post($"/api/invoices/{id}/payments", new { method = 1, amount = 230.50m });
        Assert.All(await Mine(phone, qr), o => Assert.True(o.GetProperty("paid").GetBoolean()));
        Assert.Equal("available", (await phone.Get($"/api/guest/{qr}")).GetProperty("table").GetProperty("state").GetString());
        Assert.True((await club.BoardTable(table)).IsNull("session"));
    }

    [Fact]
    public async Task What_was_ordered_while_waiting_joins_the_game()
    {
        var (tea, _) = await Menu();
        var (_, qr) = await club.NewTable();
        var phone = club.CreateClient();
        await phone.Post($"/api/guest/{qr}/orders", Named("Ram", 50, (tea, 1)));
        await Accept((await Mine(phone, qr))[0].Int("orderId"));
        var (_, _, _, session) = await Playing(phone);
        Assert.Equal(200m, (await Stop(session)).Money("totalAmount"));
    }

    [Fact]
    public async Task Cancelling_a_game_still_leaves_the_food_to_pay()
    {
        var (tea, _) = await Menu();
        var (table, qr, phone, session) = await Playing();
        await phone.Post($"/api/guest/{qr}/orders", Order(50, (tea, 1)));
        var order = (await OrderAt(table)).Int("orderId");
        await Accept(order);
        await club.Admin.Post($"/api/sessions/{session}/cancel", new { reason = "Wrong table" });
        Assert.Single(await Mine(phone, qr));
        var invoice = await club.Admin.Get($"/api/invoices/{(await club.Admin.Post($"/api/orders/{order}/bill")).Int("invoiceId")}");
        Assert.Equal(("राम", 50m), (invoice.GetProperty("customerName").GetString(), invoice.Money("totalAmount")));
    }

    [Fact]
    public async Task The_server_decides_the_price_and_what_is_for_sale()
    {
        var (tea, momo) = await Menu();
        var (_, qr, phone, _) = await Playing();
        Task Send(object order) => phone.Post($"/api/guest/{qr}/orders", order);
        await Http.Refused(HttpStatusCode.Conflict, () => Send(Order(1, (tea, 1)))); // not the real price
        await Http.Refused(HttpStatusCode.BadRequest, () => Send(Order(0)));
        await Http.Refused(HttpStatusCode.BadRequest, () => Send(Order(-50, (tea, -1))));
        await Http.Refused(HttpStatusCode.BadRequest, () => Send(Order(50, (tea, 2), (tea, -1))));
        await Http.Refused(HttpStatusCode.BadRequest, () => Send(Order(50 * 51, (tea, 51))));
        await Http.Refused(HttpStatusCode.Conflict, () => Send(Order(0, (999_999, 1))));
        await club.Admin.Post($"/api/menu/items/{momo}/available", new { isAvailable = false });
        await Http.Refused(HttpStatusCode.Conflict, () => Send(Order(180.50m, (momo, 1))));
        await club.Admin.Delete($"/api/config/menu/items/{tea}");
        await Http.Refused(HttpStatusCode.Conflict, () => Send(Order(50, (tea, 1))));
        Assert.Empty(await Mine(phone, qr));
    }

    [Fact]
    public async Task Sending_twice_orders_once_and_floods_are_stopped()
    {
        var (tea, _) = await Menu();
        var (_, qr, phone, _) = await Playing();
        var same = new { total = 50, key = Guid.NewGuid(), items = new[] { new { itemId = tea, quantity = 1 } } };
        await phone.Post($"/api/guest/{qr}/orders", same);
        await phone.Post($"/api/guest/{qr}/orders", same);
        Assert.Single(await Mine(phone, qr));
        for (var i = 0; i < 4; i++) await phone.Post($"/api/guest/{qr}/orders", Order(50, (tea, 1)));
        await Http.Refused(HttpStatusCode.Conflict, () => phone.Post($"/api/guest/{qr}/orders", Order(50, (tea, 1))));
    }

    [Fact]
    public async Task A_phone_reaches_only_its_own_orders()
    {
        var (tea, _) = await Menu();
        var (table, qr, phone, _) = await Playing();
        await phone.Post($"/api/guest/{qr}/orders", Order(50, (tea, 1)));
        var order = (await OrderAt(table)).Int("orderId");
        var stranger = club.CreateClient();
        await Http.Refused(HttpStatusCode.Forbidden, () => stranger.Post($"/api/guest/{qr}/orders/{order}/cancel"));
        await stranger.Post($"/api/guest/{qr}/orders", Named("Stranger", 50, (tea, 1))); // now it is a known phone
        await Http.Refused(HttpStatusCode.NotFound, () => stranger.Post($"/api/guest/{qr}/orders/{order}/cancel"));
        Assert.Equal(["Stranger"], (await Open()).Where(o => o.IsNull("sessionId") && o.GetProperty("guestName").GetString() == "Stranger").Select(_ => "Stranger"));
        Assert.Single(await Mine(stranger, qr));
        await Http.Refused(HttpStatusCode.Unauthorized, () => stranger.Post($"/api/orders/{order}/status", new { status = 4 }));
        await Http.Refused(HttpStatusCode.NotFound, () => stranger.Get("/api/guest/wrong-code/menu"));

        await phone.Post($"/api/guest/{qr}/orders/{order}/cancel");
        Assert.Equal(5, (await Mine(phone, qr))[0].Int("status"));
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/orders/{order}/status", new { status = 2 }));
    }

    [Fact]
    public async Task Orders_only_move_forward_and_cancelling_needs_a_reason()
    {
        var (tea, _) = await Menu();
        var (table, qr, phone, _) = await Playing();
        await phone.Post($"/api/guest/{qr}/orders", Order(50, (tea, 1)));
        var order = (await OrderAt(table)).Int("orderId");
        await club.Admin.Post($"/api/orders/{order}/status", new { status = 3 });
        foreach (var status in new[] { 0, 1, 2, 3, 5 })
            await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/orders/{order}/status", new { status }));
        await Http.Refused(HttpStatusCode.Conflict, () => phone.Post($"/api/guest/{qr}/orders/{order}/cancel")); // accepted: ask the staff
        await Http.Refused(HttpStatusCode.BadRequest, () => club.Admin.Post($"/api/orders/{order}/cancel", new { reason = " " }));
        await club.Admin.Post($"/api/orders/{order}/cancel", new { reason = "Out of gas" });
        Assert.Equal("Out of gas", (await Mine(phone, qr))[0].GetProperty("cancelReason").GetString());
    }

    [Fact]
    public async Task Staff_serve_but_do_not_set_prices()
    {
        var (tea, _) = await Menu();
        var staff = await club.LogInAs("Staff", "waiter");
        await staff.Get("/api/menu");
        await staff.Post($"/api/menu/items/{tea}/available", new { isAvailable = true });
        await staff.Post("/api/orders", Named("Hari", 50, (tea, 1)));
        await Http.Refused(HttpStatusCode.Forbidden, () => staff.Get("/api/config/menu"));
        await Http.Refused(HttpStatusCode.Forbidden, () => staff.Post("/api/config/menu/items", new { categoryId = 1, itemName = "x", sellingPrice = 1 }));
    }
}
