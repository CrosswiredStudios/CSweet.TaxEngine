using CSweet.TaxEngine.Calculations;

public class MemberDeductionTests
{
    [Fact]
    public void OneScheduleSeDeductionIsConservedAndUsesGrossIncome()
    {
        Assert.Equal(new[] { 946, 1103 }, MemberDeduction.Allocate(2049, [18000, 21000]));
        Assert.Equal(new[] { 1025, 1024 }, MemberDeduction.Allocate(2049, [18000, 18000]));
        Assert.Equal(new[] { 0, 3, 2, 2 }, MemberDeduction.Allocate(7, [0, 2, 2, 2]));
        Assert.Equal(new[] { 0, 0 }, MemberDeduction.Allocate(0, [7, 9]));
        Assert.Equal(new[] { 1073741824, 1073741823 },
            MemberDeduction.Allocate(int.MaxValue, [int.MaxValue, int.MaxValue]));
    }

    [Fact]
    public void MissingAndNegativeAllocationsNeedReview()
    {
        Assert.Null(MemberDeduction.Allocate(20, []));
        Assert.Null(MemberDeduction.Allocate(20, [0, 0]));
        Assert.Null(MemberDeduction.Allocate(20, [15, -1]));
        Assert.Null(MemberDeduction.Allocate(-1, [15, 27]));
    }
}
