using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts;
using ModularBlazor.Module.ERP.Budgeting.Web.Configurations;

namespace ModularBlazor.Module.ERP.Budgeting.Web;

public sealed class BudgetingModule : IRuntimeModule
{
    public ModuleManifest Manifest { get; } = new("erp-budgeting", "Budgeting", "0.4.0", "erp-budgeting")
    {
        Description = "ERP budgeting: budgets per account and month, compared with what Finance posted. B0: the module, with company and account copies.",
        DefaultSettings = new Dictionary<string, string?> { ["Budgeting:ApiBaseUrl"] = "" },
        Permissions = BudgetingPermissions.All,
        Subscriptions = BudgetingEvents.Subscriptions
    };

    public void ConfigureServices(IServiceCollection services, IConfiguration settings) => services.AddServiceConfigs(settings);
}
