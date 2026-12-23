namespace ModularBlazor.Module.ERP.Budgeting.UseCases;

public static class BudgetingPermissions
{
    public const string Read = "erp-budgeting.read";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(Read, "View the budgeting dashboard and the accounts a budget may name, for the companies the user may see")
    ];
}
