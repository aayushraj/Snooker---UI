using SnookerClubApi.Auth;
using SnookerClubApi.Infrastructure;
using SnookerClubApi.Models;
using SnookerClubApi.Realtime;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services;

public class BillingService(Db db, InvoiceRepository invoices, MemberRepository members, OrderRepository orders, SettingRepository settings, AuditRepository audit, Notifier notifier, TimeProvider time)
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

    /// <summary>Creates a bill, with the discount of the customer's plan, and marks the orders on it as billed. Runs inside the caller's transaction.</summary>
    public async Task<int> Create(int customerId, List<BillLine> otherLines, List<Order> itsOrders, DateTime now, int by)
    {
        // The same thing ordered twice at the same price is one line on the bill.
        var food = itsOrders.SelectMany(o => o.Lines).GroupBy(l => (l.ItemName, l.UnitPrice))
            .Select(g => new BillLine(g.First().BillType, g.Key.ItemName, g.Sum(l => l.Quantity), g.Key.UnitPrice, OrderItemId: g.First().OrderItemId));
        List<BillLine> lines = [.. otherLines, .. food];
        var subTotal = lines.Sum(l => l.Total);
        var taxRate = await settings.GetNumber(SettingRepository.TaxRate);
        var number = await settings.NextNumber("INVOICE");
        var invoiceId = await invoices.Create(number, customerId, now, subTotal, taxRate, by);
        foreach (var line in lines) await invoices.AddLine(invoiceId, line, by);
        foreach (var order in itsOrders) await orders.SetInvoice(order.OrderId, invoiceId, by);
        await audit.Write("Invoices", invoiceId, AuditAction.Insert, new { number, subTotal, orders = itsOrders.Select(o => o.OrderNumber) }, by);
        await WorkOut(invoiceId, by);
        return invoiceId;
    }

    /// <summary>The only place that works out discounts and tax, for a new bill and after every change to an unpaid one.</summary>
    private async Task WorkOut(int invoiceId, int by)
    {
        var invoice = (await invoices.Find(invoiceId))!;
        var lines = await invoices.LinesToDiscount(invoiceId);
        var off = new decimal[lines.Count];
        await invoices.ClearDiscounts(invoiceId, by);

        async Task TakeOff(int source, int? planId, string label, int type, decimal value, Func<int, bool> covers)
        {
            var parts = Discounts.Spread([.. lines.Select((l, i) => covers(l.LineType) ? l.LineTotal - off[i] : 0)], type, value);
            for (var i = 0; i < parts.Length; i++)
            {
                if (parts[i] == 0) continue;
                off[i] += parts[i];
                await invoices.AddDiscount(lines[i].InvoiceLineId, source, planId, parts[i], label, by);
            }
        }

        if (await members.Member(invoice.CustomerId, time.Now()) is { PlanId: not null } m)
            await TakeOff(DiscountTotal.Plan, m.PlanId, m.DiscountType == Discounts.Percent ? $"{m.PlanName}, {m.DiscountValue:0.##}%" : m.PlanName!, m.DiscountType, m.DiscountValue, type => Discounts.Covers(m.DiscountScope, type));
        if (invoice is { ManualDiscountType: { } type, ManualDiscountValue: { } value })
            await TakeOff(DiscountTotal.Manual, null, invoice.ManualDiscountReason!, type, value, t => Discounts.Covers(3, t));

        for (var i = 0; i < lines.Count; i++) await invoices.SetLineDiscount(lines[i].InvoiceLineId, off[i]);
        var net = invoice.SubTotal - off.Sum();
        await invoices.SetTotals(invoiceId, off.Sum(), ChargeCalculator.Money(net * invoice.TaxRate / 100), by);
        if (net == 0) await invoices.SetStatus(invoiceId, InvoiceStatus.Paid, by); // nothing to pay
    }

    /// <summary>The bill belongs to this customer, or to nobody in particular. The discount follows.</summary>
    public Task SetMember(int invoiceId, int? customerId, CurrentUser me) => Change(invoiceId, async invoice =>
    {
        if ((await invoices.LinesToDiscount(invoiceId)).Any(l => l.LineType == BillLine.MembershipFee)) throw AppException.Conflict("The bill of a membership stays with its customer.");
        if (customerId is { } id && await members.Find(id) is null) throw AppException.NotFound("Customer not found.");
        await invoices.SetCustomer(invoiceId, customerId);
        return new { customer = customerId, before = invoice.CustomerId };
    }, me);

    /// <param name="value">0 takes the extra discount away.</param>
    public Task SetDiscount(int invoiceId, int type, decimal value, string? reason, CurrentUser me) => Change(invoiceId, async invoice =>
    {
        if (!Discounts.IsValid(type, value)) throw AppException.Invalid("Enter a valid discount.");
        if (value == 0) await invoices.SetManualDiscount(invoiceId, null, null, null);
        else
        {
            if (!(await invoices.LinesToDiscount(invoiceId)).Any(l => Discounts.Covers(3, l.LineType))) throw AppException.Conflict("There is no discount on a membership fee.");
            await invoices.SetManualDiscount(invoiceId, type, value, Text.Required(reason, "Reason", 200));
        }
        return new { extraDiscount = value, type, reason, before = invoice.ManualDiscountValue };
    }, me);

    private async Task Change(int invoiceId, Func<Invoice, Task<object>> change, CurrentUser me)
    {
        await db.InTransaction(async () =>
        {
            await EnsureUnpaid(invoiceId);
            await audit.Write("Invoices", invoiceId, AuditAction.Update, await change((await invoices.Find(invoiceId))!), me.UserId);
            await WorkOut(invoiceId, me.UserId);
        });
        await notifier.Changed();
    }

    /// <summary>Locks a bill that nobody has paid anything of.</summary>
    private async Task EnsureUnpaid(int invoiceId)
    {
        await invoices.Lock(invoiceId);
        var invoice = await invoices.Find(invoiceId) ?? throw AppException.NotFound("Bill not found.");
        if (invoice.Status != InvoiceStatus.Unpaid) throw AppException.Conflict("Something was already paid on this bill, so it cannot be changed.");
    }

    /// <summary>Runs inside the caller's transaction.</summary>
    public async Task CancelUnpaid(int invoiceId, string reason, CurrentUser me)
    {
        await EnsureUnpaid(invoiceId);
        await invoices.Cancel(invoiceId, reason, me.UserId);
        await audit.Write("Invoices", invoiceId, AuditAction.Update, new { cancelled = reason }, me.UserId);
    }

    /// <param name="forStaff">The reason for an extra discount is not for the customer.</param>
    public async Task<object> Details(int invoiceId, bool forStaff)
    {
        var invoice = await invoices.Find(invoiceId) ?? throw AppException.NotFound("Bill not found.");
        var member = forStaff ? await members.Member(invoice.CustomerId, time.Now()) : null;
        return new
        {
            Member = Discounts.ForScreen(member),
            ExtraDiscount = forStaff && invoice.ManualDiscountValue is not null ? new { Type = invoice.ManualDiscountType, Value = invoice.ManualDiscountValue, Reason = invoice.ManualDiscountReason } : null,
            Discounts = (await invoices.Discounts(invoiceId)).Select(d => new { Label = d.SourceType == DiscountTotal.Manual ? "Discount" : d.Label, d.Amount }),
            IsMembershipFee = (await invoices.LinesToDiscount(invoiceId)).Any(l => l.LineType == BillLine.MembershipFee),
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
