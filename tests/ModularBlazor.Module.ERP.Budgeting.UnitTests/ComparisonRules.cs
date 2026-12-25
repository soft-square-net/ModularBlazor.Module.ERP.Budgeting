using ModularBlazor.Module.ERP.Budgeting.Core.BudgetAggregate;

namespace ModularBlazor.Module.ERP.Budgeting.UnitTests;

public sealed class ComparisonRules
{
    private static decimal[] Year(decimal each) => [.. Enumerable.Repeat(each, 12)];

    private static decimal[] Months(params decimal[] first) => [.. first, .. new decimal[12 - first.Length]];

    private static ComparisonRow Expense(decimal[] budget, decimal[] actual, int through = 12) => BudgetComparison.Row("5110", "Expense", budget, actual, through, 90m, 100m);

    [Fact]
    public void TheYearToDateAddsOnlyTheMonthsUpToTheChosenOne()
    {
        var row = Expense(Year(100m), Months(80m, 90m, 500m), through: 2);

        (row.BudgetSoFar, row.ActualSoFar, row.Difference, row.PercentUsed).ShouldBe((200m, 170m, -30m, 85m));
        row.Standing.ShouldBe(Standing.Ok);
    }

    [Theory]
    [InlineData(89.9, Standing.Ok)]
    [InlineData(90, Standing.Warning)]
    [InlineData(100, Standing.Warning)]
    [InlineData(100.01, Standing.Over)]
    public void AnExpenseWarnsAtTheWarningPercentAndIsOverOnlyAboveTheOverPercent(double percent, Standing expected) =>
        Expense(Year(100m), Months((decimal)percent), through: 1).Standing.ShouldBe(expected, $"{percent}% of 100");

    [Fact]
    public void SpendingWithNothingBudgetedIsOverAndNothingSpentIsFine()
    {
        var spent = Expense(new decimal[12], Months(5m));
        var idle = Expense(new decimal[12], new decimal[12]);

        (spent.Standing, spent.PercentUsed).ShouldBe((Standing.Over, null));
        (idle.Standing, idle.PercentUsed).ShouldBe((Standing.Ok, null));
    }

    [Fact]
    public void RevenueNeverWarnsEvenWhenFarAheadOrBehind()
    {
        var ahead = BudgetComparison.Row("4101", "Revenue", Year(100m), Months(500m), 12, 90m, 100m);
        var behind = BudgetComparison.Row("4101", "Revenue", Year(100m), new decimal[12], 12, 90m, 100m);

        ahead.Standing.ShouldBe(Standing.Ok);
        behind.Standing.ShouldBe(Standing.Ok);
        (ahead.Difference, behind.Difference).ShouldBe((-700m, -1200m));
        behind.PercentUsed.ShouldBe(0m);
    }

    [Fact]
    public void ThePercentIsRoundedToOneDecimalAwayFromZeroAndTheLimitsAreSettable()
    {
        var row = BudgetComparison.Row("5110", "Expense", Months(3m), Months(1m), 1, 30m, 50m);

        row.PercentUsed.ShouldBe(33.3m);
        row.Standing.ShouldBe(Standing.Warning); // 33.3% is over a 30% warning but not over 50%
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void AMonthOutsideOneToTwelveIsRefused(int through) =>
        Should.Throw<DomainException>(() => Expense(Year(1m), Year(1m), through)).Message.ShouldContain("1 to 12");
}
