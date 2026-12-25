namespace ModularBlazor.Module.ERP.Budgeting.Core.BudgetAggregate;

/// <summary>How an account stands against its budget so far.</summary>
public enum Standing
{
    /// <summary>Nothing to warn about (an expense under the warning limit, or any revenue).</summary>
    Ok,

    /// <summary>An expense at or over the warning percent of its budget so far, not yet over the budget.</summary>
    Warning,

    /// <summary>An expense over the budget so far (or spent with nothing budgeted).</summary>
    Over
}

/// <summary>One account's comparison. Amounts are twelve months, January first; "so far" is year to date through the chosen month.</summary>
public sealed record ComparisonRow(
    string AccountCode, string Type, IReadOnlyList<decimal> Budget, IReadOnlyList<decimal> Actual,
    decimal BudgetSoFar, decimal ActualSoFar, decimal Difference, decimal? PercentUsed, Standing Standing);

/// <summary>
/// Budget against actual, per account. The difference is always "actual minus budget so far", so over zero means: an expense overspent, revenue ahead of plan. Standing
/// only warns about expenses: an expense at or over <c>warnPercent</c> of its budget so far is a warning, over <c>overPercent</c> is over (spending with nothing
/// budgeted is over). Revenue is never a warning; falling short of a revenue budget shows in the difference and percent.
/// </summary>
public static class BudgetComparison
{
    public static ComparisonRow Row(string account, string type, IReadOnlyList<decimal> budget, IReadOnlyList<decimal> actual, int through, decimal warnPercent, decimal overPercent)
    {
        if (through is < 1 or > Budget.Months) throw new DomainException("The month is 1 to 12.");
        var budgetSoFar = budget.Take(through).Sum();
        var actualSoFar = actual.Take(through).Sum();
        decimal? percent = budgetSoFar > 0 ? decimal.Round(actualSoFar * 100m / budgetSoFar, 1, MidpointRounding.AwayFromZero) : null;
        var standing = Standing.Ok;
        if (type == "Expense")
        {
            if (budgetSoFar == 0) standing = actualSoFar > 0 ? Standing.Over : Standing.Ok;
            else if (actualSoFar * 100m > budgetSoFar * overPercent) standing = Standing.Over;
            else if (actualSoFar * 100m >= budgetSoFar * warnPercent) standing = Standing.Warning;
        }
        return new ComparisonRow(account, type, budget, actual, budgetSoFar, actualSoFar, actualSoFar - budgetSoFar, percent, standing);
    }
}
