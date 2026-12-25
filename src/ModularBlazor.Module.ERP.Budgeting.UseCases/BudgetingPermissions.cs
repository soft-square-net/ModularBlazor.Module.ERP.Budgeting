namespace ModularBlazor.Module.ERP.Budgeting.UseCases;

public static class BudgetingPermissions
{
    public const string Read = "erp-budgeting.read";
    public const string BudgetsRead = "erp-budgeting.budgets.read";
    public const string BudgetsWrite = "erp-budgeting.budgets.write";
    public const string BudgetsApprove = "erp-budgeting.budgets.approve";
    public const string Export = "erp-budgeting.export";
    public const string Replay = "erp-budgeting.replay";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(Read, "View the budgeting dashboard and the accounts a budget may name, for the companies the user may see"),
        new(BudgetsRead, "View budgets"),
        new(BudgetsWrite, "Write, change, import, copy, submit and delete budgets"),
        new(BudgetsApprove, "Approve or reject a submitted budget (not the person who submitted it)"),
        new(Export, "Download the budget and the budget against actual as Excel files"),
        new(Replay, "Send the budgets to Reporting again")
    ];
}
