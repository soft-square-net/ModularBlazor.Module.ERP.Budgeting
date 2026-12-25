using ModularBlazor.Module.ERP.Budgeting.UseCases.Actuals;

namespace ModularBlazor.Module.ERP.Budgeting.Web.Endpoints;

/// <summary>What Finance posted to the revenue and expense accounts, by account and month, from this module's own copy.</summary>
public static class ActualEndpoints
{
    public static void Map(IEndpointRouteBuilder group) =>
        group.MapGet("/{company}/{year:int}", GetAsync).RequirePermission(BudgetingPermissions.BudgetsRead).WithName("Budgeting_GetActuals");

    private static async Task<Results<Ok<ActualsDto>, ProblemHttpResult>> GetAsync(string company, int year, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ActualsQuery(company, year), ct)).ToOkResult();
}
