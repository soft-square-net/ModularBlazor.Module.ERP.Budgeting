using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Budgeting.Core.AccountAggregate;
using ModularBlazor.Module.ERP.Budgeting.Core.ActualAggregate;
using ModularBlazor.Module.ERP.Budgeting.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Budgeting.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Budgeting.UseCases.Actuals;

// This module's copy of what Finance posted, by account and month. Only the members it uses; the event carries more. The platform saves with the inbox row, so the
// handler changes tracked rows and never saves (a new row goes through the repository, inside the same transaction).

public sealed record JournalPostedLine(string Account, decimal Debit, decimal Credit);

/// <summary><c>erp-finance.journal-posted.v1</c>: a posted entry, a reversal too (its own number, the sides swapped).</summary>
public sealed record JournalPosted(string CompanyCode, string Number, DateOnly Date, IReadOnlyList<JournalPostedLine>? Lines = null);

/// <summary>Adds an entry's debit and credit to the totals of each account it touches in the month of its date, once per (company, entry number).</summary>
public sealed class JournalPostedHandler(IRepository<PostedEntryMark> marks, IRepository<ActualBalance> balances) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var e = envelope.DataAs<JournalPosted>();
        var company = (e.CompanyCode ?? "").Trim().ToUpperInvariant();
        var number = (e.Number ?? "").Trim();
        if (company.Length == 0 || number.Length == 0) return;
        if (await marks.AnyAsync(new PostedEntryMarkSpec(company, number), ct)) return;

        // One total per account first: two lines of one account in one entry must not each look for a row that is not saved yet.
        var perAccount = (e.Lines ?? []).Where(l => !string.IsNullOrWhiteSpace(l.Account))
            .GroupBy(l => l.Account.Trim().ToUpperInvariant()).Select(g => (Account: g.Key, Debit: g.Sum(l => l.Debit), Credit: g.Sum(l => l.Credit))).ToList();
        foreach (var (account, debit, credit) in perAccount)
        {
            if (await balances.FirstOrDefaultAsync(new ActualBalanceByKeySpec(company, account, e.Date.Year, e.Date.Month), ct) is { } balance) balance.Add(debit, credit);
            else await balances.AddAsync(ActualBalance.Create(company, account, e.Date.Year, e.Date.Month, debit, credit), ct);
        }
        await marks.AddAsync(PostedEntryMark.Create(company, number), ct);
    }
}

/// <param name="Months">Twelve actuals, January first: revenue is credits less debits, an expense debits less credits.</param>
public sealed record ActualRowDto(string AccountCode, string NameEn, string NameAr, string Type, IReadOnlyList<decimal> Months, decimal Total);

/// <summary>
/// What was posted to the revenue and expense accounts of a company in a year, one row per account that has any. Revenue and expense are summed apart (adding them would mean
/// nothing): twelve months each and a total.
/// </summary>
public sealed record ActualsDto(
    string CompanyCode, int Year, string Currency, IReadOnlyList<ActualRowDto> Rows, IReadOnlyList<decimal> RevenueMonths, decimal RevenueTotal,
    IReadOnlyList<decimal> ExpenseMonths, decimal ExpenseTotal);

public sealed record ActualsQuery(string Company, int Year) : IQuery<Result<ActualsDto>>;

public sealed class ActualsHandler(CompanyDirectory companies, IReadRepository<ActualBalance> balances, IReadRepository<AccountCopy> accounts) : IQueryHandler<ActualsQuery, Result<ActualsDto>>
{
    public async ValueTask<Result<ActualsDto>> Handle(ActualsQuery query, CancellationToken ct)
    {
        var year = Core.Rules.Year(query.Year);
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ActualsDto>();
        var chart = (await accounts.ListAsync(new AccountCopiesSpec(company.Value.Code, null, false, 20_000), ct)).ToDictionary(a => a.Code);
        var posted = await balances.ListAsync(new ActualBalancesOfYearSpec(company.Value.Code, year), ct);

        // An account the copy does not know (its event has not arrived) has no type, so no actual: it is left out until it does.
        var rows = posted.GroupBy(b => b.Account).Where(g => chart.ContainsKey(g.Key)).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g =>
        {
            var account = chart[g.Key];
            var months = new decimal[Budget12];
            foreach (var b in g) months[b.Month - 1] = ActualBalance.Actual(account.Type, b.Debit, b.Credit) ?? 0m;
            return account.Type is "Revenue" or "Expense" ? new ActualRowDto(g.Key, account.NameEn, account.NameAr, account.Type, months, months.Sum()) : null;
        }).OfType<ActualRowDto>().ToList();
        decimal[] Sum(string type) => [.. Enumerable.Range(0, Budget12).Select(m => rows.Where(r => r.Type == type).Sum(r => r.Months[m]))];
        var revenue = Sum("Revenue");
        var expense = Sum("Expense");
        return new ActualsDto(company.Value.Code, year, company.Value.BaseCurrency, rows, revenue, revenue.Sum(), expense, expense.Sum());
    }

    private const int Budget12 = 12;
}
