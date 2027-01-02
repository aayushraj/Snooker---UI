using SnookerClubApi.Models;
using SnookerClubApi.Repositories;

namespace SnookerClubApi.Services;

/// <summary>How much comes off. The plan's discount first, then the extra one from what is left.</summary>
public static class Discounts
{
    public const int Percent = 1, Flat = 2;

    public static bool IsValid(int type, decimal value) =>
        type is Percent or Flat && value >= 0 && value <= (type == Percent ? 100 : 1_000_000) && value == ChargeCalculator.Money(value);

    public static decimal Amount(decimal total, int type, decimal value) =>
        type == Percent ? ChargeCalculator.Money(total * value / 100) : Math.Min(value, total);

    /// <summary>Divides the discount over the lines by their size. The parts add up to the whole, and no line goes below zero.</summary>
    public static decimal[] Spread(decimal[] lines, int type, decimal value)
    {
        var total = lines.Sum();
        if (total <= 0) return new decimal[lines.Length];
        var amount = Amount(total, type, value);
        decimal seen = 0, given = 0;
        return [.. lines.Select(line =>
        {
            seen += line;
            var part = Math.Clamp(ChargeCalculator.Money(amount * seen / total) - given, 0, line);
            given += part;
            return part;
        })];
    }

    /// <summary>The fee of a plan and the like are never discounted.</summary>
    public static bool Covers(int scope, int lineType) => lineType switch
    {
        BillLine.Table => scope >= 1, BillLine.FoodAndDrink => scope >= 2, BillLine.Goods => scope >= 3, _ => false,
    };

    /// <summary>What the plan takes off the game so far, for the estimate.</summary>
    public static decimal Estimate(Member? member, decimal tableCharge, IEnumerable<Order> orders)
    {
        if (member?.PlanId is null) return 0;
        var total = orders.Where(OrderService.IsAgreed).SelectMany(o => o.Lines).Where(l => Covers(member.DiscountScope, l.BillType)).Sum(l => l.Total);
        return Amount(total + tableCharge, member.DiscountType, member.DiscountValue);
    }

    public static object? ForScreen(Member? m) => m is null ? null : new { m.CustomerId, m.CustomerCode, m.FullName, m.PlanName, m.DiscountType, m.DiscountValue, m.DiscountScope };

    public static object? ForPhone(Member? m) => m is null ? null : new { m.FullName, m.PlanName, m.DiscountType, m.DiscountValue, m.DiscountScope };
}
