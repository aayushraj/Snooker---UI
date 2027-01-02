using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using SnookerClubApi.Services;

namespace SnookerClubApi.Tests;

public class MemberTests(Club club) : IClassFixture<Club>
{
    private static int _n;
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];

    private static string NewPhone() => $"98{Interlocked.Increment(ref _n):00000000}";

    private async Task<(int Id, string Phone)> Register(string name = "सीता Rai")
    {
        var phone = NewPhone();
        return ((await club.Admin.Post("/api/customers", new { fullName = name, mobile = phone })).GetInt32(), phone);
    }

    private async Task<int> Plan(decimal fee = 0, int type = 1, decimal value = 10, int scope = 1, bool kyc = false, int? days = 30) =>
        (await club.Admin.Post("/api/config/plans", new { planName = $"Plan {Interlocked.Increment(ref _n)}", membershipGroupId = 1, validityDays = days, fee, discountType = type, discountValue = value, discountScope = scope, requiresKyc = kyc })).GetInt32();

    private Task<JsonElement> Give(int customer, int plan) => club.Admin.Post($"/api/customers/{customer}/plan", new { planId = plan });
    private Task<JsonElement> Customer(int id) => club.Admin.Get($"/api/customers/{id}");

    private async Task<(int Id, string Phone)> WithPlan(int type = 1, decimal value = 10, int scope = 1)
    {
        var customer = await Register();
        await Give(customer.Id, await Plan(type: type, value: value, scope: scope));
        return customer;
    }

    private async Task<(int Table, int Session)> Playing()
    {
        var (table, _) = await club.NewTable();
        return (table, (await club.Admin.Post($"/api/tables/{table}/start", new { guestName = "Ram" })).Int("sessionId"));
    }

    private Task SetMember(int session, int? customer) => club.Admin.Post($"/api/sessions/{session}/member", new { customerId = customer });

    private async Task<JsonElement> Stop(int session) => await Invoice((await club.Admin.Post($"/api/sessions/{session}/stop", new { atRequestedTime = false })).Int("invoiceId"));
    private Task<JsonElement> Invoice(int id) => club.Admin.Get($"/api/invoices/{id}");

    private async Task<int> Item(decimal price, int itemType = 1, bool counted = false, int inStock = 0)
    {
        var category = (await club.Admin.Post("/api/config/menu/categories", new { categoryName = $"C{Interlocked.Increment(ref _n)}", itemType })).GetInt32();
        var item = (await club.Admin.Post("/api/config/menu/items", new { categoryId = category, itemName = $"Item {Interlocked.Increment(ref _n)}", sellingPrice = price, isStockTracked = counted, reorderLevel = 2 })).GetInt32();
        if (inStock > 0) await club.Admin.Post($"/api/stock/{item}/count", new { counted = inStock });
        return item;
    }

    private static object Order(int item, int quantity, decimal total, int? session = null) => new { sessionId = session, name = session is null ? "Hari" : null, total, items = new[] { new { itemId = item, quantity } } };
    private Task<int> InStock(int item) => club.Scalar<int>("SELECT ISNULL(SUM(Quantity), 0) FROM StockTransactions WHERE ItemId = @item", new { item });

    // Every discount on a bill has a source, and the parts add up.
    private async Task CheckSums(JsonElement invoice)
    {
        var id = invoice.Int("invoiceId");
        var lines = await club.Scalar<decimal>("SELECT SUM(DiscountAmount) FROM InvoiceLines WHERE InvoiceId = @id", new { id });
        var sources = await club.Scalar<decimal>("SELECT ISNULL(SUM(d.Amount), 0) FROM InvoiceDiscounts d JOIN InvoiceLines l ON l.InvoiceLineId = d.InvoiceLineId WHERE l.InvoiceId = @id AND d.Status = 1", new { id });
        Assert.Equal(invoice.Money("discountTotal"), lines);
        Assert.Equal(lines, sources);
        Assert.Equal(lines, invoice.GetProperty("discounts").EnumerateArray().Sum(d => d.Money("amount")));
        Assert.Equal(invoice.Money("subTotal") - lines + invoice.Money("taxAmount"), invoice.Money("totalAmount"));
    }

    [Fact]
    public void A_discount_is_divided_without_losing_a_paisa()
    {
        Assert.Equal([33.33m, 33.34m, 33.33m], Discounts.Spread([100, 100, 100], Discounts.Flat, 100));
        Assert.Equal([0m, 10m], Discounts.Spread([0, 10], Discounts.Flat, 50)); // never more than the line
        Assert.Equal([0m, 0m], Discounts.Spread([0, 0], Discounts.Flat, 50));
        for (var i = 0; i < 2000; i++)
        {
            var random = new Random(i);
            var lines = Enumerable.Range(0, random.Next(1, 8)).Select(_ => random.Next(0, 5000) / 100m).ToArray();
            var (type, value) = (random.Next(1, 3), random.Next(0, 10001) / 100m);
            var parts = Discounts.Spread(lines, type, value);
            Assert.Equal(Discounts.Amount(lines.Sum(), type, value), parts.Sum());
            Assert.All(parts.Zip(lines), p => Assert.InRange(p.First, 0, p.Second));
        }
    }

    [Fact]
    public async Task The_plan_takes_its_discount_off_the_table_and_not_the_food()
    {
        var (customer, _) = await WithPlan();
        var (table, session) = await Playing();
        var tea = await Item(50);
        await club.Admin.Post("/api/orders", Order(tea, 2, 100, session));
        await SetMember(session, customer);
        var now = (await club.BoardTable(table)).GetProperty("session");
        Assert.Equal(("सीता Rai", customer, 15m), (now.GetProperty("guestName").GetString(), now.GetProperty("member").Int("customerId"), now.Money("estimatedDiscount")));

        var invoice = await Stop(session); // the minimum is 150
        Assert.Equal((250m, 15m, 235m), (invoice.Money("subTotal"), invoice.Money("discountTotal"), invoice.Money("totalAmount")));
        Assert.Equal("सीता Rai", invoice.GetProperty("customerName").GetString());
        Assert.Contains("10%", invoice.GetProperty("discounts")[0].GetProperty("label").GetString());
        await CheckSums(invoice);
        Assert.Equal((1, 1), ((await Customer(customer)).Int("games"), (await Customer(customer)).GetProperty("bills").GetArrayLength()));
    }

    [Theory]
    [InlineData(1, 30)] // 20% of the table, 150
    [InlineData(2, 50)] // and of the food, 100
    [InlineData(3, 130)] // and of the goods, 400
    public async Task A_plan_covers_only_what_it_is_for(int scope, decimal discount)
    {
        var (customer, _) = await WithPlan(value: 20, scope: scope);
        var (table, session) = await Playing();
        await SetMember(session, customer);
        await club.Admin.Post("/api/orders", Order(await Item(100), 1, 100, session));
        await club.Admin.Post("/api/orders", Order(await Item(400, itemType: 2), 1, 400, session));
        Assert.Equal(discount, (await club.BoardTable(table)).GetProperty("session").Money("estimatedDiscount"));
        var invoice = await Stop(session);
        Assert.Equal(discount, invoice.Money("discountTotal"));
        await CheckSums(invoice);
    }

    [Fact]
    public async Task A_bill_is_worked_out_again_until_something_is_paid()
    {
        var (customer, _) = await WithPlan();
        var (_, session) = await Playing();
        var id = (await Stop(session)).Int("invoiceId");
        await club.Sql("UPDATE Invoices SET TaxRate = 13 WHERE InvoiceId = @id", new { id });

        await club.Admin.Post($"/api/invoices/{id}/member", new { customerId = customer });
        var invoice = await Invoice(id);
        Assert.Equal((15m, 17.55m, 152.55m), (invoice.Money("discountTotal"), invoice.Money("taxAmount"), invoice.Money("totalAmount"))); // tax after the discount

        await Http.Refused(HttpStatusCode.BadRequest, () => club.Admin.Post($"/api/invoices/{id}/discount", new { type = 2, value = 35 })); // no reason
        await Http.Refused(HttpStatusCode.BadRequest, () => club.Admin.Post($"/api/invoices/{id}/discount", new { type = 1, value = 101, reason = "x" }));
        await club.Admin.Post($"/api/invoices/{id}/discount", new { type = 2, value = 35, reason = "Power cut" });
        invoice = await Invoice(id);
        Assert.Equal((50m, 13m, 113m), (invoice.Money("discountTotal"), invoice.Money("taxAmount"), invoice.Money("totalAmount")));
        Assert.Equal("Power cut", invoice.GetProperty("extraDiscount").GetProperty("reason").GetString());
        Assert.DoesNotContain("Power cut", invoice.GetProperty("discounts").GetRawText());
        await CheckSums(invoice);

        await club.Admin.Post($"/api/invoices/{id}/member", new { customerId = (int?)null });
        Assert.Equal(35m, (await Invoice(id)).Money("discountTotal")); // only the extra one is left
        await club.Admin.Post($"/api/invoices/{id}/discount", new { type = 1, value = 0 });
        Assert.Equal(0m, (await Invoice(id)).Money("discountTotal"));

        await club.Admin.Post($"/api/invoices/{id}/payments", new { method = 1, amount = 10 });
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/invoices/{id}/discount", new { type = 1, value = 5, reason = "x" }));
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/invoices/{id}/member", new { customerId = customer }));
    }

    [Fact]
    public async Task A_discount_larger_than_the_bill_makes_it_free_and_settled()
    {
        var (customer, _) = await WithPlan(type: 2, value: 5000);
        var (_, session) = await Playing();
        await SetMember(session, customer);
        var invoice = await Stop(session);
        Assert.Equal((150m, 0m, 3), (invoice.Money("discountTotal"), invoice.Money("totalAmount"), invoice.Int("status")));
    }

    [Fact]
    public async Task A_plan_counts_when_its_fee_is_paid_and_until_it_ends()
    {
        var (customer, _) = await Register();
        var plan = await Plan(fee: 1000);
        var bill = (await Give(customer, plan)).Int("invoiceId");
        Assert.True((await Customer(customer)).GetProperty("member").IsNull("planName")); // not paid yet
        await Http.Refused(HttpStatusCode.Conflict, () => Give(customer, plan));
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/invoices/{bill}/discount", new { type = 1, value = 50, reason = "x" }));
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/invoices/{bill}/member", new { customerId = (int?)null }));
        var invoice = await Invoice(bill);
        Assert.Equal((1000m, 0m), (invoice.Money("totalAmount"), invoice.Money("discountTotal")));
        await club.Admin.Post($"/api/invoices/{bill}/payments", new { method = 1, amount = 1000 });
        Assert.False((await Customer(customer)).GetProperty("member").IsNull("planName"));

        // Renewed early: the days that are left are kept.
        var first = (await Customer(customer)).GetProperty("memberships")[0].GetProperty("endDate").GetDateTime();
        var second = (await Give(customer, plan)).Int("invoiceId");
        var renewed = (await Customer(customer)).GetProperty("memberships");
        Assert.Equal(first.AddDays(30), renewed[0].GetProperty("endDate").GetDateTime());
        // Never paid: that plan goes, and the one before it counts again.
        await club.Admin.Post($"/api/customers/{customer}/plan/end", new { reason = "Changed their mind" });
        Assert.Equal(4, (await Invoice(second)).Int("status"));
        Assert.Equal(0m, (await Invoice(second)).Money("due"));
        Assert.False((await Customer(customer)).GetProperty("member").IsNull("planName"));

        await club.Sql("UPDATE CustomerMemberships SET StartDate = DATEADD(DAY, -40, StartDate), EndDate = DATEADD(DAY, -40, EndDate) WHERE CustomerId = @customer", new { customer });
        Assert.True((await Customer(customer)).GetProperty("member").IsNull("planName"));
        Assert.Equal(2, (await Customer(customer)).GetProperty("memberships")[1].Int("status"));
        await Give(customer, plan); // and a new one starts today
    }

    [Fact]
    public async Task A_plan_with_an_identity_check_needs_an_approved_identity()
    {
        var (customer, _) = await Register();
        var plan = await Plan(kyc: true);
        var path = $"/api/customers/{customer}";
        await Http.Refused(HttpStatusCode.Conflict, () => Give(customer, plan));
        await Http.Refused(HttpStatusCode.BadRequest, () => club.Admin.Post($"{path}/submit")); // things are missing

        var mobile = NewPhone();
        object Details(string name) => new { fullName = name, mobile, dateOfBirth = "1995-04-13", currentAddress = new { district = "काठमाडौं", municipality = "Kathmandu", wardNo = 4 } };
        await club.Admin.Put(path, Details("Sita"));
        var number = $"12-{NewPhone()}";
        var document = (await club.Admin.Post($"{path}/documents", new { documentType = 1, documentNumber = number })).GetInt32();
        await Http.Refused(HttpStatusCode.BadRequest, () => club.Admin.Post($"{path}/submit")); // no picture
        await Http.Refused(HttpStatusCode.BadRequest, () => Upload(club.Admin, path, document, "<script>alert(1)</script>"u8.ToArray()));
        await Http.Refused(HttpStatusCode.BadRequest, () => Upload(club.Admin, path, document, [.. Jpeg, .. new byte[MemberService.MaxFileBytes]]));
        var file = (await Upload(club.Admin, path, document, Jpeg)).GetInt32();
        await club.Admin.Post($"{path}/submit");
        Assert.Contains((await club.Admin.Get("/api/customers?toCheck=true")).EnumerateArray(), c => c.Int("customerId") == customer);

        // Front desk staff register people, but do not see the document or decide.
        var staff = await club.LogInAs("Staff", $"desk{NewPhone()}");
        var seen = await staff.Get(path);
        Assert.DoesNotContain(number, seen.GetRawText());
        Assert.Equal(0, seen.GetProperty("documents")[0].GetProperty("files").GetArrayLength());
        await Http.Refused(HttpStatusCode.Forbidden, () => staff.Get($"/api/customers/files/{file}"));
        await Http.Refused(HttpStatusCode.Forbidden, () => staff.Post($"{path}/decide", new { approve = true }));
        await Http.Refused(HttpStatusCode.Forbidden, () => staff.Delete(path));
        Assert.Equal(HttpStatusCode.Unauthorized, (await club.CreateClient().GetAsync($"/api/customers/files/{file}")).StatusCode);
        var picture = await club.Admin.GetAsync($"/api/customers/files/{file}");
        Assert.Equal(("image/jpeg", Jpeg.Length), (picture.Content.Headers.ContentType!.MediaType, (await picture.Content.ReadAsByteArrayAsync()).Length));

        await Http.Refused(HttpStatusCode.BadRequest, () => club.Admin.Post($"{path}/decide", new { approve = false }));
        await club.Admin.Post($"{path}/decide", new { approve = true });
        await Give(customer, plan);
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"{path}/decide", new { approve = true }));

        await club.Admin.Put(path, Details("Gita")); // another name: to be looked at again
        Assert.Equal(2, (await Customer(customer)).Int("kycStatus"));
        await club.Admin.Post($"{path}/decide", new { approve = false, reason = "Not the same person" });
        Assert.True((await Customer(customer)).GetProperty("member").IsNull("planName"));

        // The same document cannot belong to two people.
        var (other, _) = await Register();
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/customers/{other}/documents", new { documentType = 1, documentNumber = number }));
        await Http.Refused(HttpStatusCode.NotFound, () => Upload(club.Admin, $"/api/customers/{other}", document, Jpeg));

        // Removed: everything personal is gone.
        await club.Admin.Delete(path);
        Assert.Equal(0, await club.Scalar<int>("SELECT COUNT(*) FROM DocumentFiles WHERE DocumentFileId = @file", new { file }));
        Assert.Equal(0, await club.Scalar<int>("SELECT COUNT(*) FROM AuditTrail WHERE CHARINDEX(@number, ChangesJson) > 0 OR CHARINDEX(@mobile, ChangesJson) > 0", new { number, mobile }));
        await Http.Refused(HttpStatusCode.NotFound, () => club.Admin.Get(path));
    }

    private static async Task<JsonElement> Upload(HttpClient client, string path, int document, byte[] content)
    {
        var response = await client.PostAsync($"{path}/documents/{document}/files", new ByteArrayContent(content));
        if (!response.IsSuccessStatusCode) throw new HttpRequestException(await response.Content.ReadAsStringAsync(), null, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task A_phone_number_belongs_to_one_customer_and_is_found_however_it_is_typed()
    {
        var (customer, phone) = await Register("Hari Thapa");
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post("/api/customers", new { fullName = "Other", mobile = $"{phone[..4]}-{phone[4..]}" }));
        await Http.Refused(HttpStatusCode.BadRequest, () => club.Admin.Post("/api/customers", new { fullName = "Other", mobile = "12ab" }));
        await Http.Refused(HttpStatusCode.BadRequest, () => club.Admin.Post("/api/customers", new { mobile = NewPhone() }));
        var found = (await club.Admin.Get($"/api/customers?q={phone[..4]}%20{phone[4..]}")).EnumerateArray().Single();
        Assert.Equal(customer, found.Int("customerId"));
        Assert.Equal(0, (await club.Admin.Get("/api/customers?q=%25")).GetArrayLength()); // % is not a wildcard
        Assert.DoesNotContain((await club.Admin.Get("/api/customers")).EnumerateArray(), c => c.GetProperty("customerCode").GetString() == "WALKIN");
        await Http.Refused(HttpStatusCode.NotFound, () => club.Admin.Get("/api/customers/1")); // the shared walk-in customer
    }

    [Fact]
    public async Task A_phone_can_say_it_is_a_member_but_learns_nothing_until_the_staff_agree()
    {
        var (customer, number) = await WithPlan();
        var (table, qr) = await club.NewTable();
        var phone = club.CreateClient();
        await Http.Refused(HttpStatusCode.Forbidden, () => phone.Post($"/api/guest/{qr}/member", new { number }));
        await phone.Post($"/api/guest/{qr}/request", new { name = "S" });
        await Http.Refused(HttpStatusCode.Conflict, () => phone.Post($"/api/guest/{qr}/member", new { number })); // not playing yet
        var session = (await club.Admin.Post($"/api/requests/{(await club.BoardTable(table)).GetProperty("requests")[0].Int("requestId")}/approve")).Int("sessionId");

        async Task<JsonElement> Mine() => (await phone.Get($"/api/guest/{qr}")).GetProperty("session");
        foreach (var guess in new[] { "0000000000", number }) // the answer is the same for a number that exists
        {
            await phone.Post($"/api/guest/{qr}/member", new { number = guess });
            var seen = await Mine();
            Assert.True(seen.IsNull("member") && seen.GetProperty("claimedMember").GetBoolean() && seen.Money("estimatedDiscount") == 0);
        }
        Assert.Equal(number, (await club.BoardTable(table)).GetProperty("session").GetProperty("memberClaim").GetString());
        await SetMember(session, customer);
        var mine = await Mine();
        Assert.Equal(("सीता Rai", 15m), (mine.GetProperty("member").GetProperty("fullName").GetString(), mine.Money("estimatedDiscount")));
        Assert.DoesNotContain(number, mine.GetRawText());
        await Http.Refused(HttpStatusCode.Conflict, () => phone.Post($"/api/guest/{qr}/member", new { number = "9811111111" }));

        // One member, one game.
        var (_, other) = await Playing();
        await Http.Refused(HttpStatusCode.Conflict, () => SetMember(other, customer));
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Delete($"/api/customers/{customer}"));
        await SetMember(session, null);
        await SetMember(other, customer);
        var invoice = (await phone.Get($"/api/guest/{qr}")).GetProperty("session");
        Assert.True(invoice.IsNull("member") && invoice.IsNull("guestName"));
    }

    [Fact]
    public async Task A_reservation_for_a_member_starts_their_game_with_the_discount()
    {
        var (customer, mobile) = await WithPlan();
        var (table, _) = await club.NewTable();
        var start = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow.AddMinutes(20), TimeZoneInfo.FindSystemTimeZoneById("Asia/Kathmandu")).ToString("yyyy-MM-dd'T'HH:mm");
        await Http.Refused(HttpStatusCode.NotFound, () => club.Admin.Post("/api/reservations", new { tableId = table, start, minutes = 60, guestName = "S", mobile, customerId = 1 }));
        var id = (await club.Admin.Post("/api/reservations", new { tableId = table, start, minutes = 60, guestName = "Sita", mobile, customerId = customer })).GetInt32();
        var saved = (await club.Admin.Get("/api/reservations")).EnumerateArray().Single(r => r.Int("reservationId") == id);
        Assert.Equal(customer, saved.GetProperty("member").Int("customerId"));
        await club.Admin.Post($"/api/reservations/{id}/start");
        Assert.Equal(customer, (await club.BoardTable(table)).GetProperty("session").GetProperty("member").Int("customerId"));
    }

    [Fact]
    public async Task Stock_goes_down_with_an_order_and_comes_back_when_it_is_cancelled()
    {
        var water = await Item(40, counted: true);
        var category = (await club.Admin.Get("/api/menu")).EnumerateArray().Single(c => c.GetProperty("items").EnumerateArray().Any(i => i.Int("itemId") == water));
        Assert.False(category.GetProperty("items")[0].GetProperty("isAvailable").GetBoolean()); // nothing there yet
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post("/api/orders", Order(water, 1, 40)));
        await club.Admin.Post("/api/stock/purchases", new { supplier = "पानी Traders", lines = new[] { new { itemId = water, quantity = 5, unitCost = 22.5m } } });

        await club.Admin.Post("/api/orders", Order(water, 3, 120));
        var order = await club.Scalar<int>("SELECT MAX(OrderId) FROM OrderItems WHERE ItemId = @water", new { water });
        Assert.Equal(2, await InStock(water));
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post("/api/orders", Order(water, 3, 120)));
        await club.Admin.Post($"/api/orders/{order}/cancel", new { reason = "x" });
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post($"/api/orders/{order}/cancel", new { reason = "x" }));
        Assert.Equal(5, await InStock(water));

        // Two people cannot both get the last ones.
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ => (await club.Admin.PostAsJsonAsync("/api/orders", Order(water, 2, 80))).StatusCode));
        Assert.Equal(2, results.Count(s => s == HttpStatusCode.OK));
        Assert.Equal(1, await InStock(water));

        await Http.Refused(HttpStatusCode.BadRequest, () => club.Admin.Post($"/api/stock/{water}/loss", new { quantity = 2, reason = "Broken" }));
        await club.Admin.Post($"/api/stock/{water}/loss", new { quantity = 1, reason = "Broken" });
        await club.Admin.Post($"/api/stock/{water}/count", new { counted = 1, notes = "Behind the fridge" });
        var overview = await club.Admin.Get("/api/stock");
        var item = overview.GetProperty("items").EnumerateArray().Single(i => i.Int("itemId") == water);
        Assert.Equal((1, 22.5m, true), (item.Int("inStock"), item.Money("lastCost"), item.GetProperty("isLow").GetBoolean()));
        Assert.Contains(overview.GetProperty("purchases").EnumerateArray(), p => p.Money("totalAmount") == 112.5m);
        Assert.Equal(7, (await club.Admin.Get($"/api/stock/{water}/history")).GetArrayLength()); // bought, sold, back, sold twice, lost, counted
    }

    [Fact]
    public async Task Goods_are_sold_at_the_counter_and_the_clubs_own_things_are_not_sold()
    {
        var cue = await Item(2500, itemType: 2, counted: true, inStock: 2);
        var chair = await Item(0, itemType: 3);
        await club.Admin.Post($"/api/stock/{chair}/count", new { counted = 12 });
        var (table, qr) = await club.NewTable();
        var phone = club.CreateClient();
        var menu = (await phone.Get($"/api/guest/{qr}/menu")).GetRawText();
        Assert.DoesNotContain($"\"itemId\":{cue},", menu);
        Assert.DoesNotContain("inStock", menu);
        Assert.DoesNotContain($"\"itemId\":{chair},", (await club.Admin.Get("/api/menu")).GetRawText());
        await Http.Refused(HttpStatusCode.Conflict, () => phone.Post($"/api/guest/{qr}/orders", Order(cue, 1, 2500)));
        await Http.Refused(HttpStatusCode.Conflict, () => club.Admin.Post("/api/orders", Order(chair, 1, 0)));

        var session = (await club.Admin.Post($"/api/tables/{table}/start", new { })).Int("sessionId");
        await club.Admin.Post("/api/orders", Order(cue, 1, 2500, session));
        var invoice = await Stop(session);
        Assert.Equal(2650m, invoice.Money("totalAmount"));
        Assert.Equal(3, await club.Scalar<int>("SELECT MAX(LineType) FROM InvoiceLines WHERE InvoiceId = @id", new { id = invoice.Int("invoiceId") }));
        Assert.Equal(1, await InStock(cue));
    }

    [Fact]
    public async Task Staff_register_members_but_do_not_change_plans_stock_or_prices()
    {
        var staff = await club.LogInAs("Staff", $"till{NewPhone()}");
        var customer = (await staff.Post("/api/customers", new { fullName = "Maya", mobile = NewPhone() })).GetInt32();
        await staff.Post($"/api/customers/{customer}/plan", new { planId = await Plan() });
        var (_, session) = await Playing();
        var bill = (await Stop(session)).Int("invoiceId");
        foreach (var call in new Func<Task>[]
        {
            () => staff.Post($"/api/invoices/{bill}/discount", new { type = 1, value = 100, reason = "Friend" }),
            () => staff.Get("/api/config/plans"), () => staff.Get("/api/stock"), () => staff.Post("/api/stock/purchases", new { }),
        }) await Http.Refused(HttpStatusCode.Forbidden, call);
        foreach (var path in new[] { "/api/customers", "/api/customers/plans", "/api/stock", "/api/config/plans" })
            await Http.Refused(HttpStatusCode.Unauthorized, () => club.CreateClient().Get(path));
    }
}
