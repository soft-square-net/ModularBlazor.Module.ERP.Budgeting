using ModularBlazor.Module.ERP.Budgeting.Core.AccountAggregate;

namespace ModularBlazor.Module.ERP.Budgeting.UnitTests;

public sealed class AccountCopyRules
{
    private static AccountCopy Expense(int version = 1) => AccountCopy.Create("hq", "5110", "Travel", "سفر", "Expense", "5", false, true, false, version);

    [Fact]
    public void ACopyKeepsWhatItWasMadeFromWithTheCodesInUpperCase()
    {
        var a = AccountCopy.Create("hq", " 5110 ", "Travel", "سفر", "Expense", " 5 ", false, true, false, 3);

        (a.CompanyCode, a.Code, a.NameEn, a.Type, a.ParentCode, a.IsGroup, a.IsActive, a.IsRemoved, a.SourceVersion).ShouldBe(("HQ", "5110", "Travel", "Expense", "5", false, true, false, 3));
    }

    [Fact]
    public void ANewerVersionReplacesTheValuesAndAnOlderOrTheSameOneChangesNothing()
    {
        var a = Expense(2);

        a.Apply("Old", "قديم", "Asset", null, true, false, true, 2).ShouldBeFalse();
        a.Apply("Old", "قديم", "Asset", null, true, false, true, 1).ShouldBeFalse();
        (a.NameEn, a.Type, a.IsGroup).ShouldBe(("Travel", "Expense", false));

        a.Apply("Travel and stay", "سفر وإقامة", "Expense", "51", false, true, false, 3).ShouldBeTrue();
        (a.NameEn, a.ParentCode, a.SourceVersion).ShouldBe(("Travel and stay", "51", 3));
    }

    [Theory]
    [InlineData("Expense", false, true, false, true)]
    [InlineData("Revenue", false, true, false, true)]
    [InlineData("Asset", false, true, false, false)]
    [InlineData("Equity", false, true, false, false)]
    [InlineData("Expense", true, true, false, false)]
    [InlineData("Expense", false, false, false, false)]
    [InlineData("Expense", false, true, true, false)]
    public void OnlyARevenueOrExpenseLeafThatIsActiveAndNotRemovedTakesABudget(string type, bool group, bool active, bool removed, bool expected) =>
        AccountCopy.Create("HQ", "X1", "x", "x", type, null, group, active, removed, 1).CanBeBudgeted.ShouldBe(expected);
}
