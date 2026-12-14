using CSweet.TaxEngine.Calculations;

namespace Engine.Tests;

public sealed class InterestTests
{
    private readonly InterestRules _rules = new(1500, 14, 11950, 40000);

    [Fact]
    public void AggregateCentsBeforeRoundingAndRespectEditionThresholds()
    {
        InterestPayer[] payers = [new(1200.49m, 120.49m), new(300.49m, 20.49m)];
        Assert.Equal(new InterestResult(1500.98m, 140.98m, 1501, 141, true), BankInterest.Calculate(_rules, payers));
        Assert.False(BankInterest.Calculate(_rules with { ScheduleBThreshold = 1600 }, payers).NeedsScheduleB);
        Assert.False(BankInterest.Calculate(_rules, [new(1500, 0)]).NeedsScheduleB);
        Assert.Throws<InvalidDataException>(() => BankInterest.Calculate(_rules with { PayerRows = 1 }, payers));
        Assert.Throws<InvalidDataException>(() => BankInterest.Calculate(_rules, [new(5, 6)]));
        Assert.Throws<InvalidDataException>(() => BankInterest.Calculate(_rules, [new(10.009m, 0)]));
    }

    [Fact]
    public void TestBothIncomeAmountsAndTheInvestmentLimitIndependently()
    {
        var interest = BankInterest.Calculate(_rules, [new(11950, 0)]);
        Assert.Equal(8050, BankInterest.Credit(_rules, 40000, interest, i => 60000 - i));
        Assert.Equal(40000, BankInterest.Credit(_rules, 40000, interest, i => i));
        Assert.Equal(0, BankInterest.Credit(_rules with { EicInvestmentLimit = 11949 }, 40000, interest, _ => 1));
        Assert.Throws<InvalidDataException>(() => BankInterest.Credit(_rules, 39999, interest, _ => 1));
    }
}
