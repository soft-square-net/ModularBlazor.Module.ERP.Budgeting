namespace ModularBlazor.Module.ERP.Budgeting.UseCases;

/// <summary>Module settings (section <c>Budgeting</c>; defaults in the manifest, changed on the Host Modules page).</summary>
public sealed class BudgetingOptions
{
    /// <summary>The gateway's address, to ask MasterData about a company this module has no copy of yet.</summary>
    public string ApiBaseUrl { get; set; } = "";

    /// <summary>An expense at or over this percent of its budget so far is a warning.</summary>
    public decimal WarningPercent { get; set; } = 90m;

    /// <summary>An expense over this percent of its budget so far is over.</summary>
    public decimal OverPercent { get; set; } = 100m;
}
