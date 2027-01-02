using SnookerClubApi.Infrastructure;

namespace SnookerClubApi.Repositories;

public class StockItem
{
    public int ItemId { get; set; }
    public string ItemName { get; set; } = "";
    public string CategoryName { get; set; } = "";
    public int ItemType { get; set; }
    public int InStock { get; set; }
    public int ReorderLevel { get; set; }
    public decimal? LastCost { get; set; }
    public bool IsLow => InStock <= ReorderLevel;
}

public class StockMove
{
    public int TransactionType { get; set; }
    public int Quantity { get; set; }
    public decimal? UnitCost { get; set; }
    public string? Notes { get; set; }
    public string? Reference { get; set; }
    public string UserName { get; set; } = "";
    public DateTime CreatedDate { get; set; }
}

public class PurchaseLine
{
    public int PurchaseOrderId { get; set; }
    public string PurchaseOrderNumber { get; set; } = "";
    public DateTime OrderDate { get; set; }
    public string SupplierName { get; set; } = "";
    public string? Notes { get; set; }
    public decimal TotalAmount { get; set; }
    public string ItemName { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitCost { get; set; }
}

public static class StockMoveType { public const int Purchase = 1, Sale = 2, Adjustment = 3, Damage = 4, Return = 5; }

/// <summary>What is in stock is the sum of all moves. Moves are only added, never changed.</summary>
public class StockRepository(Db db)
{
    private const int SystemUser = 1;

    private const string Select = """
        SELECT i.ItemId, i.ItemName, c.CategoryName, CAST(c.ItemType AS INT) AS ItemType, CAST(i.ReorderLevel AS INT) AS ReorderLevel,
               CAST(ISNULL((SELECT SUM(Quantity) FROM StockTransactions WHERE ItemId = i.ItemId AND Status <> 0), 0) AS INT) AS InStock,
               (SELECT TOP 1 UnitCost FROM StockTransactions WHERE ItemId = i.ItemId AND TransactionType = 1 ORDER BY StockTransactionId DESC) AS LastCost
        FROM Items i JOIN ItemCategories c ON c.CategoryId = i.CategoryId WHERE i.Status <> 0 AND i.IsStockTracked = 1
        """;

    public Task<List<StockItem>> List() => db.Query<StockItem>($"{Select} ORDER BY c.ItemType, c.CategoryName, i.ItemName");

    /// <summary>The counted items among these, locked until the transaction ends, so the last one cannot be sold twice.</summary>
    public async Task<Dictionary<int, StockItem>> Lock(IEnumerable<int> itemIds)
    {
        var ids = itemIds.Order().ToArray();
        foreach (var id in ids) await db.First<int?>("SELECT ItemId FROM Items WITH (UPDLOCK) WHERE ItemId = @id", new { id }); // always in the same order
        return (await db.Query<StockItem>($"{Select} AND i.ItemId IN @ids", new { ids })).ToDictionary(i => i.ItemId);
    }

    public Task Move(int itemId, int type, int quantity, string? notes, int by = SystemUser, int? orderItemId = null, int? purchaseItemId = null, decimal? cost = null) => db.Execute("""
        INSERT INTO StockTransactions (ItemId, TransactionType, Quantity, UnitCost, PurchaseOrderItemId, OrderItemId, Notes, CreatedBy, ModifiedBy)
        VALUES (@itemId, @type, @quantity, @cost, @purchaseItemId, @orderItemId, @notes, @by, @by)
        """, new { itemId, type, quantity, notes, by, orderItemId, purchaseItemId, cost });

    /// <summary>Puts back exactly what a cancelled order took.</summary>
    public Task ReturnOrder(int orderId, int by = SystemUser) => db.Execute("""
        INSERT INTO StockTransactions (ItemId, TransactionType, Quantity, OrderItemId, CreatedBy, ModifiedBy)
        SELECT t.ItemId, 5, -SUM(t.Quantity), t.OrderItemId, @by, @by FROM StockTransactions t JOIN OrderItems l ON l.OrderItemId = t.OrderItemId
        WHERE l.OrderId = @orderId GROUP BY t.ItemId, t.OrderItemId HAVING SUM(t.Quantity) <> 0
        """, new { orderId, by });

    public Task<List<StockMove>> History(int itemId) => db.Query<StockMove>("""
        SELECT TOP 100 CAST(t.TransactionType AS INT) AS TransactionType, CAST(t.Quantity AS INT) AS Quantity, t.UnitCost, t.Notes, t.CreatedDate,
               COALESCE(o.OrderNumber, po.PurchaseOrderNumber) AS Reference, CASE WHEN t.CreatedBy = 1 THEN 'From a phone' ELSE u.FullName END AS UserName
        FROM StockTransactions t JOIN Users u ON u.UserId = t.CreatedBy
        LEFT JOIN OrderItems l ON l.OrderItemId = t.OrderItemId LEFT JOIN Orders o ON o.OrderId = l.OrderId
        LEFT JOIN PurchaseOrderItems pi ON pi.PurchaseOrderItemId = t.PurchaseOrderItemId LEFT JOIN PurchaseOrders po ON po.PurchaseOrderId = pi.PurchaseOrderId
        WHERE t.ItemId = @itemId ORDER BY t.StockTransactionId DESC
        """, new { itemId });

    public Task<List<string>> Suppliers() => db.Query<string>("SELECT SupplierName FROM Suppliers WHERE Status <> 0 ORDER BY SupplierName");

    public async Task<int> SupplierId(string name, int by) =>
        await db.First<int?>("SELECT TOP 1 SupplierId FROM Suppliers WHERE SupplierName = @name AND Status <> 0", new { name })
        ?? await db.Insert("INSERT INTO Suppliers (SupplierName, CreatedBy, ModifiedBy) VALUES (@name, @by, @by)", new { name, by });

    public Task<int> CreatePurchase(string number, int supplierId, DateTime at, decimal total, string? notes, int by) => db.Insert("""
        INSERT INTO PurchaseOrders (PurchaseOrderNumber, SupplierId, OrderDate, ReceivedDate, TotalAmount, Notes, Status, CreatedBy, ModifiedBy)
        VALUES (@number, @supplierId, @at, @at, @total, @notes, 4, @by, @by)
        """, new { number, supplierId, at, total, notes, by });

    public Task<int> AddPurchaseLine(int purchaseId, int itemId, int quantity, decimal cost, int by) => db.Insert("""
        INSERT INTO PurchaseOrderItems (PurchaseOrderId, ItemId, OrderedQuantity, ReceivedQuantity, UnitCost, CreatedBy, ModifiedBy)
        VALUES (@purchaseId, @itemId, @quantity, @quantity, @cost, @by, @by)
        """, new { purchaseId, itemId, quantity, cost, by });

    public Task<List<PurchaseLine>> Purchases() => db.Query<PurchaseLine>("""
        SELECT p.PurchaseOrderId, p.PurchaseOrderNumber, p.OrderDate, s.SupplierName, p.Notes, p.TotalAmount, i.ItemName, CAST(l.ReceivedQuantity AS INT) AS Quantity, l.UnitCost
        FROM (SELECT TOP 30 * FROM PurchaseOrders WHERE Status = 4 ORDER BY PurchaseOrderId DESC) p
        JOIN Suppliers s ON s.SupplierId = p.SupplierId JOIN PurchaseOrderItems l ON l.PurchaseOrderId = p.PurchaseOrderId JOIN Items i ON i.ItemId = l.ItemId
        ORDER BY p.PurchaseOrderId DESC, l.PurchaseOrderItemId
        """);
}
