using SnookerClubApi.Auth;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;
using SnookerClubApi.Realtime;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services;

public record OrderLineInput(int ItemId, int Quantity);

/// <param name="Total">What the person saw. The order is refused if prices have changed since.</param>
/// <param name="Key">Made by the device, so that sending the same order again does not repeat it.</param>
public record PlaceOrder(OrderLineInput[]? Items, decimal Total, string? Note, string? Name, Guid? Key);

/// <summary>Food and drink orders, from a game or from someone who is not playing.</summary>
public class OrderService(
    Db db, OrderRepository orders, MenuRepository menu, StockRepository stock, SessionRepository sessions, SettingRepository settings,
    BillingService billing, AuditRepository audit, Notifier notifier, TimeProvider time)
{
    public static readonly TimeSpan ShowFor = TimeSpan.FromHours(6);
    private const int MaxLines = 30, MaxQuantity = 50, MaxUnansweredPerPhone = 5, MaxUnansweredPerTable = 15, SystemUser = 1;

    /// <summary>The total of what the staff accepted.</summary>
    public static decimal Agreed(IEnumerable<Order> orders) => orders.Where(IsAgreed).Sum(o => o.Total);

    public static bool IsAgreed(Order o) => o.Status is not (OrderStatus.New or OrderStatus.Cancelled);

    private static object Lines(Order o) => o.Lines.Select(l => new { l.ItemName, l.Quantity, l.UnitPrice, l.Total });

    public static object ForStaff(Order o) => new
    {
        o.OrderId, o.OrderNumber, o.Status, o.CreatedDate, o.SessionId, o.TableLabel, o.GuestName, o.Notes, o.Total, Billed = o.InvoiceId is not null,
        Lines = Lines(o),
    };

    public static object ForGuest(Order o) => new
    {
        o.OrderId, o.OrderNumber, o.Status, o.CreatedDate, o.Notes, o.Total, o.CancelReason, Billed = o.InvoiceId is not null,
        Paid = o.InvoiceStatus == InvoiceStatus.Paid, Lines = Lines(o),
    };

    public async Task FromPhone(int tableId, int deviceId, PlaceOrder input)
    {
        await db.InTransaction(async () =>
        {
            if (await AlreadySent(input)) return;
            var waiting = await orders.Unanswered(deviceId, tableId);
            if (waiting.Device >= MaxUnansweredPerPhone || waiting.Table >= MaxUnansweredPerTable)
                throw AppException.Conflict("Please wait until the staff have answered the earlier orders.");
            var latest = await sessions.LatestOfDevice(deviceId, time.Now());
            // Locked, so the order cannot arrive while the bill is being made.
            var session = latest is null ? null : await sessions.Lock(latest.SessionId);
            var playing = session is { Status: SessionStatus.Running };
            await Create(new Order
            {
                SessionId = playing ? session!.SessionId : null, TableId = playing ? session!.TableId : tableId, GuestDeviceId = deviceId,
                // Somebody who is not playing can sit anywhere, so the staff need a name to call.
                GuestName = playing ? session!.GuestName : Text.Required(input.Name, "Your name", 100), Status = OrderStatus.New,
            }, input, SystemUser);
        });
        await notifier.Changed();
    }

    /// <param name="sessionId">The game it belongs to, or null for someone at the counter.</param>
    public async Task FromStaff(int? sessionId, PlaceOrder input, CurrentUser me)
    {
        await db.InTransaction(async () =>
        {
            if (await AlreadySent(input)) return;
            var order = new Order { Status = OrderStatus.Preparing };
            if (sessionId is { } id)
            {
                var session = await sessions.Lock(id) ?? throw AppException.NotFound("Session not found.");
                if (session.Status != SessionStatus.Running) throw AppException.Conflict("This game has already ended.");
                (order.SessionId, order.TableId, order.GuestName) = (id, session.TableId, session.GuestName);
            }
            else order.GuestName = Text.Required(input.Name, "Name", 100);
            await Create(order, input, me.UserId);
        });
        await notifier.Changed();
    }

    private async Task<bool> AlreadySent(PlaceOrder input) => input.Key is { } key && await orders.FindByKey(key) is not null;

    private async Task Create(Order order, PlaceOrder input, int by)
    {
        var wanted = (input.Items ?? []).GroupBy(i => i.ItemId).ToDictionary(g => g.Key, g => g.Sum(i => (long)i.Quantity));
        if (wanted.Count == 0) throw AppException.Invalid("Choose something first.");
        if (wanted.Count > MaxLines || wanted.Values.Any(q => q is < 1 or > MaxQuantity) || input.Items!.Any(i => i.Quantity < 1))
            throw AppException.Invalid($"Order between 1 and {MaxQuantity} of each item.");
        order.Notes = Text.Optional(input.Note, "Note", 200);

        var items = (await menu.Items()).ToDictionary(i => i.ItemId);
        foreach (var id in wanted.Keys)
        {
            if (!items.TryGetValue(id, out var item) || (by == SystemUser && item.ItemType != ItemType.Food)) throw AppException.Conflict("Something you chose is not on the menu any more. Please check your order.");
            if (!item.IsAvailable) throw AppException.Conflict($"{item.ItemName} is sold out.");
        }
        if (wanted.Sum(w => w.Value * items[w.Key].SellingPrice) != input.Total) throw AppException.Conflict("A price has changed. Please check your order and send it again.");

        // Taken from the stock now and not when it is served, so that two people cannot order the last one.
        var counted = await stock.Lock(wanted.Keys);
        foreach (var (id, item) in counted)
            if (item.InStock < wanted[id])
                throw AppException.Conflict(item.InStock <= 0 ? $"{item.ItemName} is sold out." : $"Only {item.InStock} of {item.ItemName} left.");

        var number = await settings.NextNumber("ORDER");
        var orderId = await orders.Create(number, order, input.Key, by);
        foreach (var (id, quantity) in wanted)
        {
            var line = await orders.AddLine(orderId, id, (int)quantity, items[id].SellingPrice, by);
            if (counted.ContainsKey(id)) await stock.Move(id, StockMoveType.Sale, -(int)quantity, null, by, orderItemId: line);
        }
        if (by != SystemUser) await audit.Write("Orders", orderId, AuditAction.Insert, new { number, input.Total }, by);
    }

    /// <summary>Moves an order forward: preparing, ready, served. Steps may be skipped, not taken back.</summary>
    public async Task SetStatus(int orderId, int status, CurrentUser me)
    {
        await db.InTransaction(async () =>
        {
            var order = await Lock(orderId);
            if (status is < OrderStatus.Preparing or > OrderStatus.Served || status <= order.Status) throw AppException.Conflict("This order has already moved on.");
            await orders.SetStatus(orderId, status, null, me.UserId);
            await audit.Write("Orders", orderId, AuditAction.Update, new { from = order.Status, to = status }, me.UserId);
        });
        await notifier.Changed();
    }

    public async Task Cancel(int orderId, string? reason, CurrentUser me)
    {
        reason = Text.Required(reason, "Reason", 300);
        await db.InTransaction(async () =>
        {
            var order = await Lock(orderId);
            if (order.InvoiceId is not null) throw AppException.Conflict("This order is already on a bill.");
            await orders.SetStatus(orderId, OrderStatus.Cancelled, reason, me.UserId);
            await stock.ReturnOrder(orderId, me.UserId);
            await audit.Write("Orders", orderId, AuditAction.Update, new { cancelled = reason, order.Total }, me.UserId);
        });
        await notifier.Changed();
    }

    /// <summary>A customer may take back an order until the staff accept it.</summary>
    public async Task CancelFromPhone(int orderId, int deviceId)
    {
        await db.InTransaction(async () =>
        {
            var order = await orders.Lock(orderId);
            if (order is null || order.GuestDeviceId != deviceId) throw AppException.NotFound("Order not found.");
            if (order.Status != OrderStatus.New) throw AppException.Conflict("The staff have already answered this order.");
            await orders.SetStatus(orderId, OrderStatus.Cancelled, "Cancelled by the customer");
            await stock.ReturnOrder(orderId);
        });
        await notifier.Changed();
    }

    /// <summary>Makes the bill for someone who is not playing, with everything they ordered.</summary>
    public async Task<int> Bill(int orderId, CurrentUser me)
    {
        var invoiceId = await db.InTransaction(async () =>
        {
            var order = await Lock(orderId);
            if (order.SessionId is not null) throw AppException.Conflict("This order goes on the bill of the game.");
            if (order.InvoiceId is not null) throw AppException.Conflict("This order is already on a bill.");
            var together = await orders.LockSameCustomer(order);
            if (together.Any(o => o.Status == OrderStatus.New)) throw AppException.Conflict("This customer has a new order. Accept or cancel it first.");
            return await billing.Create(order.CustomerId, [], together, time.Now(), me.UserId);
        });
        await notifier.Changed();
        return invoiceId;
    }

    private async Task<Order> Lock(int orderId)
    {
        var order = await orders.Lock(orderId) ?? throw AppException.NotFound("Order not found.");
        return order.Status != OrderStatus.Cancelled ? order : throw AppException.Conflict("This order was cancelled.");
    }
}
