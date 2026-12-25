using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Budgeting.Core.AccountAggregate;
using ModularBlazor.Module.ERP.Budgeting.Core.BudgetAggregate;
using ModularBlazor.Module.ERP.Budgeting.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Budgeting.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Budgeting.UseCases.Budgets;

public sealed record ReplayCount(string Event, int Count);

public sealed record ReplayDto(string Company, IReadOnlyList<ReplayCount> Sent);

/// <summary>
/// Sends <c>erp-budgeting.status-changed.v1</c> again for every budget of the company, in any status, as the budget is now, for a module that joined after the budget was moved (Reporting).
/// The platform keeps sent events for seven days only, so the event is built from the stored budget by the same code a move uses, with the budget's own version; a module that already
/// holds that version ignores it. Nothing about a budget changes.
/// </summary>
public sealed record ReplayCommand(string Company) : ICommand<Result<ReplayDto>>;

public sealed class ReplayHandler(IRepository<Budget> budgets, IReadRepository<AccountCopy> accounts, CompanyDirectory companies, IAccessScopes access, IIntegrationEvents events)
    : ICommandHandler<ReplayCommand, Result<ReplayDto>>
{
    public async ValueTask<Result<ReplayDto>> Handle(ReplayCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ReplayDto>();
        var chart = await new BudgetReader(accounts, access).AccountsAsync(company.Value.Code, ct);
        var all = await budgets.ListAsync(new BudgetsOfCompanySpec(company.Value.Code, null, null), ct);
        foreach (var budget in all) StatusEvents.Publish(events, budget, BudgetDto.Of(budget, chart, access.UserId));
        await budgets.SaveChangesAsync(ct); // publishing writes outbox rows into the context; no budget changed
        return new ReplayDto(company.Value.Code, [new ReplayCount(BudgetingEvents.StatusChanged, all.Count)]);
    }
}
