using SnookerClubApi.Auth;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;
using SnookerClubApi.Realtime;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services;

public class BillingService(Db db, InvoiceRepository invoices, SettingRepository settings, AuditRepository audit, Notifier notifier, TimeProvider time)
{
    /// <summary>Creates the bill for a stopped session. Runs inside the caller's transaction.</summary>
    public async Task<int> CreateForSession(TableSession session, string tableLabel, Charge charge, DateTime now, int by)
    {
        var taxRate = await settings.GetNumber(SettingRepository.TaxRate);
        var tax = ChargeCalculator.Money(charge.Amount * taxRate / 100);
        var number = await settings.NextNumber("INVOICE");
        var invoiceId = await invoices.Create(number, session.CustomerId, now, charge.Amount, taxRate, tax, by);

        var description = $"{tableLabel}: played {charge.PlayedMinutes} min";
        if (charge.MinimumApplied) description += " (minimum charge)";
        else if (charge.BilledMinutes != charge.PlayedMinutes) description += $", billed {charge.BilledMinutes} min";
        await invoices.AddTableLine(invoiceId, session.SessionId, description, charge.Amount, by);
        await audit.Write("Invoices", invoiceId, AuditAction.Insert, new { number, subTotal = charge.Amount, tax }, by);

        if (charge.Amount + tax == 0) await invoices.SetStatus(invoiceId, InvoiceStatus.Paid, by); // nothing to pay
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

        if (await db.First<int?>("SELECT TOP 1 s.TableId FROM InvoiceLines l JOIN TableSessions s ON s.SessionId = l.SessionId WHERE l.InvoiceId = @invoiceId", new { invoiceId }) is { } tableId)
            await notifier.Changed(tableId);
    }

    /// <summary>Today in the club's own time zone.</summary>
    public async Task<DaySummary> Today()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(await settings.Get(SettingRepository.TimeZone) ?? "UTC");
        var midnight = TimeZoneInfo.ConvertTimeFromUtc(time.Now(), zone).Date;
        return await invoices.Summary(TimeZoneInfo.ConvertTimeToUtc(midnight, zone), TimeZoneInfo.ConvertTimeToUtc(midnight.AddDays(1), zone));
    }
}
