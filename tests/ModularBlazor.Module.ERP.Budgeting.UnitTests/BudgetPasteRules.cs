using ModularBlazor.Module.ERP.Budgeting.Core.BudgetAggregate;

namespace ModularBlazor.Module.ERP.Budgeting.UnitTests;

public sealed class BudgetPasteRules
{
    private static string Line(string code, params object[] cells) => code + "\t" + string.Join("\t", cells);

    [Fact]
    public void ALineWithTwelveMonthsIsOneRow()
    {
        var rows = BudgetPaste.Parse(Line("5110", 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12.5m));

        var row = rows.ShouldHaveSingleItem();
        row.AccountCode.ShouldBe("5110");
        row.Months.ShouldBe([1m, 2m, 3m, 4m, 5m, 6m, 7m, 8m, 9m, 10m, 11m, 12.5m]);
    }

    [Fact]
    public void ALineWithOneAmountIsSpreadOverTwelveMonthsAndTheLastTakesTheRounding()
    {
        var row = BudgetPaste.Parse("5110\t1000").Single();

        row.Months.Take(11).ShouldAllBe(m => m == 83.33m);
        row.Months[11].ShouldBe(83.37m);
        row.Months.Sum().ShouldBe(1000m);
    }

    [Fact]
    public void AHeadingLineIsSkippedAndEmptyLinesAndCellsAreZero()
    {
        var rows = BudgetPaste.Parse("Account\tJan\tFeb\tMar\tApr\tMay\tJun\tJul\tAug\tSep\tOct\tNov\tDec\r\n\r\n5110\t5\t\t\t\t\t\t\t\t\t\t\t7\r\n4101\t12000\r\n");

        rows.Select(r => r.AccountCode).ShouldBe(["5110", "4101"]);
        rows[0].Months[0].ShouldBe(5m);
        rows[0].Months[1].ShouldBe(0m);
        rows[0].Months[11].ShouldBe(7m);
    }

    [Fact]
    public void ThousandsCommasSpacesAndArabicIndicDigitsAreRead()
    {
        var row = BudgetPaste.Parse("5110\t1,200.50").Single();
        row.Months.Sum().ShouldBe(1200.5m);

        var arabic = BudgetPaste.Parse("5110\t\u0661\u0662\u0660\u0660").Single();
        arabic.Months.Sum().ShouldBe(1200m);

        BudgetPaste.Parse("5110\t 1 200 ").Single().Months.Sum().ShouldBe(1200m);
    }

    [Fact]
    public void ACodeIsUpperCasedAndTheErrorsNameTheLine()
    {
        BudgetPaste.Parse("5110.a\t12").Single().AccountCode.ShouldBe("5110.A");

        Should.Throw<DomainException>(() => BudgetPaste.Parse("5110\t1\t2\t3")).Message.ShouldContain("Line 1");
        Should.Throw<DomainException>(() => BudgetPaste.Parse("5110\t12\n5111")).Message.ShouldContain("Line 2");
        Should.Throw<DomainException>(() => BudgetPaste.Parse("5110\t12\n5111\tabc")).Message.ShouldContain("'abc'");
        Should.Throw<DomainException>(() => BudgetPaste.Parse("5 110\t12")).Message.ShouldContain("account code");
    }

    [Fact]
    public void NothingPastedGivesNoRows()
    {
        BudgetPaste.Parse(null).ShouldBeEmpty();
        BudgetPaste.Parse("  \n\n").ShouldBeEmpty();
    }
}
