namespace ModularBlazor.Module.ERP.Budgeting.Core.ActualAggregate;

/// <summary>
/// What Finance posted to one account in one month of one company: the running debit and credit totals, kept from <c>erp-finance.journal-posted.v1</c>. The entries'
/// lines are not kept. Whether the account is revenue or expense (and so which side is the actual) is read from the account copy when the figures are used.
/// </summary>
public sealed class ActualBalance : AggregateRoot<int>, ITenantOwned
{
    private ActualBalance() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Account { get; private set; } = "";
    public int Year { get; private set; }

    /// <summary>1 (January) to 12.</summary>
    public int Month { get; private set; }

    public decimal Debit { get; private set; }
    public decimal Credit { get; private set; }

    public static ActualBalance Create(string companyCode, string account, int year, int month, decimal debit, decimal credit) =>
        new() { CompanyCode = Clean(companyCode), Account = Clean(account), Year = year, Month = month, Debit = debit, Credit = credit };

    public void Add(decimal debit, decimal credit) => (Debit, Credit) = (Debit + debit, Credit + credit);

    /// <summary>
    /// The figure a budget is compared with: revenue is what was credited less what was debited, an expense what was debited less what was credited.
    /// Any other type has no actual.
    /// </summary>
    public static decimal? Actual(string type, decimal debit, decimal credit) => type switch
    {
        "Revenue" => credit - debit,
        "Expense" => debit - credit,
        _ => null
    };

    internal static string Clean(string? code) => (code ?? "").Trim().ToUpperInvariant();
}

/// <summary>A journal entry already added to <see cref="ActualBalance"/>, so the same entry arriving twice (a replay) counts once.</summary>
public sealed class PostedEntryMark : AggregateRoot<int>, ITenantOwned
{
    private PostedEntryMark() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Number { get; private set; } = "";

    public static PostedEntryMark Create(string companyCode, string number) => new() { CompanyCode = ActualBalance.Clean(companyCode), Number = (number ?? "").Trim() };
}

public sealed class ActualBalanceByKeySpec : SingleResultSpecification<ActualBalance>
{
    public ActualBalanceByKeySpec(string company, string account, int year, int month) =>
        Query.Where(b => b.CompanyCode == company && b.Account == account && b.Year == year && b.Month == month);
}

public sealed class ActualBalancesOfYearSpec : Specification<ActualBalance>
{
    public ActualBalancesOfYearSpec(string company, int year) => Query.Where(b => b.CompanyCode == company && b.Year == year).AsNoTracking();
}

public sealed class PostedEntryMarkSpec : SingleResultSpecification<PostedEntryMark>
{
    public PostedEntryMarkSpec(string company, string number) => Query.Where(m => m.CompanyCode == company && m.Number == number);
}
