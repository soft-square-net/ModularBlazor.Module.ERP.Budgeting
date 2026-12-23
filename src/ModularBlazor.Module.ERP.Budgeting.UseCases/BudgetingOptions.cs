namespace ModularBlazor.Module.ERP.Budgeting.UseCases;

/// <summary>Module settings (section <c>Budgeting</c>; defaults in the manifest, changed on the Host Modules page).</summary>
public sealed class BudgetingOptions
{
    /// <summary>The gateway's address, to ask MasterData about a company this module has no copy of yet.</summary>
    public string ApiBaseUrl { get; set; } = "";
}
