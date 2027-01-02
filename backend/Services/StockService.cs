using SnookerClubApi.Auth;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Realtime;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services;

public record PurchaseLineInput(int ItemId, int Quantity, decimal UnitCost);
public record SavePurchase(string? Supplier, string? Notes, PurchaseLineInput[]? Lines);

/// <summary>Goods that arrive, are counted, or get lost. Sales are taken off by the orders.</summary>
public class StockService(Db db, StockRepository stock, SettingRepository settings, AuditRepository audit, Notifier notifier, TimeProvider time)
{
    private const int Most = 100_000;

    public async Task<object> Overview() => new
    {
        Items = await stock.List(), Suppliers = await stock.Suppliers(),
        Purchases = (await stock.Purchases()).GroupBy(l => l.PurchaseOrderId).Select(g => new
        {
            PurchaseOrderId = g.Key, g.First().PurchaseOrderNumber, g.First().OrderDate, g.First().SupplierName, g.First().Notes, g.First().TotalAmount,
            Lines = g.Select(l => new { l.ItemName, l.Quantity, l.UnitCost }),
        }),
    };

    public async Task Receive(SavePurchase input, CurrentUser me)
    {
        var supplier = Text.Required(input.Supplier, "Supplier", 100);
        var notes = Text.Optional(input.Notes, "Note", 500);
        var lines = input.Lines ?? [];
        if (lines.Length is 0 or > 50) throw AppException.Invalid("Enter what arrived.");
        if (lines.Any(l => l.Quantity is < 1 or > Most)) throw AppException.Invalid("Enter how many arrived.");
        if (lines.Any(l => l.UnitCost is < 0 or > 10_000_000 || l.UnitCost != ChargeCalculator.Money(l.UnitCost))) throw AppException.Invalid("Enter a valid price.");
        var total = lines.Sum(l => l.Quantity * l.UnitCost);
        if (total > 1_000_000_000) throw AppException.Invalid("This total is too high. Check the numbers and prices.");
        await db.InTransaction(async () =>
        {
            var items = await stock.Lock(lines.Select(l => l.ItemId).Distinct());
            if (lines.Any(l => !items.ContainsKey(l.ItemId))) throw AppException.Conflict("The stock of one of these items is not counted.");
            var number = await settings.NextNumber("PURCHASE");
            var id = await stock.CreatePurchase(number, await stock.SupplierId(supplier, me.UserId), time.Now(), total, notes, me.UserId);
            foreach (var l in lines)
                await stock.Move(l.ItemId, StockMoveType.Purchase, l.Quantity, null, me.UserId, purchaseItemId: await stock.AddPurchaseLine(id, l.ItemId, l.Quantity, l.UnitCost, me.UserId), cost: l.UnitCost);
            await audit.Write("PurchaseOrders", id, AuditAction.Insert, new { number, supplier, lines }, me.UserId);
        });
        await notifier.Changed();
    }

    /// <summary>Somebody counted the shelf; the difference is corrected.</summary>
    public Task Count(int itemId, int counted, string? notes, CurrentUser me)
    {
        if (counted is < 0 or > Most) throw AppException.Invalid("Enter how many there are.");
        notes = Text.Optional(notes, "Note", 300);
        return Change(itemId, item => (StockMoveType.Adjustment, counted - item.InStock, notes ?? "Counted"), me);
    }

    public Task Loss(int itemId, int quantity, string? reason, CurrentUser me)
    {
        reason = Text.Required(reason, "Reason", 300);
        return Change(itemId, item => quantity < 1 || quantity > item.InStock
            ? throw AppException.Invalid($"There are {item.InStock} in stock.")
            : (StockMoveType.Damage, -quantity, reason), me);
    }

    private async Task Change(int itemId, Func<StockItem, (int Type, int Quantity, string Notes)> change, CurrentUser me)
    {
        await db.InTransaction(async () =>
        {
            var item = (await stock.Lock([itemId])).GetValueOrDefault(itemId) ?? throw AppException.NotFound("The stock of this item is not counted.");
            var (type, quantity, notes) = change(item);
            if (quantity != 0) await stock.Move(itemId, type, quantity, notes, me.UserId);
        });
        await notifier.Changed();
    }
}
