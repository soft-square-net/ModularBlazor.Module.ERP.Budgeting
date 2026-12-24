using ModularBlazor.Module.ERP.Budgeting.Core.AccountAggregate;

namespace ModularBlazor.Module.ERP.Budgeting.Core.BudgetAggregate;

public enum BudgetStatus
{
    /// <summary>Being written; whoever may write budgets changes it.</summary>
    Draft,

    /// <summary>Handed in and waiting for a second person.</summary>
    Submitted,

    /// <summary>Approved by someone other than the person who submitted it; locked. A revision is a new budget (a copy).</summary>
    Approved,

    /// <summary>Turned down with a reason; may be reopened as a draft.</summary>
    Rejected
}

/// <summary>One account's twelve months as typed: January first.</summary>
public sealed record BudgetRowDetails(string AccountCode, IReadOnlyList<decimal> Months);

/// <summary>One non-zero cell of a budget: an account in a month.</summary>
public sealed class BudgetLine
{
    private BudgetLine() { } // EF Core

    internal BudgetLine(string accountCode, int month, decimal amount) => (AccountCode, Month, Amount) = (accountCode, month, amount);

    public int Id { get; private set; }
    public string AccountCode { get; private set; } = "";

    /// <summary>1 (January) to 12.</summary>
    public int Month { get; private set; }

    public decimal Amount { get; private set; }
}

/// <summary>
/// A company's budget for one year, under a name (its version: Original, Revised ...): an amount per revenue or expense account and month, in the company's currency.
/// Draft, Submitted, then Approved by someone other than the person who submitted it (or Rejected with a reason, which may be reopened). Approved is locked: a revision is
/// a copy under a new name. The year is the calendar year (its months are 1 to 12). A budget books nothing in Finance.
/// </summary>
public sealed class Budget : AggregateRoot<int>, ITenantOwned
{
    public const int MaxRows = 500;
    public const int Months = 12;

    private readonly List<BudgetLine> _lines = [];

    private Budget() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public int Year { get; private set; }
    public string Name { get; private set; } = "";
    public string Currency { get; private set; } = "";
    public BudgetStatus Status { get; private set; }
    public IReadOnlyList<BudgetLine> Lines => _lines;
    public decimal Total => _lines.Sum(l => l.Amount);

    public DateTimeOffset CreatedAt { get; private set; }
    public string? CreatedBy { get; private set; }
    public DateTimeOffset? SubmittedAt { get; private set; }
    public string? SubmittedBy { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public string? DecidedBy { get; private set; }

    /// <summary>Why a rejected budget was turned down.</summary>
    public string? RejectedReason { get; private set; }

    /// <summary>The budget this one was copied from, as "year name" (for people to read; not a link).</summary>
    public string? CopiedFrom { get; private set; }

    public int Version { get; private set; }

    /// <summary>The lines as one row per account (by code), twelve months each.</summary>
    public IReadOnlyList<BudgetRowDetails> Rows => [.. _lines.GroupBy(l => l.AccountCode).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g =>
    {
        var months = new decimal[Months];
        foreach (var l in g) months[l.Month - 1] = l.Amount;
        return new BudgetRowDetails(g.Key, months);
    })];

    public static Budget Create(string companyCode, int year, string? name, string currency, string? user, DateTimeOffset at) => new()
    {
        CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), Year = Rules.Year(year), Name = Rules.BudgetName(name), Currency = currency,
        CreatedAt = at, CreatedBy = Rules.Text(user, 100, "user")
    };

    /// <summary>
    /// A new draft with this budget's amounts, each scaled by <paramref name="percent"/> (100 keeps them; 110 adds a tenth) and rounded to two decimals. The accounts are not
    /// checked here: they are when the copy is submitted.
    /// </summary>
    public Budget CopyTo(int year, string? name, decimal percent, string? user, DateTimeOffset at)
    {
        if (percent is <= 0 or > 1000) throw new DomainException("The percent is more than 0 and at most 1000.");
        var copy = Create(CompanyCode, year, name, Currency, user, at);
        copy.CopiedFrom = $"{Year} {Name}";
        foreach (var l in _lines)
        {
            var amount = decimal.Round(l.Amount * percent / 100m, 2, MidpointRounding.AwayFromZero);
            if (amount > 0) copy._lines.Add(new BudgetLine(l.AccountCode, l.Month, amount));
        }
        return copy;
    }

    /// <summary>
    /// Changes a draft or rejected-and-reopened budget: its name and all its rows. Each account must be one of <paramref name="accounts"/> that can take a budget; a month is an
    /// amount with at most two decimals, not negative; a row of zeros is dropped.
    /// </summary>
    public void Edit(string? name, IReadOnlyList<BudgetRowDetails> rows, IReadOnlyCollection<AccountCopy> accounts)
    {
        if (Status != BudgetStatus.Draft) throw new DomainException("Only a draft budget can be changed.");
        if (rows.Count > MaxRows) throw new DomainException($"A budget has at most {MaxRows} accounts.");
        var nameText = Rules.BudgetName(name);
        var built = new List<BudgetLine>();
        var seen = new HashSet<string>();
        foreach (var (row, index) in rows.Select((r, i) => (r, i + 1)))
        {
            var code = Rules.AccountCode(row.AccountCode);
            if (!seen.Add(code)) throw new DomainException($"Row {index}: the account {code} is there twice.");
            if (accounts.FirstOrDefault(a => a.Code == code) is not { CanBeBudgeted: true })
                throw new DomainException($"Row {index}: {code} is not a revenue or expense account that can take a budget.");
            if (row.Months.Count != Months) throw new DomainException($"Row {index}: a row has {Months} months.");
            for (var m = 0; m < Months; m++)
            {
                Rules.Money(row.Months[m], $"amount of {code} in month {m + 1}");
                if (row.Months[m] > 0) built.Add(new BudgetLine(code, m + 1, row.Months[m]));
            }
        }
        Name = nameText;
        _lines.Clear();
        _lines.AddRange(built);
        Version++;
    }

    /// <summary>Hands the draft in. Every account still has to take a budget (a copy may hold one Finance has since switched off).</summary>
    public void Submit(string? user, DateTimeOffset at, IReadOnlyCollection<AccountCopy> accounts)
    {
        if (Status != BudgetStatus.Draft) throw new DomainException("Only a draft budget is submitted.");
        if (_lines.Count == 0) throw new DomainException("A budget needs at least one amount.");
        foreach (var code in _lines.Select(l => l.AccountCode).Distinct().OrderBy(c => c, StringComparer.Ordinal))
            if (accounts.FirstOrDefault(a => a.Code == code) is not { CanBeBudgeted: true })
                throw new DomainException($"The account {code} can no longer take a budget; remove it from the budget first.");
        (Status, SubmittedAt, SubmittedBy, RejectedReason) = (BudgetStatus.Submitted, at, Rules.Text(user, 100, "user"), null);
        Version++;
    }

    /// <summary>The person who submitted the budget cannot approve it.</summary>
    public void Approve(string? user, DateTimeOffset at)
    {
        if (Status != BudgetStatus.Submitted) throw new DomainException("Only a submitted budget is approved.");
        if (user is not null && user == SubmittedBy) throw new DomainException("The person who submitted the budget cannot approve it.");
        (Status, DecidedAt, DecidedBy) = (BudgetStatus.Approved, at, Rules.Text(user, 100, "user"));
        Version++;
    }

    public void Reject(string? reason, string? user, DateTimeOffset at)
    {
        if (Status != BudgetStatus.Submitted) throw new DomainException("Only a submitted budget is rejected.");
        if (user is not null && user == SubmittedBy) throw new DomainException("The person who submitted the budget cannot reject it.");
        var text = Rules.Text(reason, Rules.ReasonMaxLength, "reason") ?? throw new DomainException("A rejection needs a reason.");
        (Status, DecidedAt, DecidedBy, RejectedReason) = (BudgetStatus.Rejected, at, Rules.Text(user, 100, "user"), text);
        Version++;
    }

    /// <summary>A rejected budget goes back to a draft to be corrected and submitted again.</summary>
    public void Reopen()
    {
        if (Status != BudgetStatus.Rejected) throw new DomainException("Only a rejected budget is reopened.");
        (Status, SubmittedAt, SubmittedBy, DecidedAt, DecidedBy) = (BudgetStatus.Draft, null, null, null, null);
        Version++;
    }

    public void EnsureDeletable()
    {
        if (Status != BudgetStatus.Draft) throw new DomainException("Only a draft budget is deleted; a submitted, approved or rejected budget is kept.");
    }
}

public sealed class BudgetByIdSpec : SingleResultSpecification<Budget>
{
    public BudgetByIdSpec(string company, int id, bool withLines = true)
    {
        Query.Where(b => b.CompanyCode == company && b.Id == id);
        if (withLines) Query.Include(b => b.Lines);
    }
}

/// <summary>The budget of a company, year and name (names compare without regard to case); for refusing a second one.</summary>
public sealed class BudgetByNameSpec : SingleResultSpecification<Budget>
{
    public BudgetByNameSpec(string company, int year, string name)
    {
        var lower = name.Trim().ToLower();
        Query.Where(b => b.CompanyCode == company && b.Year == year && b.Name.ToLower() == lower).AsNoTracking();
    }
}

public sealed class BudgetsOfCompanySpec : Specification<Budget>
{
    public BudgetsOfCompanySpec(string company, int? year, BudgetStatus? status)
    {
        Query.Where(b => b.CompanyCode == company);
        if (year is { } y) Query.Where(b => b.Year == y);
        if (status is { } s) Query.Where(b => b.Status == s);
        Query.Include(b => b.Lines).OrderByDescending(b => b.Year).ThenBy(b => b.Name).AsNoTracking();
    }
}
