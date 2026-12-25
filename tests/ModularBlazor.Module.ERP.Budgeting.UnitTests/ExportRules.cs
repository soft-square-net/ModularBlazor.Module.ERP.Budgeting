using System.IO.Compression;
using ModularBlazor.Module.ERP.Budgeting.UseCases.Budgets;

namespace ModularBlazor.Module.ERP.Budgeting.UnitTests;

public sealed class ExportRules
{
    private static decimal[] Year(decimal each) => [.. Enumerable.Repeat(each, 12)];

    private static BudgetDto Budget() => new(
        7, "HQ", 2027, "Original", "draft", "EGP", 1200m, 120m,
        [new BudgetRowDto("4101", "Service revenue", "إيرادات الخدمات", "Revenue", Year(100m), 1200m), new BudgetRowDto("5110", "Travel", "سفر", "Expense", Year(10m), 120m)],
        Year(100m), Year(10m), DateTimeOffset.UnixEpoch, "ann", null, null, null, null, null, null, false, 1);

    private static ComparisonDto Comparison() => new(
        7, "HQ", 2027, "Original", "approved", "EGP", 3, 90m, 100m,
        [new ComparisonRowDto("5110", "Travel", "سفر", "Expense", Year(10m), Year(0m), 30m, 31m, 1m, 103.3m, "over"),
         new ComparisonRowDto("4101", "Service revenue", "إيرادات الخدمات", "Revenue", Year(100m), Year(0m), 300m, 100m, -200m, 33.3m, "ok")],
        [new ComparisonTotalDto("Revenue", 300m, 100m, -200m, 33.3m, 1200m, 100m), new ComparisonTotalDto("Expense", 30m, 31m, 1m, 103.3m, 120m, 31m)]);

    [Fact]
    public void TheBudgetSheetKeepsRevenueAndExpensesApartAndNumbersAsNumbers()
    {
        var sheet = BudgetSheets.Budget(Budget(), arabic: false).Single();

        sheet.Name.ShouldBe("Budget");
        sheet.Rows[2].Cells[0].ShouldBe("Account");
        sheet.Rows[3].Cells[3].ShouldBe(100m);
        sheet.Rows[^2].Cells.First().ShouldBe("Revenue");
        sheet.Rows[^2].Cells.Last().ShouldBe(1200m);
        sheet.Rows[^1].Cells.First().ShouldBe("Expenses");
        sheet.Rows[^1].Cells.Last().ShouldBe(120m);
    }

    [Fact]
    public void TheArabicBudgetUsesArabicHeadingsAndNames()
    {
        var sheet = BudgetSheets.Budget(Budget(), arabic: true).Single();

        sheet.Rows[2].Cells[0].ShouldBe("الحساب");
        sheet.Rows[4].Cells[1].ShouldBe("سفر");
        sheet.Rows[^1].Cells.First().ShouldBe("المصروفات");
    }

    [Fact]
    public void TheComparisonShowsAStandingForExpensesOnlyAndTotalsApart()
    {
        var sheet = BudgetSheets.Comparison(Comparison(), arabic: false).Single();

        var travel = sheet.Rows.Single(r => r.Cells.FirstOrDefault() as string == "5110");
        var revenue = sheet.Rows.Single(r => r.Cells.FirstOrDefault() as string == "4101");
        travel.Cells[^1].ShouldBe("Over budget");
        revenue.Cells[^1].ShouldBeNull();
        sheet.Rows[^2].Cells[0].ShouldBe("Revenue");
        sheet.Rows[^1].Cells[0].ShouldBe("Expenses");
        sheet.Rows[^1].Cells[7].ShouldBe(120m);
    }

    [Fact]
    public void TheWorkbookIsAZipOfSheetsWithRightToLeftForArabic()
    {
        var bytes = WorkbookWriter.Write(BudgetSheets.Budget(Budget(), arabic: true), rightToLeft: true);

        using var zip = new ZipArchive(new MemoryStream(bytes));
        zip.Entries.Select(e => e.FullName).ShouldContain("xl/worksheets/sheet1.xml");
        using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var xml = reader.ReadToEnd();
        xml.ShouldContain("rightToLeft=\"1\"");
        xml.ShouldContain("<v>1200</v>");
    }
}
