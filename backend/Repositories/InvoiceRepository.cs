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

/// <summary>One line of a new bill: table time or food and drink.</summary>
public record BillLine(int Type, string Description, int Quantity, decimal UnitPrice, int? SessionId = null, int? OrderItemId = null)
{
    public const int Table = 1, FoodAndDrink = 2;
    public decimal Total => Quantity * UnitPrice;
}

public class InvoiceRepository(Db db)
{
    private const string Select = """
        SELECT i.*, ISNULL(p.Paid, 0) AS PaidAmount, COALESCE(s.GuestName, o.GuestName, c.FullName) AS CustomerName,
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

    public Task<int> Create(string number, int customerId, DateTime date, decimal subTotal, decimal taxRate, decimal tax, int by) => db.Insert("""
        INSERT INTO Invoices (InvoiceNumber, CustomerId, InvoiceDate, SubTotal, TaxRate, TaxAmount, CreatedBy, ModifiedBy)
        VALUES (@number, @customerId, @date, @subTotal, @taxRate, @tax, @by, @by)
        """, new { number, customerId, date, subTotal, taxRate, tax, by });

    public Task AddLine(int invoiceId, BillLine line, int by) => db.Execute("""
        INSERT INTO InvoiceLines (InvoiceId, LineType, SessionId, OrderItemId, Description, Quantity, UnitPrice, LineTotal, CreatedBy, ModifiedBy)
        VALUES (@invoiceId, @Type, @SessionId, @OrderItemId, @Description, @Quantity, @UnitPrice, @Total, @by, @by)
        """, new { invoiceId, line.Type, line.SessionId, line.OrderItemId, line.Description, line.Quantity, line.UnitPrice, line.Total, by });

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
