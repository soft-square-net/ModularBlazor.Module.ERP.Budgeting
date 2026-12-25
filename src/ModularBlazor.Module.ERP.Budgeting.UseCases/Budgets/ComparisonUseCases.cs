using Microsoft.Extensions.Options;
using ModularBlazor.Module.ERP.Budgeting.Core.AccountAggregate;
using ModularBlazor.Module.ERP.Budgeting.Core.ActualAggregate;
using ModularBlazor.Module.ERP.Budgeting.Core.BudgetAggregate;

namespace ModularBlazor.Module.ERP.Budgeting.UseCases.Budgets;

public sealed record ComparisonRowDto(
    string AccountCode, string NameEn, string NameAr, string Type, IReadOnlyList<decimal> Budget, IReadOnlyList<decimal> Actual, decimal BudgetSoFar, decimal ActualSoFar,
    decimal Difference, decimal? PercentUsed, string Standing);

/// <summary>Revenue or expenses added up over the accounts: so far (through the month) and for the whole year.</summary>
public sealed record ComparisonTotalDto(string Type, decimal BudgetSoFar, decimal ActualSoFar, decimal Difference, decimal? PercentUsed, decimal BudgetYear, decimal ActualYear);

/// <summary>A budget against what Finance posted in its year, through <c>Through</c> (1 to 12). Revenue and expense are summed apart.</summary>
public sealed record ComparisonDto(
    int BudgetId, string CompanyCode, int Year, string Name, string Status, string Currency, int Through, decimal WarningPercent, decimal OverPercent,
    IReadOnlyList<ComparisonRowDto> Rows, IReadOnlyList<ComparisonTotalDto> Totals);

/// <param name="Through">The month the year to date runs to; none means this month for a budget of the current year, December for any other year.</param>
public sealed record CompareBudgetQuery(string Company, int Id, int? Through) : IQuery<Result<ComparisonDto>>;

public sealed class CompareBudgetHandler(
    IReadRepository<Budget> budgets, IReadRepository<ActualBalance> balances, IReadRepository<AccountCopy> accounts, IOptions<BudgetingOptions> options, TimeProvider clock)
    : IQueryHandler<CompareBudgetQuery, Result<ComparisonDto>>
{
    public async ValueTask<Result<ComparisonDto>> Handle(CompareBudgetQuery query, CancellationToken ct)
    {
        var company = query.Company.Trim().ToUpperInvariant();
        var budget = await budgets.FirstOrDefaultAsync(new BudgetByIdSpec(company, query.Id), ct);
        if (budget is null) return Result<ComparisonDto>.NotFound($"There is no budget {query.Id} in {query.Company}.");
        var today = clock.GetUtcNow();
        var through = query.Through ?? (budget.Year == today.Year ? today.Month : 12);
        if (through is < 1 or > 12) return Result<ComparisonDto>.Invalid(new ValidationError("through", "The month is 1 to 12."));

        var chart = (await accounts.ListAsync(new AccountCopiesSpec(company, null, false, 20_000), ct)).ToDictionary(a => a.Code);
        var posted = (await balances.ListAsync(new ActualBalancesOfYearSpec(company, budget.Year), ct)).GroupBy(b => b.Account).ToDictionary(g => g.Key, g => g.ToList());
        var budgeted = budget.Rows.ToDictionary(r => r.AccountCode);
        var (warn, over) = (options.Value.WarningPercent, options.Value.OverPercent);

        // Every account that has a budget or an actual (and a type the copy knows): an account with spending and no budget is a row too, shown as over.
        var rows = new List<ComparisonRowDto>();
        foreach (var code in budgeted.Keys.Union(posted.Keys).OrderBy(c => c, StringComparer.Ordinal))
        {
            if (!chart.TryGetValue(code, out var account) || account.Type is not ("Revenue" or "Expense")) continue;
            var plan = budgeted.TryGetValue(code, out var b) ? b.Months : new decimal[12];
            var actual = new decimal[12];
            foreach (var p in posted.GetValueOrDefault(code) ?? []) actual[p.Month - 1] = ActualBalance.Actual(account.Type, p.Debit, p.Credit) ?? 0m;
            var row = BudgetComparison.Row(code, account.Type, plan, actual, through, warn, over);
            rows.Add(new ComparisonRowDto(code, account.NameEn, account.NameAr, account.Type, plan, actual, row.BudgetSoFar, row.ActualSoFar, row.Difference, row.PercentUsed, row.Standing.ToString().ToLowerInvariant()));
        }

        var totals = new[] { "Revenue", "Expense" }.Select(type =>
        {
            var of = rows.Where(r => r.Type == type).ToList();
            var (planSoFar, actualSoFar) = (of.Sum(r => r.BudgetSoFar), of.Sum(r => r.ActualSoFar));
            return new ComparisonTotalDto(type, planSoFar, actualSoFar, actualSoFar - planSoFar,
                planSoFar > 0 ? decimal.Round(actualSoFar * 100m / planSoFar, 1, MidpointRounding.AwayFromZero) : null, of.Sum(r => r.Budget.Sum()), of.Sum(r => r.Actual.Sum()));
        }).ToList();

        return new ComparisonDto(budget.Id, budget.CompanyCode, budget.Year, budget.Name, BudgetWords.Name(budget.Status), budget.Currency, through, warn, over, rows, totals);
    }
}
