using CSweet.TaxEngine.Calculations;

public class PartnerLossLimitTests
{
    [Theory]
    [InlineData(0, 0, 0, 0, 12000, 0)]
    [InlineData(7000, 2000, 1000, 8000, 4000, 0)]
    [InlineData(14000, 2000, 1000, 12000, 0, 3000)]
    [InlineData(7000, 1000, 8000, 0, 12000, 0)]
    public void OnlyTheCurrentAdmittedLossConsumesOutsideBasis(int opening, int cashIn, int cashOut, int admitted, int held, int closing)
    {
        var limit = PartnerLossLimit.Calculate(12000, opening, cashIn, cashOut);
        Assert.Equal(new PartnerLossLimit(opening + cashIn - cashOut, admitted, held, closing), limit);
    }

    [Fact]
    public void RejectsGainAndInvalidSignsInsteadOfClamping()
    {
        Assert.Null(PartnerLossLimit.Calculate(1000, 200, 100, 301));
        Assert.Null(PartnerLossLimit.Calculate(-1000, 200, 0, 0));
        Assert.Null(PartnerLossLimit.Calculate(1000, 200, 0, -1));
        Assert.Null(PartnerLossLimit.Calculate(1000, decimal.MaxValue, 1, 0));
    }

    [Theory]
    [InlineData(12000, 14000, 480, 0, 480, 0, 11520, 0, 2000)]
    [InlineData(12000, 2000, 480, 0, 480, 0, 1520, 10000, 0)]
    [InlineData(12000, 200, 480, 0, 200, 280, 0, 11520, 0)]
    [InlineData(12000, 0, 480, 0, 0, 480, 0, 11520, 0)]
    [InlineData(480, 500, 480, 0, 480, 0, 0, 0, 20)]
    [InlineData(300, 500, 480, 180, 480, 0, 0, 0, 200)]
    [InlineData(300, 50, 480, 180, 230, 250, 0, 0, 0)]
    [InlineData(300, 200, 0, 0, 0, 0, 200, 100, 0)]
    public void ReclassifiedExpensePrecedesOrdinaryLoss(int loss, int opening, int amount, int income,
        int applied, int excess, int admitted, int held, int closing)
    {
        var result = PartnerLossAdjustment.Calculate(loss, opening, 100, 100, amount);
        Assert.Equal(new PartnerLossAdjustment(income, applied, excess,
            new PartnerLossLimit(admitted + closing, admitted, held, closing)), result);
    }

    [Fact]
    public void AdjustmentDoesNotHideExcessWithdrawalsOrOverflow()
    {
        Assert.Null(PartnerLossAdjustment.Calculate(10, 100, 0, 101, 400));
        Assert.Null(PartnerLossAdjustment.Calculate(10, 100, 0, 0, -1));
        Assert.Null(PartnerLossAdjustment.Calculate(10, decimal.MaxValue, 0, 0, 400));
    }
}
