using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;

namespace SnookerClubApi.Repositories;

public class OrderRepository(Db db)
{
    private const int SystemUser = 1;
    private const string Select = """
        SELECT o.*, i.Status AS InvoiceStatus, ISNULL(NULLIF(t.TableName, ''), 'Table ' + t.TableNumber) AS TableLabel
        FROM Orders o
        LEFT JOIN TableSessions s ON s.SessionId = o.SessionId
        LEFT JOIN SnookerTables t ON t.TableId = ISNULL(s.TableId, o.TableId)
        LEFT JOIN Invoices i ON i.InvoiceId = o.InvoiceId
        """;

    private async Task<List<Order>> List(string where, object? args = null)
    {
        var orders = await db.Query<Order>($"{Select} WHERE o.Status <> 0 AND ({where}) ORDER BY o.OrderId", args);
        if (orders.Count == 0) return orders;
        var lines = (await db.Query<OrderLine>("""
            SELECT l.OrderItemId, l.OrderId, CAST(l.Quantity AS INT) AS Quantity, l.UnitPrice, i.ItemName, CAST(c.ItemType AS INT) AS ItemType
            FROM OrderItems l JOIN Items i ON i.ItemId = l.ItemId JOIN ItemCategories c ON c.CategoryId = i.CategoryId
            WHERE l.OrderId IN @ids ORDER BY l.OrderItemId
            """, new { ids = orders.Select(o => o.OrderId) })).ToLookup(l => l.OrderId);
        foreach (var o in orders) o.Lines = [.. lines[o.OrderId]];
        return orders;
    }

    /// <summary>Everything that still has to be served or billed.</summary>
    public Task<List<Order>> Open() => List("o.Status IN (1, 2, 3) OR (o.Status = 4 AND o.InvoiceId IS NULL)");

    public Task<List<Order>> OfSession(int sessionId) => List("o.SessionId = @sessionId", new { sessionId });

    /// <summary>Orders of this phone outside a game.</summary>
    public Task<List<Order>> OfDevice(int deviceId, DateTime since) =>
        List("o.SessionId IS NULL AND o.GuestDeviceId = @deviceId AND o.CreatedDate > @since", new { deviceId, since });

    public async Task<Order?> Lock(int orderId)
    {
        await db.First<int?>("SELECT OrderId FROM Orders WITH (UPDLOCK) WHERE OrderId = @orderId", new { orderId });
        return (await List("o.OrderId = @orderId", new { orderId })).SingleOrDefault();
    }

    /// <summary>What goes on the bill of a session, locked until the transaction ends.</summary>
    public async Task<List<Order>> LockOfSession(int sessionId)
    {
        await db.Query<int>("SELECT OrderId FROM Orders WITH (UPDLOCK) WHERE SessionId = @sessionId", new { sessionId });
        return await List("o.SessionId = @sessionId AND o.InvoiceId IS NULL AND o.Status <> 5", new { sessionId });
    }

    /// <summary>What goes on the same bill as this order of someone who is not playing: everything unpaid from their phone.</summary>
    public async Task<List<Order>> LockSameCustomer(Order order)
    {
        if (order.GuestDeviceId is not { } deviceId) return [order];
        await db.Query<int>("SELECT OrderId FROM Orders WITH (UPDLOCK) WHERE GuestDeviceId = @deviceId AND SessionId IS NULL", new { deviceId });
        return await List("o.GuestDeviceId = @deviceId AND o.SessionId IS NULL AND o.InvoiceId IS NULL AND o.Status <> 5", new { deviceId });
    }

    public Task<int?> FindByKey(Guid key) => db.First<int?>("SELECT OrderId FROM Orders WHERE ClientKey = @key", new { key });

    /// <summary>New orders waiting for an answer, from this phone or at this table.</summary>
    public async Task<(int Device, int Table)> Unanswered(int deviceId, int tableId) => await db.First<(int, int)>("""
        SELECT ISNULL(SUM(CASE WHEN GuestDeviceId = @deviceId THEN 1 ELSE 0 END), 0), ISNULL(SUM(CASE WHEN TableId = @tableId THEN 1 ELSE 0 END), 0)
        FROM Orders WHERE Status = 1
        """, new { deviceId, tableId });

    public Task<int> Create(string number, Order o, Guid? key, int by) => db.Insert("""
        INSERT INTO Orders (OrderNumber, CustomerId, SessionId, TableId, GuestDeviceId, GuestName, Notes, ClientKey, Status, CreatedBy, ModifiedBy)
        SELECT @number, CustomerId, @SessionId, @TableId, @GuestDeviceId, @GuestName, @Notes, @key, @Status, @by, @by FROM Customers WHERE IsAnonymous = 1
        """, new { number, o.SessionId, o.TableId, o.GuestDeviceId, o.GuestName, o.Notes, key, o.Status, by });

    public Task<int> AddLine(int orderId, int itemId, int quantity, decimal price, int by) => db.Insert("""
        INSERT INTO OrderItems (OrderId, ItemId, Quantity, UnitPrice, CreatedBy, ModifiedBy) VALUES (@orderId, @itemId, @quantity, @price, @by, @by)
        """, new { orderId, itemId, quantity, price, by });

    public Task SetStatus(int orderId, int status, string? cancelReason, int by = SystemUser) => db.Execute("""
        UPDATE Orders SET Status = @status, CancelReason = @cancelReason, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE OrderId = @orderId
        """, new { orderId, status, cancelReason, by });

    public Task SetInvoice(int orderId, int invoiceId, int by) => db.Execute(
        "UPDATE Orders SET InvoiceId = @invoiceId, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE OrderId = @orderId", new { orderId, invoiceId, by });

    public Task JoinSession(int deviceId, int sessionId, DateTime since, int by) => db.Execute("""
        UPDATE Orders SET SessionId = @sessionId, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME()
        WHERE GuestDeviceId = @deviceId AND SessionId IS NULL AND InvoiceId IS NULL AND Status <> 5 AND CreatedDate > @since
        """, new { deviceId, sessionId, since, by });

    /// <summary>The game was cancelled: its orders become those of someone who is not playing.</summary>
    public Task LeaveSession(TableSession s, int by) => db.Execute("""
        UPDATE Orders SET SessionId = NULL, TableId = @TableId, GuestDeviceId = @GuestDeviceId, GuestName = ISNULL(@GuestName, GuestName),
            ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME()
        WHERE SessionId = @SessionId AND InvoiceId IS NULL AND Status <> 5
        """, new { s.SessionId, s.TableId, s.GuestDeviceId, s.GuestName, by });
}

public class MenuRepository(Db db)
{
    public Task<List<ItemCategory>> Categories() =>
        db.Query<ItemCategory>("SELECT CategoryId, CategoryName, CAST(ItemType AS INT) AS ItemType FROM ItemCategories WHERE Status <> 0 ORDER BY ItemType, CategoryId");

    private const string Select = """
        SELECT i.ItemId, i.CategoryId, i.ItemName, i.Description, i.SellingPrice, i.IsAvailable, i.IsStockTracked, CAST(c.ItemType AS INT) AS ItemType, CAST(i.ReorderLevel AS INT) AS ReorderLevel,
               CASE WHEN i.IsStockTracked = 1 THEN CAST(ISNULL((SELECT SUM(Quantity) FROM StockTransactions WHERE ItemId = i.ItemId AND Status <> 0), 0) AS INT) END AS InStock
        FROM Items i JOIN ItemCategories c ON c.CategoryId = i.CategoryId AND c.Status <> 0
        WHERE i.Status <> 0
        """;

    /// <summary>What can be sold: food, and goods at the counter.</summary>
    public Task<List<MenuItem>> Items() => db.Query<MenuItem>($"{Select} AND c.ItemType <> 3 ORDER BY i.ItemName");

    public Task<List<MenuItem>> AllItems() => db.Query<MenuItem>($"{Select} ORDER BY i.ItemName");

    public Task<MenuItem?> Find(int itemId) => db.First<MenuItem>($"{Select} AND i.ItemId = @itemId", new { itemId });

    public Task<int> CreateCategory(string name, int itemType, int by) =>
        db.Insert("INSERT INTO ItemCategories (CategoryName, ItemType, CreatedBy, ModifiedBy) VALUES (@name, @itemType, @by, @by)", new { name, itemType, by });

    public Task UpdateCategory(int categoryId, string name, int status, int by) => db.Execute("""
        UPDATE ItemCategories SET CategoryName = @name, Status = @status, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE CategoryId = @categoryId
        """, new { categoryId, name, status, by });

    public Task<int> CreateItem(string code, MenuItem item, int by) => db.Insert("""
        INSERT INTO Items (ItemCode, CategoryId, ItemName, Description, SellingPrice, IsAvailable, IsStockTracked, ReorderLevel, IsSellable, CreatedBy, ModifiedBy)
        VALUES (@code, @CategoryId, @ItemName, @Description, @SellingPrice, @IsAvailable, @IsStockTracked, @ReorderLevel, @sellable, @by, @by)
        """, new { code, item.CategoryId, item.ItemName, item.Description, item.SellingPrice, item.IsAvailable, item.IsStockTracked, item.ReorderLevel, sellable = item.ItemType != ItemType.Own, by });

    public Task UpdateItem(MenuItem item, int status, int by) => db.Execute("""
        UPDATE Items SET CategoryId = @CategoryId, ItemName = @ItemName, Description = @Description, SellingPrice = @SellingPrice,
            IsAvailable = @IsAvailable, IsStockTracked = @IsStockTracked, ReorderLevel = @ReorderLevel, IsSellable = @sellable, Status = @status, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE ItemId = @ItemId
        """, new { item.ItemId, item.CategoryId, item.ItemName, item.Description, item.SellingPrice, item.IsAvailable, item.IsStockTracked, item.ReorderLevel, sellable = item.ItemType != ItemType.Own, status, by });
}
