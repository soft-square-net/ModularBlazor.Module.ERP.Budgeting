using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Budgeting.Infrastructure;
using ModularBlazor.Module.ERP.Budgeting.UseCases;
using ModularBlazor.Module.ERP.Budgeting.UseCases.Companies;
using ModularBlazor.Module.ERP.Budgeting.UseCases.Accounts;
using ModularBlazor.Module.ERP.Budgeting.UseCases.Actuals;

namespace ModularBlazor.Module.ERP.Budgeting.Web.Configurations;

public static class ServiceConfigs
{
    public static IServiceCollection AddServiceConfigs(this IServiceCollection services, IConfiguration settings)
    {
        services.Configure<BudgetingOptions>(settings.GetSection("Budgeting"));
        services.AddInfrastructureServices();
        services.AddScoped<CompanyDirectory>();
        services.TryAddSingleton(TimeProvider.System);

        // Integration event handlers, by pattern; the same patterns are the manifest's Subscriptions.
        services.AddIntegrationHandler<CompanyChangedHandler>(BudgetingEvents.CompanyChanged);
        services.AddIntegrationHandler<AccountChangedHandler>(BudgetingEvents.AccountChanged);
        services.AddIntegrationHandler<JournalPostedHandler>(BudgetingEvents.JournalPosted);

        services.AddMediatorSourceGen();
        return services;
    }
}
