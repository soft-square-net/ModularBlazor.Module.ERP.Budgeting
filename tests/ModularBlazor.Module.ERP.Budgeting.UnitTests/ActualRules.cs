using ModularBlazor.Module.ERP.Budgeting.Core.ActualAggregate;

namespace ModularBlazor.Module.ERP.Budgeting.UnitTests;

public sealed class ActualRules
{
    [Fact]
    public void ARevenueActualIsCreditsLessDebitsAndAnExpenseDebitsLessCredits()
    {
        ActualBalance.Actual("Revenue", 10m, 110m).ShouldBe(100m);
        ActualBalance.Actual("Expense", 110m, 10m).ShouldBe(100m);
        ActualBalance.Actual("Expense", 0m, 20m).ShouldBe(-20m); // a refund: more credited than debited
    }

    [Theory]
    [InlineData("Asset")]
    [InlineData("Liability")]
    [InlineData("Equity")]
    [InlineData("")]
    public void AnyOtherTypeHasNoActual(string type) => ActualBalance.Actual(type, 5m, 1m).ShouldBeNull();

    [Fact]
    public void ABalanceKeepsItsCleanedKeyAndAddsLater()
    {
        var balance = ActualBalance.Create(" hq ", " 5110 ", 2027, 3, 10m, 0m);

        balance.Add(5m, 2m);

        (balance.CompanyCode, balance.Account, balance.Year, balance.Month, balance.Debit, balance.Credit).ShouldBe(("HQ", "5110", 2027, 3, 15m, 2m));
    }
}
