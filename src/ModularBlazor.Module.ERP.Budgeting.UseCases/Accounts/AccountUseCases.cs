using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Budgeting.Core.AccountAggregate;
using ModularBlazor.Module.ERP.Budgeting.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Budgeting.UseCases.Accounts;

/// <summary>What this module reads of <c>erp-finance.account-changed.v1</c>.</summary>
public sealed record AccountChanged(string CompanyCode, string Code, string NameEn, string NameAr, string Type, string? ParentCode, bool IsGroup, bool IsActive, bool Removed, int Version);

/// <summary>Keeps the account copy. The platform saves with the inbox row, so the handler never saves; an older version than the copy's is ignored.</summary>
public sealed class AccountChangedHandler(IRepository<AccountCopy> copies) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var e = envelope.DataAs<AccountChanged>();
        var company = e.CompanyCode.Trim().ToUpperInvariant();
        var code = e.Code.Trim().ToUpperInvariant();
        if (company.Length == 0 || code.Length == 0) return;
        if (await copies.FirstOrDefaultAsync(new AccountCopyByCodeSpec(company, code), ct) is { } copy)
            copy.Apply(e.NameEn, e.NameAr, e.Type, e.ParentCode, e.IsGroup, e.IsActive, e.Removed, e.Version);
        else
            await copies.AddAsync(AccountCopy.Create(company, code, e.NameEn, e.NameAr, e.Type, e.ParentCode, e.IsGroup, e.IsActive, e.Removed, e.Version), ct);
    }
}

public sealed record BudgetAccountDto(string CompanyCode, string Code, string NameEn, string NameAr, string Type, string? ParentCode, bool IsGroup, bool IsActive, bool CanBeBudgeted)
{
    public static BudgetAccountDto From(AccountCopy a) => new(a.CompanyCode, a.Code, a.NameEn, a.NameAr, a.Type, a.ParentCode, a.IsGroup, a.IsActive, a.CanBeBudgeted);
}

/// <summary>The company's accounts from the copy, to pick from. <paramref name="BudgetableOnly"/> keeps the revenue and expense accounts that take a budget.</summary>
public sealed record ListAccountsQuery(string Company, string? Search, bool BudgetableOnly) : IQuery<Result<IReadOnlyList<BudgetAccountDto>>>;

public sealed class ListAccountsHandler(CompanyDirectory companies, IReadRepository<AccountCopy> accounts) : IQueryHandler<ListAccountsQuery, Result<IReadOnlyList<BudgetAccountDto>>>
{
    internal const int Limit = 500;

    public async ValueTask<Result<IReadOnlyList<BudgetAccountDto>>> Handle(ListAccountsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<Core.CompanyAggregate.CompanyCopy, IReadOnlyList<BudgetAccountDto>>();
        var found = await accounts.ListAsync(new AccountCopiesSpec(company.Value.Code, query.Search, query.BudgetableOnly, Limit), ct);
        return Result<IReadOnlyList<BudgetAccountDto>>.Success([.. found.Select(BudgetAccountDto.From)]);
    }
}
