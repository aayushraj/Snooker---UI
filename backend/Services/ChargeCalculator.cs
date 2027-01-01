namespace SnookerClubApi.Services;

public record ChargeTerms(decimal RatePerMinute, int MinimumType, int MinimumMinutes, decimal MinimumAmount, int BlockMinutes);

public record Charge(int PlayedMinutes, int BilledMinutes, decimal Amount, bool MinimumApplied);

/// <summary>The only place that turns playing time into money.</summary>
public static class ChargeCalculator
{
    public const int MinimumByTime = 1, MinimumByAmount = 2;

    public static Charge Calculate(DateTime start, DateTime end, ChargeTerms terms)
    {
        // A started minute counts, and a started block counts.
        var seconds = Math.Max(0, (long)(end - start).TotalSeconds);
        var played = (int)((seconds + 59) / 60);
        var block = Math.Max(1, terms.BlockMinutes);
        var billed = (played + block - 1) / block * block;

        if (terms.MinimumType == MinimumByTime)
        {
            var minutes = Math.Max(billed, terms.MinimumMinutes);
            return new Charge(played, minutes, Money(minutes * terms.RatePerMinute), minutes > billed);
        }
        var amount = Money(billed * terms.RatePerMinute);
        return amount < terms.MinimumAmount
            ? new Charge(played, billed, terms.MinimumAmount, true)
            : new Charge(played, billed, amount, false);
    }

    public static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
