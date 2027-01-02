using SnookerClubApi.Services;

namespace SnookerClubApi.Tests;

public class ChargeCalculatorTests
{
    private static readonly DateTime Start = new(2027, 1, 1, 10, 0, 0, DateTimeKind.Utc);

    private static Charge After(int seconds, ChargeTerms terms) => ChargeCalculator.Calculate(Start, Start.AddSeconds(seconds), terms);

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 1, 5)]        // a started minute counts
    [InlineData(60, 1, 5)]
    [InlineData(61, 2, 10)]
    [InlineData(3600, 60, 300)]
    public void Per_minute_without_minimum(int seconds, int played, decimal amount)
    {
        var charge = After(seconds, new ChargeTerms(5m, 1, 0, 0, 1));
        Assert.Equal((played, amount, false), (charge.PlayedMinutes, charge.Amount, charge.MinimumApplied));
    }

    [Theory]
    [InlineData(10, 150, true)]   // 10 minutes pays the 30 minute minimum
    [InlineData(30, 150, false)]
    [InlineData(31, 155, false)]
    public void Minimum_by_time(int minutes, decimal amount, bool minimum)
    {
        var charge = After(minutes * 60, new ChargeTerms(5m, 1, 30, 0, 1));
        Assert.Equal((minutes, amount, minimum), (charge.PlayedMinutes, charge.Amount, charge.MinimumApplied));
    }

    [Theory]
    [InlineData(10, 100, true)]   // 10 x 5 = 50, below the minimum of 100
    [InlineData(20, 100, false)]
    [InlineData(21, 105, false)]
    public void Minimum_by_amount(int minutes, decimal amount, bool minimum)
    {
        var charge = After(minutes * 60, new ChargeTerms(5m, 2, 0, 100m, 1));
        Assert.Equal((amount, minimum), (charge.Amount, charge.MinimumApplied));
    }

    [Theory]
    [InlineData(1, 15, 75)]
    [InlineData(15, 15, 75)]
    [InlineData(16, 30, 150)]
    public void Blocks_round_up(int minutes, int billed, decimal amount)
    {
        var charge = After(minutes * 60, new ChargeTerms(5m, 1, 0, 0, 15));
        Assert.Equal((minutes, billed, amount), (charge.PlayedMinutes, charge.BilledMinutes, charge.Amount));
    }

    [Fact]
    public void Money_is_rounded_to_two_places() => Assert.Equal(2.33m, After(7 * 60, new ChargeTerms(0.3333m, 1, 0, 0, 1)).Amount);

    [Fact]
    public void Clock_going_backwards_charges_nothing() => Assert.Equal(0, After(-50, new ChargeTerms(5m, 1, 0, 0, 1)).Amount);

    [Fact]
    public void Frames_ignore_the_clock_and_the_minimum() =>
        Assert.Equal(360m, ChargeCalculator.Calculate(Start, Start.AddHours(2), new ChargeTerms(5m, 1, 30, 0, 1, ChargeCalculator.ByFrame, 120m), default, 3).Amount);

    [Fact]
    public void A_move_charges_the_shared_minute_once()
    {
        var terms = new ChargeTerms(5m, 1, 0, 0, 1);
        var before = ChargeCalculator.BeforeMove(Start, Start.AddSeconds(90), terms, default, 0); // 2 started minutes
        var after = ChargeCalculator.Calculate(Start, Start.AddSeconds(180), terms with { RatePerMinute = 8m }, new Earlier(before.PlayedMinutes, before.Amount));
        Assert.Equal((2, 10m, 1, 8m), (before.PlayedMinutes, before.Amount, after.PlayedMinutes, after.Amount));
    }

    [Theory]
    [InlineData(1, 30, 0, 10, 160)]  // 10 minutes earlier, 2 here: 20 more make the 30 minutes
    [InlineData(1, 30, 0, 40, 16)]   // the minimum was already played
    [InlineData(2, 0, 100, 10, 50)]  // 50 paid earlier, so 50 is missing
    [InlineData(2, 0, 100, 40, 16)]
    public void The_minimum_counts_once_for_the_whole_game(int type, int minutes, decimal amount, int earlier, decimal expected) =>
        Assert.Equal(expected, ChargeCalculator.Calculate(Start, Start.AddMinutes(earlier + 2), new ChargeTerms(8m, type, minutes, amount, 1), new Earlier(earlier, earlier * 5m)).Amount);
}
