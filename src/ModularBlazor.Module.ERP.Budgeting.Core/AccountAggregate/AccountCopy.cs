namespace ModularBlazor.Module.ERP.Budgeting.Core.AccountAggregate;

/// <summary>
/// This module's copy of a Finance account, kept from <c>erp-finance.account-changed.v1</c>: what a budget line needs to pick an account
/// (code, names, type, whether it is a group, whether it can still be used). Finance owns the chart; an older version than the copy's is ignored.
/// </summary>
public sealed class AccountCopy : AggregateRoot<int>, ITenantOwned
{
    private AccountCopy() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Code { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";

    /// <summary>Finance's type as it names it: Asset, Liability, Equity, Revenue or Expense.</summary>
    public string Type { get; private set; } = "";

    public string? ParentCode { get; private set; }
    public bool IsGroup { get; private set; }
    public bool IsActive { get; private set; }

    /// <summary>Finance deleted the account: the copy stays (old budget lines name it) but cannot be picked.</summary>
    public bool IsRemoved { get; private set; }

    /// <summary>The version of Finance's account this copy was made from.</summary>
    public int SourceVersion { get; private set; }

    /// <summary>Only revenue and expense accounts that are not groups, still active and not removed take a budget.</summary>
    public bool CanBeBudgeted => !IsGroup && IsActive && !IsRemoved && Type is "Revenue" or "Expense";

    public static AccountCopy Create(string companyCode, string code, string nameEn, string nameAr, string type, string? parentCode, bool isGroup, bool isActive,
        bool removed, int version)
    {
        var copy = new AccountCopy { CompanyCode = companyCode.Trim().ToUpperInvariant(), Code = code.Trim().ToUpperInvariant(), SourceVersion = -1 };
        copy.Apply(nameEn, nameAr, type, parentCode, isGroup, isActive, removed, version);
        return copy;
    }

    /// <returns>False when the version is not newer than the copy's.</returns>
    public bool Apply(string nameEn, string nameAr, string type, string? parentCode, bool isGroup, bool isActive, bool removed, int version)
    {
        if (version <= SourceVersion) return false;
        (NameEn, NameAr, Type, ParentCode, IsGroup, IsActive, IsRemoved, SourceVersion) =
            (nameEn, nameAr, type, string.IsNullOrWhiteSpace(parentCode) ? null : parentCode.Trim().ToUpperInvariant(), isGroup, isActive, removed, version);
        return true;
    }
}

public sealed class AccountCopyByCodeSpec : SingleResultSpecification<AccountCopy>
{
    public AccountCopyByCodeSpec(string company, string code) => Query.Where(a => a.CompanyCode == company && a.Code == code);
}

/// <summary>The accounts a company's budget may name, by code; <paramref name="budgetable"/> keeps only those that can take a budget.</summary>
public sealed class AccountCopiesSpec : Specification<AccountCopy>
{
    public AccountCopiesSpec(string company, string? search, bool budgetable, int take)
    {
        Query.Where(a => a.CompanyCode == company && !a.IsRemoved);
        if (budgetable) Query.Where(a => !a.IsGroup && a.IsActive && (a.Type == "Revenue" || a.Type == "Expense"));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim().ToLower();
            Query.Where(a => a.Code.ToLower().Contains(text) || a.NameEn.ToLower().Contains(text) || a.NameAr.ToLower().Contains(text));
        }
        Query.OrderBy(a => a.Code).Take(take).AsNoTracking();
    }
}
