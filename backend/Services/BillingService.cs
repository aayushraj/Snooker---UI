using SnookerClubApi.Auth;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;
using SnookerClubApi.Realtime;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services;

public class BillingService(Db db, InvoiceRepository invoices, OrderRepository orders, SettingRepository settings, AuditRepository audit, Notifier notifier, TimeProvider time)
{
    /// <summary>Creates the bill for a stopped session and its orders. Runs inside the caller's transaction.</summary>
    /// <param name="last">The charge at the present table; earlier ones are in the session's parts.</param>
    public async Task<int> CreateForSession(TableSession session, string tableLabel, Charge last, int frames, List<Order> itsOrders, DateTime now, int by)
    {
        var lines = session.Parts.Select(p => TableLine(session.SessionId, p.TableLabel, p.ChargeBy, p.Frames, new Charge(p.PlayedMinutes, p.PlayedMinutes, p.Amount, false))).ToList();
        if (last.Amount > 0 || lines.Count == 0) lines.Add(TableLine(session.SessionId, tableLabel, session.ChargeBy, frames, last));
        return await Create(session.CustomerId, lines, itsOrders, now, by);
    }

    private static BillLine TableLine(int sessionId, string table, int chargeBy, int frames, Charge charge)
    {
        var description = chargeBy == ChargeCalculator.ByFrame ? $"{table}: {frames} {(frames == 1 ? "frame" : "frames")}" : $"{table}: played {charge.PlayedMinutes} min";
        if (charge.MinimumApplied) description += " (minimum charge)";
        else if (chargeBy == ChargeCalculator.ByMinute && charge.BilledMinutes != charge.PlayedMinutes) description += $", billed {charge.BilledMinutes} min";
        return new BillLine(BillLine.Table, description, 1, charge.Amount, sessionId);
    }

    /// <summary>Creates a bill and marks the orders on it as billed. Runs inside the caller's transaction.</summary>
    public async Task<int> Create(int customerId, List<BillLine> tableLines, List<Order> itsOrders, DateTime now, int by)
    {
        // The same thing ordered twice at the same price is one line on the bill.
        var food = itsOrders.SelectMany(o => o.Lines).GroupBy(l => (l.ItemName, l.UnitPrice))
            .Select(g => new BillLine(BillLine.FoodAndDrink, g.Key.ItemName, g.Sum(l => l.Quantity), g.Key.UnitPrice, OrderItemId: g.First().OrderItemId));
        List<BillLine> lines = [.. tableLines, .. food];
        var subTotal = lines.Sum(l => l.Total);
        var taxRate = await settings.GetNumber(SettingRepository.TaxRate);
        var tax = ChargeCalculator.Money(subTotal * taxRate / 100);
        var number = await settings.NextNumber("INVOICE");
        var invoiceId = await invoices.Create(number, customerId, now, subTotal, taxRate, tax, by);
        foreach (var line in lines) await invoices.AddLine(invoiceId, line, by);
        foreach (var order in itsOrders) await orders.SetInvoice(order.OrderId, invoiceId, by);
        await audit.Write("Invoices", invoiceId, AuditAction.Insert, new { number, subTotal, tax, orders = itsOrders.Select(o => o.OrderNumber) }, by);

        if (subTotal + tax == 0) await invoices.SetStatus(invoiceId, InvoiceStatus.Paid, by); // nothing to pay
        return invoiceId;
    }

    public async Task<object> Details(int invoiceId)
    {
        var invoice = await invoices.Find(invoiceId) ?? throw AppException.NotFound("Bill not found.");
        return new
        {
            invoice.InvoiceId, invoice.InvoiceNumber, invoice.InvoiceDate, invoice.CustomerName, invoice.TableLabel, invoice.Status,
            invoice.SubTotal, invoice.DiscountTotal, invoice.TaxRate, invoice.TaxAmount, invoice.RoundOff, invoice.TotalAmount,
            invoice.PaidAmount, invoice.Due,
            Lines = await invoices.Lines(invoiceId), Payments = await invoices.Payments(invoiceId),
            Club = new
            {
                Name = await settings.Get(SettingRepository.ClubName), Address = await settings.Get(SettingRepository.ClubAddress),
                PanVat = await settings.Get(SettingRepository.ClubPanVat),
            },
        };
    }

    public async Task Pay(int invoiceId, int method, decimal amount, string? reference, CurrentUser me)
    {
        if (method is < 1 or > 4) throw AppException.Invalid("Choose how the customer paid.");
        if (amount <= 0 || amount != ChargeCalculator.Money(amount)) throw AppException.Invalid("Enter a valid amount.");
        reference = Text.Optional(reference, "Reference", 50);

        await db.InTransaction(async () =>
        {
            await invoices.Lock(invoiceId);
            var invoice = await invoices.Find(invoiceId) ?? throw AppException.NotFound("Bill not found.");
            if (invoice.Status is not (InvoiceStatus.Unpaid or InvoiceStatus.PartlyPaid)) throw AppException.Conflict("This bill is already settled.");
            if (amount > invoice.Due) throw AppException.Invalid($"Only {invoice.Due:0.00} is left to pay.");
            var paymentId = await invoices.AddPayment(invoiceId, method, amount, reference, time.Now(), me.UserId);
            await invoices.SetStatus(invoiceId, amount == invoice.Due ? InvoiceStatus.Paid : InvoiceStatus.PartlyPaid, me.UserId);
            await audit.Write("Payments", paymentId, AuditAction.Insert, new { invoice.InvoiceNumber, method, amount }, me.UserId);
        });

        await notifier.Changed();
    }

    /// <summary>Today in the club's own time zone.</summary>
    public async Task<DaySummary> Today()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(await settings.Get(SettingRepository.TimeZone) ?? "UTC");
        var midnight = TimeZoneInfo.ConvertTimeFromUtc(time.Now(), zone).Date;
        return await invoices.Summary(TimeZoneInfo.ConvertTimeToUtc(midnight, zone), TimeZoneInfo.ConvertTimeToUtc(midnight.AddDays(1), zone));
    }
}
