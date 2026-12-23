using ModularBlazor.Module.ERP.Budgeting.UseCases.Accounts;

namespace ModularBlazor.Module.ERP.Budgeting.Web.Endpoints;

/// <summary>The company's accounts from this module's copy of Finance's chart, to pick from.</summary>
public static class AccountEndpoints
{
    public static void Map(IEndpointRouteBuilder group) =>
        group.MapGet("/{company}", ListAsync).RequirePermission(BudgetingPermissions.Read).WithName("Budgeting_ListAccounts");

    private static async Task<Results<Ok<IReadOnlyList<BudgetAccountDto>>, ProblemHttpResult>> ListAsync(
        string company, ISender sender, CancellationToken ct, string? search = null, bool budgetableOnly = false) =>
        (await sender.Send(new ListAccountsQuery(company, search, budgetableOnly), ct)).ToOkResult();
}
