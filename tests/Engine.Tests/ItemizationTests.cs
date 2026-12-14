using CSweet.TaxEngine.Calculations;

namespace Engine.Tests;

public sealed class ItemizationTests
{
    private readonly ItemizationRules _rules = new(.075m, 40000, 500000, .6m, .5m, .02m);
    private readonly ItemizedExpenses _costs = new(10000, 8200, 31000, 500, 12000, 2000);

    [Fact]
    public void SeparateLimitsAndRoundingAreDrivenByTheEdition()
    {
        var result = Itemization.Calculate(_rules, _costs, 100020, 1800, 252203);
        Assert.Equal(new ItemizationResult(7502, 2498, 10000, 41500, 40000, 56498, 47998, 2000, 0), result);
        var next = Itemization.Calculate(_rules with { SaltLimit = 50000, MedicalFloor = .1m },
            _costs, 100020, 1800, 252203);
        Assert.Equal(55500, next.FederalTotal);
        Assert.Equal(45500, next.CaliforniaTotal);
        Assert.Equal(0, next.CaliforniaAddition);
    }

    [Fact]
    public void CaliforniaAppliesTheMiscellaneousFloorToPersonalFeesOnly()
    {
        var costs = _costs with { TaxPreparationFees = 2001 };
        var result = Itemization.Calculate(_rules, costs, 100025, 1800, 252203);
        Assert.Equal(2001, result.CaliforniaMiscThreshold);
        Assert.Equal(0, result.CaliforniaMiscAllowed);
        var changed = Itemization.Calculate(_rules with { CaliforniaMiscFloor = .01m }, costs, 100025, 1800, 252203);
        Assert.Equal(result.FederalTotal, changed.FederalTotal);
        Assert.Equal(result.CaliforniaTotal + 1001, changed.CaliforniaTotal);
    }

    [Fact]
    public void RequireSeparateReviewBeforeApplyingUnsupportedLimits()
    {
        var atLimit = _costs with { CashGifts = 60000 };
        Assert.Equal(60000 + 1000 + 40000 + 12000, Itemization.Calculate(_rules, atLimit, 120000, 1800, 120000).FederalTotal);
        Assert.Throws<InvalidDataException>(() => Itemization.Calculate(_rules, atLimit with {CashGifts=60001}, 120000, 1800, 120000));
        Assert.Throws<InvalidDataException>(() => Itemization.Calculate(_rules, _costs, 120001, 1800, 120000));
        Assert.Throws<InvalidDataException>(() => Itemization.Calculate(_rules, _costs, 500001, 1800, 600000));
        Assert.Throws<InvalidDataException>(() => Itemization.Calculate(_rules, _costs with {Medical=-1}, 120000, 1800, 120000));
        Assert.Throws<InvalidDataException>(() => Itemization.Calculate(_rules, _costs, 120000, 1800.01m, 120000));
    }
}
