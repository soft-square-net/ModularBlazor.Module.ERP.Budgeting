namespace ModularBlazor.Module.ERP.Budgeting.UseCases;

/// <summary>The events this module reads. It publishes none yet (B4 adds the status event for Reporting).</summary>
public static class BudgetingEvents
{
    /// <summary>MasterData's companies, to keep this module's copies.</summary>
    public const string CompanyChanged = "erp-masterdata.company-changed.v1";

    /// <summary>Finance's chart of accounts, to keep the copy a budget line names.</summary>
    public const string AccountChanged = "erp-finance.account-changed.v1";

    /// <summary>Finance's posted entries, to keep the actuals by account and month.</summary>
    public const string JournalPosted = "erp-finance.journal-posted.v1";

    /// <summary>The patterns this module handles (the manifest's <c>Subscriptions</c>).</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [CompanyChanged, AccountChanged, JournalPosted];
}
