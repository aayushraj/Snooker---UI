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
}
