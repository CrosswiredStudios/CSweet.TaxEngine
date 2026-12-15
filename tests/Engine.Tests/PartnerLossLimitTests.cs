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
}
