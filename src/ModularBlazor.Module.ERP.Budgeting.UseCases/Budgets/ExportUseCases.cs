using System.Globalization;

namespace ModularBlazor.Module.ERP.Budgeting.UseCases.Budgets;

public sealed record ExportDto(string FileName, byte[] Content);

/// <summary>The two reports as sheets: the budget as written, and the budget against actual. Revenue and expenses are never added together.</summary>
public static class BudgetSheets
{
    private static string Standing(string standing, bool arabic) => standing switch
    {
        "over" => arabic ? "تجاوز الموازنة" : "Over budget",
        "warning" => arabic ? "قريب من الحد" : "Near the limit",
        _ => arabic ? "ضمن الموازنة" : "Within budget"
    };

    private static string TypeName(string type, bool arabic) => type switch
    {
        "Revenue" => arabic ? "الإيرادات" : "Revenue",
        "Expense" => arabic ? "المصروفات" : "Expenses",
        _ => type
    };

    public static IReadOnlyList<Sheet> Budget(BudgetDto b, bool arabic)
    {
        string T(string en, string ar) => arabic ? ar : en;
        var rows = new List<SheetRow>
        {
            new([$"{T("Budget", "الموازنة")} - {b.CompanyCode} - {b.Year} - {b.Name} - {b.Currency}"], true), new([]),
            new([T("Account", "الحساب"), T("Name", "الاسم"), T("Type", "النوع"), .. Enumerable.Range(1, 12).Select(m => (object?)$"{b.Year}-{m:00}"), T("Total", "الإجمالي")], true)
        };
        rows.AddRange(b.Rows.Select(r => new SheetRow([r.AccountCode, arabic ? r.NameAr : r.NameEn, TypeName(r.Type, arabic), .. r.Months.Cast<object?>(), r.Total])));
        rows.Add(new([T("Revenue", "الإيرادات"), null, null, .. b.RevenueMonths.Cast<object?>(), b.RevenueTotal], true));
        rows.Add(new([T("Expenses", "المصروفات"), null, null, .. b.ExpenseMonths.Cast<object?>(), b.ExpenseTotal], true));
        return [new(T("Budget", "الموازنة"), rows)];
    }

    public static IReadOnlyList<Sheet> Comparison(ComparisonDto c, bool arabic)
    {
        string T(string en, string ar) => arabic ? ar : en;
        var rows = new List<SheetRow>
        {
            new([$"{T("Budget against actual", "الموازنة مقابل الفعلي")} - {c.CompanyCode} - {c.Year} - {c.Name} - {c.Currency}"], true),
            new([T("Through month", "حتى شهر"), c.Through], false), new([]),
            new([T("Account", "الحساب"), T("Name", "الاسم"), T("Type", "النوع"), T("Budget so far", "الموازنة حتى تاريخه"), T("Actual so far", "الفعلي حتى تاريخه"),
                T("Difference", "الفرق"), T("Used %", "المستخدم %"), T("Standing", "الحالة")], true)
        };
        rows.AddRange(c.Rows.Select(r => new SheetRow([r.AccountCode, arabic ? r.NameAr : r.NameEn, TypeName(r.Type, arabic), r.BudgetSoFar, r.ActualSoFar, r.Difference, r.PercentUsed,
            r.Type == "Expense" ? Standing(r.Standing, arabic) : null])));
        rows.Add(new([]));
        rows.Add(new([T("Totals", "الإجماليات"), null, null, T("Budget so far", "الموازنة حتى تاريخه"), T("Actual so far", "الفعلي حتى تاريخه"), T("Difference", "الفرق"), T("Used %", "المستخدم %"),
            T("Budget for the year", "موازنة السنة"), T("Actual for the year", "الفعلي للسنة")], true));
        rows.AddRange(c.Totals.Select(t => new SheetRow([TypeName(t.Type, arabic), null, null, t.BudgetSoFar, t.ActualSoFar, t.Difference, t.PercentUsed, t.BudgetYear, t.ActualYear], true)));
        return [new(T("Budget against actual", "الموازنة مقابل الفعلي"), rows)];
    }
}

public sealed record ExportBudgetQuery(string Company, int Id, bool Arabic) : IQuery<Result<ExportDto>>;

public sealed class ExportBudgetHandler(ISender sender) : IQueryHandler<ExportBudgetQuery, Result<ExportDto>>
{
    public async ValueTask<Result<ExportDto>> Handle(ExportBudgetQuery query, CancellationToken ct)
    {
        var found = await sender.Send(new GetBudgetQuery(query.Company, query.Id), ct);
        if (!found.IsSuccess) return found.As<BudgetDto, ExportDto>();
        var b = found.Value;
        return new ExportDto($"budget-{b.CompanyCode}-{b.Year}-{b.Id}.xlsx", WorkbookWriter.Write(BudgetSheets.Budget(b, query.Arabic), query.Arabic));
    }
}

public sealed record ExportComparisonQuery(string Company, int Id, int? Through, bool Arabic) : IQuery<Result<ExportDto>>;

public sealed class ExportComparisonHandler(ISender sender) : IQueryHandler<ExportComparisonQuery, Result<ExportDto>>
{
    public async ValueTask<Result<ExportDto>> Handle(ExportComparisonQuery query, CancellationToken ct)
    {
        var found = await sender.Send(new CompareBudgetQuery(query.Company, query.Id, query.Through), ct);
        if (!found.IsSuccess) return found.As<ComparisonDto, ExportDto>();
        var c = found.Value;
        return new ExportDto($"budget-vs-actual-{c.CompanyCode}-{c.Year}-{c.BudgetId}-m{c.Through.ToString("00", CultureInfo.InvariantCulture)}.xlsx",
            WorkbookWriter.Write(BudgetSheets.Comparison(c, query.Arabic), query.Arabic));
    }
}
