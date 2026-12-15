using CSweet.TaxEngine.Calculations;

public class PassiveLossTests
{
    private static readonly RentalAllowance Rules = new(150000, 25000, .5m);

    [Theory]
    [InlineData(12000,18400,4600,17000)]
    [InlineData(12480,18784,4696,16520)]
    [InlineData(29000,32000,8000,0)]
    public void RecalculateWithJurisdictionAmountsAndFederalModifiedIncome(int income, int first, int second, int held)
    {
        var result = PassiveLoss.Calculate(Rules, 128000,
            [new(true, -32000, 0), new(true, -8000, 0), new(false, income, 0)]);
        Assert.Equal(11000, result.Special);
        Assert.Equal(first, result.Allocations[0].Allowed);
        Assert.Equal(second, result.Allocations[1].Allowed);
        Assert.Equal(held, result.Suspended);
        Assert.Equal(40000, result.Allowed + result.Suspended);
    }

    [Fact]
    public void PriorLossCanBecomeNetIncomeAndAllowanceUsesTheSuppliedEdition()
    {
        var rows = new PassiveAmount[] { new(true, 1000, 6000), new(false, 1500, 1200) };
        var result = PassiveLoss.Calculate(new(50000, 9000, .25m), 46000, rows);
        Assert.Equal(1000, result.Special);
        Assert.Equal(2300, result.Allocations[0].Allowed);
        Assert.Equal(1200, result.Allocations[1].Allowed);
        Assert.Equal(3700, result.Suspended);
        Assert.Equal(0, PassiveLoss.Calculate(Rules, 150000, rows).Special);
        Assert.Throws<ArgumentException>(() => PassiveLoss.Calculate(Rules, 0, [new(true, 1, -5)]));
        Assert.Throws<ArgumentException>(() => PassiveLoss.Calculate(Rules, 0, [new(true, 1.5m, 0)]));
    }

    [Fact]
    public void LargestRemaindersKeepAllWholeDollarsAndDoNotGiveRentalAllowanceToPartners()
    {
        var result = PassiveLoss.Calculate(Rules, 149999,
            [new(true, -1, 0), new(true, -1, 0), new(false, -2, 0)]);
        Assert.Equal(1, result.Allocations[0].Special);
        Assert.Equal(0, result.Allocations[1].Allowed);
        Assert.Equal(2, result.Allocations[2].Suspended);
    }
}
