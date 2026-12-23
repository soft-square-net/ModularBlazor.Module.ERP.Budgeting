using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Budgeting.Infrastructure.Data;
using ModularBlazor.Module.ERP.Budgeting.Infrastructure.Http;
using ModularBlazor.Module.ERP.Budgeting.UseCases;

namespace ModularBlazor.Module.ERP.Budgeting.Infrastructure;

public static class InfrastructureServiceExtensions
{
    /// <summary>
    /// The module's data access, in the module's own container: the tenant DbContext, and through it
    /// <c>IRepository&lt;T&gt;</c> / <c>IReadRepository&lt;T&gt;</c> for every aggregate root, and the integration events
    /// (the inbox the host delivers subscribed events to; this module publishes nothing). The connection comes from the tenant.
    /// </summary>
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services)
    {
        services.AddTenantDbContext<BudgetingDbContext>();
        services.AddIntegrationEvents<BudgetingDbContext>(o => o.Source = "erp-budgeting");
        services.AddHttpContextAccessor();
        services.AddHttpClient<ICompanyLookup, MasterDataCompanyLookup>();
        return services;
    }
}
