using ModularBlazor.Module.ERP.Budgeting.Core.AccountAggregate;
using ModularBlazor.Module.ERP.Budgeting.Core.BudgetAggregate;

namespace ModularBlazor.Module.ERP.Budgeting.UnitTests;

public sealed class BudgetRules
{
    private static readonly DateTimeOffset Now = new(2027, 3, 15, 9, 0, 0, TimeSpan.Zero);

    private static readonly List<AccountCopy> Accounts =
    [
        AccountCopy.Create("HQ", "5110", "Travel", "سفر", "Expense", "5", false, true, false, 1),
        AccountCopy.Create("HQ", "4101", "Service revenue", "إيرادات", "Revenue", "4", false, true, false, 1),
        AccountCopy.Create("HQ", "1101", "Cash", "نقدية", "Asset", null, false, true, false, 1),
        AccountCopy.Create("HQ", "5", "Expenses", "مصروفات", "Expense", null, true, true, false, 1),
    ];

    private static decimal[] Year(decimal each) => [.. Enumerable.Repeat(each, 12)];

    private static Budget Draft(params (string Code, decimal Each)[] rows)
    {
        var b = Budget.Create("hq", 2027, "Original", "EGP", "ann", Now);
        b.Edit("Original", [.. rows.Select(r => new BudgetRowDetails(r.Code, Year(r.Each)))], Accounts);
        return b;
    }

    [Fact]
    public void ABudgetHasACompanyYearNameAndCurrencyAndStartsAsADraft()
    {
        var b = Budget.Create("hq", 2027, " Original ", "EGP", "ann", Now);

        (b.CompanyCode, b.Year, b.Name, b.Currency, b.Status, b.CreatedBy, b.Total, b.Version).ShouldBe(("HQ", 2027, "Original", "EGP", BudgetStatus.Draft, "ann", 0m, 0));
    }

    [Theory]
    [InlineData(1999)]
    [InlineData(2101)]
    public void AYearOutsideTheRangeIsRefused(int year) =>
        Should.Throw<DomainException>(() => Budget.Create("HQ", year, "Original", "EGP", null, Now)).Message.ShouldContain("year");

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void ABudgetNeedsAName(string? name) =>
        Should.Throw<DomainException>(() => Budget.Create("HQ", 2027, name, "EGP", null, Now)).Message.ShouldContain("name");

    [Fact]
    public void RowsBecomeNonZeroLinesAndComeBackAsRowsInAccountOrder()
    {
        var b = Budget.Create("HQ", 2027, "Original", "EGP", "ann", Now);
        var months = new decimal[12];
        months[0] = 100m; months[11] = 50.5m;

        b.Edit("Original", [new("5110", months), new("4101", Year(10m)), new("4101".Replace("4101", "5"), new decimal[12])], Accounts.Where(a => a.Code != "5").Concat([AccountCopy.Create("HQ", "5", "x", "x", "Expense", null, false, true, false, 1)]).ToList());

        b.Lines.Count.ShouldBe(14); // 2 + 12; the all-zero row left no line
        b.Total.ShouldBe(150.5m + 120m);
        var rows = b.Rows;
        rows.Select(r => r.AccountCode).ShouldBe(["4101", "5110"]);
        rows[1].Months[0].ShouldBe(100m);
        rows[1].Months[11].ShouldBe(50.5m);
        b.Version.ShouldBe(1);
    }

    [Fact]
    public void OnlyBudgetableAccountsAreAccepted()
    {
        var b = Budget.Create("HQ", 2027, "Original", "EGP", "ann", Now);

        Should.Throw<DomainException>(() => b.Edit("Original", [new("1101", Year(1m))], Accounts)).Message.ShouldContain("1101");  // an asset
        Should.Throw<DomainException>(() => b.Edit("Original", [new("5", Year(1m))], Accounts)).Message.ShouldContain("not a revenue or expense");  // a group
        Should.Throw<DomainException>(() => b.Edit("Original", [new("9999", Year(1m))], Accounts)).Message.ShouldContain("9999");  // unknown
    }

    [Fact]
    public void ADuplicateAccountAWrongMonthCountAndBadAmountsAreRefused()
    {
        var b = Budget.Create("HQ", 2027, "Original", "EGP", "ann", Now);

        Should.Throw<DomainException>(() => b.Edit("Original", [new("5110", Year(1m)), new("5110", Year(2m))], Accounts)).Message.ShouldContain("twice");
        Should.Throw<DomainException>(() => b.Edit("Original", [new("5110", [1m, 2m])], Accounts)).Message.ShouldContain("12 months");
        Should.Throw<DomainException>(() => b.Edit("Original", [new("5110", [.. Year(1m).Select((x, i) => i == 3 ? -1m : x)])], Accounts)).Message.ShouldContain("month 4");
        Should.Throw<DomainException>(() => b.Edit("Original", [new("5110", [.. Year(1m).Select((x, i) => i == 0 ? 1.234m : x)])], Accounts)).Message.ShouldContain("two decimals");
    }

    [Fact]
    public void AFailedEditChangesNothing()
    {
        var b = Draft(("5110", 10m));
        var version = b.Version;

        Should.Throw<DomainException>(() => b.Edit("Renamed", [new("1101", Year(1m))], Accounts));

        (b.Name, b.Total, b.Version).ShouldBe(("Original", 120m, version));
    }

    [Fact]
    public void ASecondPersonApprovesAndTheSubmitterCannot()
    {
        var b = Draft(("5110", 10m));
        b.Submit("ann", Now, Accounts);

        Should.Throw<DomainException>(() => b.Approve("ann", Now)).Message.ShouldContain("cannot approve");
        Should.Throw<DomainException>(() => b.Reject("because", "ann", Now)).Message.ShouldContain("cannot reject");
        b.Approve("bob", Now);

        (b.Status, b.DecidedBy).ShouldBe((BudgetStatus.Approved, "bob"));
        Should.Throw<DomainException>(() => b.Edit("Original", [], Accounts)).Message.ShouldContain("Only a draft");
        Should.Throw<DomainException>(b.EnsureDeletable).Message.ShouldContain("Only a draft");
    }

    [Fact]
    public void ARejectionNeedsAReasonAndTheBudgetCanBeReopenedAndSubmittedAgain()
    {
        var b = Draft(("5110", 10m));
        b.Submit("ann", Now, Accounts);

        Should.Throw<DomainException>(() => b.Reject(" ", "bob", Now)).Message.ShouldContain("reason");
        b.Reject("Too high", "bob", Now);
        b.RejectedReason.ShouldBe("Too high");
        b.Reopen();
        b.Submit("ann", Now, Accounts);

        (b.Status, b.RejectedReason, b.DecidedBy).ShouldBe((BudgetStatus.Submitted, null, null));
    }

    [Fact]
    public void AnEmptyBudgetIsNotSubmittedAndNeitherIsOneWithAnAccountFinanceSwitchedOff()
    {
        Should.Throw<DomainException>(() => Draft().Submit("ann", Now, Accounts)).Message.ShouldContain("at least one amount");

        var b = Draft(("5110", 10m));
        var switchedOff = new List<AccountCopy> { AccountCopy.Create("HQ", "5110", "Travel", "سفر", "Expense", "5", false, false, false, 1) };
        Should.Throw<DomainException>(() => b.Submit("ann", Now, switchedOff)).Message.ShouldContain("5110");
        b.Status.ShouldBe(BudgetStatus.Draft);
    }

    [Fact]
    public void ACopyScalesRoundsAndNamesItsSourceWhateverTheSourcesStatus()
    {
        var source = Draft(("5110", 10m), ("4101", 0.05m));
        source.Submit("ann", Now, Accounts);
        source.Approve("bob", Now);

        var copy = source.CopyTo(2028, "Plan", 110m, "carl", Now);

        (copy.Year, copy.Name, copy.Status, copy.CopiedFrom, copy.CreatedBy).ShouldBe((2028, "Plan", BudgetStatus.Draft, "2027 Original", "carl"));
        copy.Rows.Single(r => r.AccountCode == "5110").Months.ShouldAllBe(m => m == 11m);
        copy.Rows.Single(r => r.AccountCode == "4101").Months.ShouldAllBe(m => m == 0.06m); // 0.055 rounds away from zero
        source.Total.ShouldBe(120.6m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1001)]
    public void ACopyPercentOutsideTheRangeIsRefused(int percent) =>
        Should.Throw<DomainException>(() => Draft(("5110", 1m)).CopyTo(2028, "Plan", percent, null, Now)).Message.ShouldContain("percent");
}
