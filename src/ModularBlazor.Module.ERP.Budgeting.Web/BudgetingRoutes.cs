using Carter;
using ModularBlazor.Module.ERP.Budgeting.Web.Endpoints;

namespace ModularBlazor.Module.ERP.Budgeting.Web;

public sealed class BudgetingRoutes : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Problem details on the module's own groups (module code, unloads with it). One tag keeps one typed client (BudgetingClient).
        DashboardEndpoints.Map(app.MapGroup("/dashboard").WithTags("Budgeting").AddEndpointFilter<BudgetingProblemsFilter>());
        BudgetEndpoints.Map(app.MapGroup("/budgets").WithTags("Budgeting").AddEndpointFilter<BudgetingProblemsFilter>());
        ActualEndpoints.Map(app.MapGroup("/actuals").WithTags("Budgeting").AddEndpointFilter<BudgetingProblemsFilter>());
        AccountEndpoints.Map(app.MapGroup("/accounts").WithTags("Budgeting").AddEndpointFilter<BudgetingProblemsFilter>());
    }
}
