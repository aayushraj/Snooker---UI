namespace SnookerClubApi.Services;

public record ChargeTerms(
    decimal RatePerMinute, int MinimumType, int MinimumMinutes, decimal MinimumAmount, int BlockMinutes,
    int ChargeBy = ChargeCalculator.ByMinute, decimal RatePerFrame = 0);

/// <summary>What was already charged at other rates, before the game moved.</summary>
public readonly record struct Earlier(int Minutes, decimal Amount);

/// <summary>The charge at the present rate, without what came earlier.</summary>
public record Charge(int PlayedMinutes, int BilledMinutes, decimal Amount, bool MinimumApplied);

/// <summary>The only place that turns playing time and frames into money.</summary>
public static class ChargeCalculator
{
    public const int MinimumByTime = 1, MinimumByAmount = 2;
    public const int ByMinute = 1, ByFrame = 2, CustomerChooses = 3;

    /// <param name="start">The start of the whole game, so that a minute shared by two tables is charged once.</param>
    public static Charge Calculate(DateTime start, DateTime end, ChargeTerms terms, Earlier earlier = default, int frames = 0)
    {
        // A started minute counts, and a started block counts.
        var played = Math.Max(0, StartedMinutes(start, end) - earlier.Minutes);
        if (terms.ChargeBy == ByFrame) return new Charge(played, 0, Money(frames * terms.RatePerFrame), false);

        var block = Math.Max(1, terms.BlockMinutes);
        var billed = (played + block - 1) / block * block;

        // The minimum is for the whole game, so what was paid earlier counts towards it.
        if (terms.MinimumType == MinimumByTime)
        {
            var minutes = Math.Max(billed, terms.MinimumMinutes - earlier.Minutes);
            return new Charge(played, minutes, Money(minutes * terms.RatePerMinute), minutes > billed);
        }
        var amount = Money(billed * terms.RatePerMinute);
        var minimum = terms.MinimumAmount - earlier.Amount;
        return amount < minimum ? new Charge(played, billed, minimum, true) : new Charge(played, billed, amount, false);
    }

    /// <summary>The charge up to a move. The minimum waits for the end of the game.</summary>
    public static Charge BeforeMove(DateTime start, DateTime moved, ChargeTerms terms, Earlier earlier, int frames) =>
        Calculate(start, moved, terms with { MinimumMinutes = 0, MinimumAmount = 0, BlockMinutes = 1 }, earlier, frames);

    private static int StartedMinutes(DateTime start, DateTime end) => (int)((Math.Max(0, (long)(end - start).TotalSeconds) + 59) / 60);

    public static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
