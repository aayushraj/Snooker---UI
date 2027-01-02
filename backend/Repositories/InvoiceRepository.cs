using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;

namespace SnookerClubApi.Repositories;

public class DaySummary
{
    public decimal Takings { get; set; }
    public int SessionsStarted { get; set; }
    public int SessionsCancelled { get; set; }
    public int UnpaidCount { get; set; }
    public decimal UnpaidAmount { get; set; }
}

/// <summary>One line of a new bill.</summary>
public record BillLine(int Type, string Description, int Quantity, decimal UnitPrice, int? SessionId = null, int? OrderItemId = null, int? MembershipId = null)
{
    public const int Table = 1, FoodAndDrink = 2, Goods = 3, MembershipFee = 4;
    public decimal Total => Quantity * UnitPrice;
}

public class LineToDiscount
{
    public int InvoiceLineId { get; set; }
    public int LineType { get; set; }
    public decimal LineTotal { get; set; }
}

public class DiscountTotal
{
    public const int Plan = 1, Manual = 4;
    public int SourceType { get; set; }
    public string? Label { get; set; }
    public decimal Amount { get; set; }
}

public class InvoiceRepository(Db db)
{
    private const string Select = """
        SELECT i.*, ISNULL(p.Paid, 0) AS PaidAmount, CASE WHEN c.IsAnonymous = 0 THEN c.FullName ELSE COALESCE(s.GuestName, o.GuestName, c.FullName) END AS CustomerName,
               ISNULL(NULLIF(t.TableName, ''), 'Table ' + t.TableNumber) AS TableLabel
        FROM Invoices i
        JOIN Customers c ON c.CustomerId = i.CustomerId
        OUTER APPLY (SELECT SUM(Amount) AS Paid FROM Payments WHERE InvoiceId = i.InvoiceId AND Status = 1) p
        OUTER APPLY (SELECT TOP 1 SessionId FROM InvoiceLines WHERE InvoiceId = i.InvoiceId AND SessionId IS NOT NULL AND Status <> 0) l
        LEFT JOIN TableSessions s ON s.SessionId = l.SessionId
        OUTER APPLY (SELECT TOP 1 GuestName FROM Orders WHERE InvoiceId = i.InvoiceId AND GuestName IS NOT NULL ORDER BY OrderId DESC) o
        LEFT JOIN SnookerTables t ON t.TableId = s.TableId
        WHERE i.Status <> 0
        """;

    /// <param name="open">true = still to pay, false = everything.</param>
    public Task<List<Invoice>> List(bool open) =>
        db.Query<Invoice>($"SELECT TOP 200 * FROM ({Select}) x WHERE @open = 0 OR Status IN (1, 2) ORDER BY InvoiceId DESC", new { open });

    public Task<Invoice?> Find(int invoiceId) => db.First<Invoice>($"{Select} AND i.InvoiceId = @invoiceId", new { invoiceId });

    public Task<int?> IdOfSession(int sessionId) => db.First<int?>(
        "SELECT TOP 1 InvoiceId FROM InvoiceLines WHERE SessionId = @sessionId AND Status <> 0 ORDER BY InvoiceLineId DESC", new { sessionId });

    public Task Lock(int invoiceId) =>
        db.First<int>("SELECT InvoiceId FROM Invoices WITH (UPDLOCK) WHERE InvoiceId = @invoiceId", new { invoiceId });

    public Task<List<InvoiceLine>> Lines(int invoiceId) => db.Query<InvoiceLine>("""
        SELECT Description, Quantity, UnitPrice, LineTotal, DiscountAmount FROM InvoiceLines
        WHERE InvoiceId = @invoiceId AND Status <> 0 ORDER BY InvoiceLineId
        """, new { invoiceId });

    public Task<List<Payment>> Payments(int invoiceId) => db.Query<Payment>("""
        SELECT CAST(PaymentMethod AS INT) AS PaymentMethod, Amount, ReferenceNumber, PaidAt FROM Payments
        WHERE InvoiceId = @invoiceId AND Status = 1 ORDER BY PaymentId
        """, new { invoiceId });

    /// <remarks>The tax and the discounts are worked out afterwards, from the lines.</remarks>
    public Task<int> Create(string number, int customerId, DateTime date, decimal subTotal, decimal taxRate, int by) => db.Insert("""
        INSERT INTO Invoices (InvoiceNumber, CustomerId, InvoiceDate, SubTotal, TaxRate, CreatedBy, ModifiedBy)
        VALUES (@number, @customerId, @date, @subTotal, @taxRate, @by, @by)
        """, new { number, customerId, date, subTotal, taxRate, by });

    public Task<List<LineToDiscount>> LinesToDiscount(int invoiceId) => db.Query<LineToDiscount>("""
        SELECT InvoiceLineId, CAST(LineType AS INT) AS LineType, LineTotal FROM InvoiceLines WHERE InvoiceId = @invoiceId AND Status <> 0 ORDER BY InvoiceLineId
        """, new { invoiceId });

    public Task ClearDiscounts(int invoiceId, int by) => db.Execute("""
        UPDATE d SET Status = 0, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() FROM InvoiceDiscounts d JOIN InvoiceLines l ON l.InvoiceLineId = d.InvoiceLineId
        WHERE l.InvoiceId = @invoiceId AND d.Status <> 0
        """, new { invoiceId, by });

    public Task AddDiscount(int lineId, int source, int? planId, decimal amount, string label, int by) => db.Execute("""
        INSERT INTO InvoiceDiscounts (InvoiceLineId, SourceType, PlanId, Amount, Reason, CreatedBy, ModifiedBy) VALUES (@lineId, @source, @planId, @amount, @label, @by, @by)
        """, new { lineId, source, planId, amount, label, by });

    public Task<List<DiscountTotal>> Discounts(int invoiceId) => db.Query<DiscountTotal>("""
        SELECT CAST(d.SourceType AS INT) AS SourceType, d.Reason AS Label, SUM(d.Amount) AS Amount FROM InvoiceDiscounts d JOIN InvoiceLines l ON l.InvoiceLineId = d.InvoiceLineId
        WHERE l.InvoiceId = @invoiceId AND d.Status <> 0 GROUP BY d.SourceType, d.Reason ORDER BY d.SourceType
        """, new { invoiceId });

    public Task SetLineDiscount(int lineId, decimal amount) => db.Execute("UPDATE InvoiceLines SET DiscountAmount = @amount WHERE InvoiceLineId = @lineId", new { lineId, amount });

    public Task SetTotals(int invoiceId, decimal discount, decimal tax, int by) => db.Execute("""
        UPDATE Invoices SET DiscountTotal = @discount, TaxAmount = @tax, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE InvoiceId = @invoiceId
        """, new { invoiceId, discount, tax, by });

    public Task SetManualDiscount(int invoiceId, int? type, decimal? value, string? reason) => db.Execute("""
        UPDATE Invoices SET ManualDiscountType = @type, ManualDiscountValue = @value, ManualDiscountReason = @reason WHERE InvoiceId = @invoiceId
        """, new { invoiceId, type, value, reason });

    public Task SetCustomer(int invoiceId, int? customerId) => db.Execute("""
        UPDATE Invoices SET CustomerId = ISNULL(@customerId, (SELECT CustomerId FROM Customers WHERE IsAnonymous = 1)) WHERE InvoiceId = @invoiceId;
        UPDATE s SET CustomerId = i.CustomerId FROM TableSessions s JOIN InvoiceLines l ON l.SessionId = s.SessionId JOIN Invoices i ON i.InvoiceId = l.InvoiceId WHERE i.InvoiceId = @invoiceId;
        UPDATE o SET CustomerId = i.CustomerId FROM Orders o JOIN Invoices i ON i.InvoiceId = o.InvoiceId WHERE i.InvoiceId = @invoiceId;
        """, new { invoiceId, customerId });

    public Task Cancel(int invoiceId, string reason, int by) => db.Execute("""
        UPDATE Invoices SET Status = 4, CancelReason = @reason, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE InvoiceId = @invoiceId
        """, new { invoiceId, reason, by });

    public Task AddLine(int invoiceId, BillLine line, int by) => db.Execute("""
        INSERT INTO InvoiceLines (InvoiceId, LineType, SessionId, OrderItemId, CustomerMembershipId, Description, Quantity, UnitPrice, LineTotal, CreatedBy, ModifiedBy)
        VALUES (@invoiceId, @Type, @SessionId, @OrderItemId, @MembershipId, @Description, @Quantity, @UnitPrice, @Total, @by, @by)
        """, new { invoiceId, line.Type, line.SessionId, line.OrderItemId, line.MembershipId, line.Description, line.Quantity, line.UnitPrice, line.Total, by });

    public Task<int> AddPayment(int invoiceId, int method, decimal amount, string? reference, DateTime paidAt, int by) => db.Insert("""
        INSERT INTO Payments (InvoiceId, PaymentMethod, Amount, ReferenceNumber, PaidAt, CreatedBy, ModifiedBy)
        VALUES (@invoiceId, @method, @amount, @reference, @paidAt, @by, @by)
        """, new { invoiceId, method, amount, reference, paidAt, by });

    public async Task SetStatus(int invoiceId, int status, int by)
    {
        await db.Execute("UPDATE Invoices SET Status = @status, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME() WHERE InvoiceId = @invoiceId",
            new { invoiceId, status, by });
        if (status == InvoiceStatus.Paid)
            await db.Execute("""
                UPDATE s SET Status = 3, ModifiedBy = @by, ModifiedDate = SYSUTCDATETIME()
                FROM TableSessions s JOIN InvoiceLines l ON l.SessionId = s.SessionId
                WHERE l.InvoiceId = @invoiceId AND l.Status <> 0 AND s.Status = 2
                """, new { invoiceId, by });
    }

    public async Task<DaySummary> Summary(DateTime from, DateTime to) => (await db.First<DaySummary>("""
        SELECT
            (SELECT ISNULL(SUM(Amount), 0) FROM Payments WHERE Status = 1 AND PaidAt >= @from AND PaidAt < @to) AS Takings,
            (SELECT COUNT(*) FROM TableSessions WHERE Status <> 0 AND StartTime >= @from AND StartTime < @to) AS SessionsStarted,
            (SELECT COUNT(*) FROM TableSessions WHERE Status = 4 AND StartTime >= @from AND StartTime < @to) AS SessionsCancelled,
            u.UnpaidCount, u.UnpaidAmount
        FROM (SELECT COUNT(*) AS UnpaidCount, ISNULL(SUM(i.TotalAmount - ISNULL(p.Paid, 0)), 0) AS UnpaidAmount
              FROM Invoices i OUTER APPLY (SELECT SUM(Amount) AS Paid FROM Payments WHERE InvoiceId = i.InvoiceId AND Status = 1) p
              WHERE i.Status IN (1, 2)) u
        """, new { from, to }))!;
}
