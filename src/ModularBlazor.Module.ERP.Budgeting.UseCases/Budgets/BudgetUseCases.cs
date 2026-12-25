using ModularBlazor.Module.ERP.Budgeting.Core.AccountAggregate;
using ModularBlazor.Module.ERP.Budgeting.Core.BudgetAggregate;
using ModularBlazor.Module.ERP.Budgeting.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Budgeting.UseCases.Companies;
using soft.square.net.WebApi.Contracts.Messaging;

namespace ModularBlazor.Module.ERP.Budgeting.UseCases.Budgets;

/// <summary>The words the API uses for a budget's status.</summary>
public static class BudgetWords
{
    public static string Name(BudgetStatus status) => status.ToString().ToLowerInvariant();

    /// <summary>The status a list is filtered by, checked; null for all.</summary>
    public static BudgetStatus? StatusFilter(string? word) => string.IsNullOrWhiteSpace(word) ? null : word.Trim().ToLowerInvariant() switch
    {
        "draft" => BudgetStatus.Draft,
        "submitted" => BudgetStatus.Submitted,
        "approved" => BudgetStatus.Approved,
        "rejected" => BudgetStatus.Rejected,
        _ => throw new DomainException("The status is draft, submitted, approved or rejected.")
    };
}

/// <param name="Months">Twelve amounts, January first.</param>
public sealed record BudgetRowDto(string AccountCode, string NameEn, string NameAr, string Type, IReadOnlyList<decimal> Months, decimal Total);

public sealed record BudgetSummaryDto(int Id, string CompanyCode, int Year, string Name, string Status, string Currency, decimal RevenueTotal, decimal ExpenseTotal, int Accounts, DateTimeOffset CreatedAt);

/// <summary>A budget with its rows. <c>CanBeDecidedByMe</c> is false for the person who submitted it; revenue and expenses are added up apart (never together): twelve month sums and a year total for each.</summary>
public sealed record BudgetDto(
    int Id, string CompanyCode, int Year, string Name, string Status, string Currency, decimal RevenueTotal, decimal ExpenseTotal, IReadOnlyList<BudgetRowDto> Rows,
    IReadOnlyList<decimal> RevenueMonths, IReadOnlyList<decimal> ExpenseMonths,
    DateTimeOffset CreatedAt, string? CreatedBy, DateTimeOffset? SubmittedAt, string? SubmittedBy, DateTimeOffset? DecidedAt, string? DecidedBy, string? RejectedReason,
    string? CopiedFrom, bool CanBeDecidedByMe, int Version)
{
    internal static BudgetDto Of(Budget b, IReadOnlyDictionary<string, AccountCopy> accounts, string? me)
    {
        var rows = b.Rows.Select(r =>
        {
            accounts.TryGetValue(r.AccountCode, out var a);
            return new BudgetRowDto(r.AccountCode, a?.NameEn ?? r.AccountCode, a?.NameAr ?? r.AccountCode, a?.Type ?? "", r.Months, r.Months.Sum());
        }).ToList();
        decimal[] Months(string type) => [.. Enumerable.Range(0, Budget.Months).Select(m => rows.Where(r => r.Type == type).Sum(r => r.Months[m]))];
        var revenue = Months("Revenue");
        var expense = Months("Expense");
        return new BudgetDto(b.Id, b.CompanyCode, b.Year, b.Name, BudgetWords.Name(b.Status), b.Currency, revenue.Sum(), expense.Sum(), rows, revenue, expense, b.CreatedAt, b.CreatedBy, b.SubmittedAt, b.SubmittedBy,
            b.DecidedAt, b.DecidedBy, b.RejectedReason, b.CopiedFrom, b.Status == BudgetStatus.Submitted && (me is null || me != b.SubmittedBy), b.Version);
    }
}

/// <summary>One row as typed: the account and its twelve months.</summary>
public sealed record BudgetRowInput(string? AccountCode, IReadOnlyList<decimal>? Months)
{
    internal BudgetRowDetails ToDetails() => new(AccountCode ?? "", Months ?? []);
}

public sealed record BudgetInput(int Year, string? Name, IReadOnlyList<BudgetRowInput>? Rows);

internal sealed class BudgetReader(IReadRepository<AccountCopy> accounts, IAccessScopes access)
{
    public async Task<BudgetDto> DtoAsync(Budget budget, CancellationToken ct) => BudgetDto.Of(budget, await AccountsAsync(budget.CompanyCode, ct), access.UserId);

    public async Task<Dictionary<string, AccountCopy>> AccountsAsync(string company, CancellationToken ct) =>
        (await accounts.ListAsync(new AccountCopiesSpec(company, null, false, 20_000), ct)).ToDictionary(a => a.Code);
}

public sealed record ListBudgetsQuery(string Company, int? Year, string? Status) : IQuery<Result<IReadOnlyList<BudgetSummaryDto>>>;

public sealed class ListBudgetsHandler(IReadRepository<Budget> budgets, CompanyDirectory companies, IReadRepository<AccountCopy> accounts) : IQueryHandler<ListBudgetsQuery, Result<IReadOnlyList<BudgetSummaryDto>>>
{
    public async ValueTask<Result<IReadOnlyList<BudgetSummaryDto>>> Handle(ListBudgetsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<BudgetSummaryDto>>();
        var found = await budgets.ListAsync(new BudgetsOfCompanySpec(company.Value.Code, query.Year, BudgetWords.StatusFilter(query.Status)), ct);
        var types = (await accounts.ListAsync(new AccountCopiesSpec(company.Value.Code, null, false, 20_000), ct)).ToDictionary(a => a.Code, a => a.Type);
        decimal Sum(Budget b, string type) => b.Lines.Where(l => types.GetValueOrDefault(l.AccountCode) == type).Sum(l => l.Amount);
        return Result<IReadOnlyList<BudgetSummaryDto>>.Success([.. found.Select(b => new BudgetSummaryDto(b.Id, b.CompanyCode, b.Year, b.Name, BudgetWords.Name(b.Status), b.Currency,
            Sum(b, "Revenue"), Sum(b, "Expense"), b.Lines.Select(l => l.AccountCode).Distinct().Count(), b.CreatedAt))]);
    }
}

public sealed record GetBudgetQuery(string Company, int Id) : IQuery<Result<BudgetDto>>;

public sealed class GetBudgetHandler(IReadRepository<Budget> budgets, IReadRepository<AccountCopy> accounts, IAccessScopes access) : IQueryHandler<GetBudgetQuery, Result<BudgetDto>>
{
    public async ValueTask<Result<BudgetDto>> Handle(GetBudgetQuery query, CancellationToken ct) =>
        await budgets.FirstOrDefaultAsync(new BudgetByIdSpec(query.Company.Trim().ToUpperInvariant(), query.Id), ct) is { } budget
            ? await new BudgetReader(accounts, access).DtoAsync(budget, ct)
            : Result<BudgetDto>.NotFound($"There is no budget {query.Id} in {query.Company}.");
}

internal static class BudgetNames
{
    /// <summary>A second budget of the same company, year and name is refused (a copy or a rename may not take a name already used).</summary>
    public static async Task<bool> TakenAsync(IRepository<Budget> budgets, string company, int year, string name, int? exceptId, CancellationToken ct) =>
        await budgets.FirstOrDefaultAsync(new BudgetByNameSpec(company, year, name), ct) is { } other && other.Id != exceptId;
}

public sealed record CreateBudgetCommand(string Company, BudgetInput Input) : ICommand<Result<BudgetDto>>;

/// <summary>Opens a draft budget for a year under a name; rows may come now or later.</summary>
public sealed class CreateBudgetHandler(IRepository<Budget> budgets, IReadRepository<AccountCopy> accounts, CompanyDirectory companies, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<CreateBudgetCommand, Result<BudgetDto>>
{
    public async ValueTask<Result<BudgetDto>> Handle(CreateBudgetCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, BudgetDto>();
        var reader = new BudgetReader(accounts, access);
        var budget = Budget.Create(company.Value.Code, command.Input.Year, command.Input.Name, company.Value.BaseCurrency, access.UserId, clock.GetUtcNow());
        if (await BudgetNames.TakenAsync(budgets, budget.CompanyCode, budget.Year, budget.Name, null, ct))
            return Result<BudgetDto>.Conflict($"There is already a budget \"{budget.Name}\" for {budget.Year}.");
        var chart = await reader.AccountsAsync(budget.CompanyCode, ct);
        budget.Edit(command.Input.Name, [.. (command.Input.Rows ?? []).Select(r => r.ToDetails())], chart.Values);
        await budgets.AddAsync(budget, ct);
        return BudgetDto.Of(budget, chart, access.UserId);
    }
}

public sealed record UpdateBudgetCommand(string Company, int Id, int Version, BudgetInput Input) : ICommand<Result<BudgetDto>>;

/// <summary>Changes a draft: its name and all its rows. The year does not change (copy the budget to another year).</summary>
public sealed class UpdateBudgetHandler(IRepository<Budget> budgets, IReadRepository<AccountCopy> accounts, IAccessScopes access) : ICommandHandler<UpdateBudgetCommand, Result<BudgetDto>>
{
    public async ValueTask<Result<BudgetDto>> Handle(UpdateBudgetCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        var budget = await budgets.FirstOrDefaultAsync(new BudgetByIdSpec(company, command.Id), ct);
        if (budget is null) return Result<BudgetDto>.NotFound($"There is no budget {command.Id} in {command.Company}.");
        if (budget.Version != command.Version) return Result<BudgetDto>.Conflict(Stale.Message($"The budget {budget.Year} {budget.Name}"));
        if (budget.Status != BudgetStatus.Draft) return Result<BudgetDto>.Conflict("Only a draft budget can be changed.");
        if (command.Input.Year != budget.Year) return Result<BudgetDto>.Invalid(new ValidationError("year", "The year of a budget does not change; copy it to another year."));
        var reader = new BudgetReader(accounts, access);
        var chart = await reader.AccountsAsync(company, ct);
        var name = Core.Rules.BudgetName(command.Input.Name);
        if (await BudgetNames.TakenAsync(budgets, company, budget.Year, name, budget.Id, ct))
            return Result<BudgetDto>.Conflict($"There is already a budget \"{name}\" for {budget.Year}.");
        budget.Edit(name, [.. (command.Input.Rows ?? []).Select(r => r.ToDetails())], chart.Values);
        await budgets.UpdateAsync(budget, ct);
        return BudgetDto.Of(budget, chart, access.UserId);
    }
}

public enum BudgetStep { Submit, Approve, Reject, Reopen }

internal static class StatusEvents
{
    /// <summary>Publishes the budget as it is now, at its own version (a move and a replay build it the same way). The platform saves it with the budget or the replay's save.</summary>
    public static void Publish(IIntegrationEvents events, Budget budget, BudgetDto dto) =>
        events.Publish(BudgetingEvents.StatusChanged,
            new BudgetStatusChanged(budget.CompanyCode, budget.Id, budget.Year, budget.Name, dto.Status, budget.Currency, budget.Version, dto.RevenueMonths, dto.ExpenseMonths),
            $"budget-status:{budget.CompanyCode}:{budget.Id}:{budget.Version}");
}

/// <summary>
/// <c>erp-budgeting.status-changed.v1</c>: a budget after a move. <c>Version</c> is the budget's own, so a later send replaces an earlier one. The plan is twelve amounts for revenue
/// and twelve for expense (January first), never an account or a line.
/// </summary>
public sealed record BudgetStatusChanged(
    string CompanyCode, int BudgetId, int Year, string Name, string Status, string Currency, int Version, IReadOnlyList<decimal> RevenueMonths, IReadOnlyList<decimal> ExpenseMonths);

public sealed record MoveBudgetCommand(string Company, int Id, int Version, BudgetStep Step, string? Reason = null) : ICommand<Result<BudgetDto>>;

/// <summary>Submit, approve, reject or reopen a budget. The person who submitted a budget cannot approve or reject it.</summary>
public sealed class MoveBudgetHandler(IRepository<Budget> budgets, IReadRepository<AccountCopy> accounts, IAccessScopes access, TimeProvider clock, IIntegrationEvents events) : ICommandHandler<MoveBudgetCommand, Result<BudgetDto>>
{
    public async ValueTask<Result<BudgetDto>> Handle(MoveBudgetCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        var budget = await budgets.FirstOrDefaultAsync(new BudgetByIdSpec(company, command.Id), ct);
        if (budget is null) return Result<BudgetDto>.NotFound($"There is no budget {command.Id} in {command.Company}.");
        if (budget.Version != command.Version) return Result<BudgetDto>.Conflict(Stale.Message($"The budget {budget.Year} {budget.Name}"));
        var reader = new BudgetReader(accounts, access);
        var chart = await reader.AccountsAsync(company, ct);
        var now = clock.GetUtcNow();
        try
        {
            switch (command.Step)
            {
                case BudgetStep.Submit: budget.Submit(access.UserId, now, chart.Values); break;
                case BudgetStep.Approve: budget.Approve(access.UserId, now); break;
                case BudgetStep.Reject: budget.Reject(command.Reason, access.UserId, now); break;
                default: budget.Reopen(); break;
            }
        }
        catch (DomainException ex) when (ex.Message.StartsWith("Only a", StringComparison.Ordinal) || ex.Message.Contains("cannot", StringComparison.Ordinal))
        {
            // A move the budget's state does not allow, or the same person deciding, conflicts with how things stand; a bad value (no reason, no amounts) stays a bad request.
            return Result<BudgetDto>.Conflict(ex.Message);
        }
        var dto = BudgetDto.Of(budget, chart, access.UserId);
        StatusEvents.Publish(events, budget, dto);
        await budgets.UpdateAsync(budget, ct);
        return dto;
    }
}

public sealed record DeleteBudgetCommand(string Company, int Id) : ICommand<Result>;

public sealed class DeleteBudgetHandler(IRepository<Budget> budgets) : ICommandHandler<DeleteBudgetCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteBudgetCommand command, CancellationToken ct)
    {
        var budget = await budgets.FirstOrDefaultAsync(new BudgetByIdSpec(command.Company.Trim().ToUpperInvariant(), command.Id, false), ct);
        if (budget is null) return Result.NotFound($"There is no budget {command.Id} in {command.Company}.");
        if (budget.Status != BudgetStatus.Draft) return Result.Conflict("Only a draft budget is deleted; a submitted, approved or rejected budget is kept.");
        await budgets.DeleteAsync(budget, ct);
        return Result.Success();
    }
}

/// <param name="Percent">100 keeps the amounts; 110 adds a tenth, 90 takes a tenth off. Default 100.</param>
public sealed record CopyBudgetCommand(string Company, int Id, int Year, string? Name, decimal Percent) : ICommand<Result<BudgetDto>>;

/// <summary>A new draft from a budget in any status (the way to revise an approved one, or to start next year from this year).</summary>
public sealed class CopyBudgetHandler(IRepository<Budget> budgets, IReadRepository<AccountCopy> accounts, IAccessScopes access, TimeProvider clock) : ICommandHandler<CopyBudgetCommand, Result<BudgetDto>>
{
    public async ValueTask<Result<BudgetDto>> Handle(CopyBudgetCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        var source = await budgets.FirstOrDefaultAsync(new BudgetByIdSpec(company, command.Id), ct);
        if (source is null) return Result<BudgetDto>.NotFound($"There is no budget {command.Id} in {command.Company}.");
        var copy = source.CopyTo(command.Year, command.Name, command.Percent, access.UserId, clock.GetUtcNow());
        if (await BudgetNames.TakenAsync(budgets, company, copy.Year, copy.Name, null, ct))
            return Result<BudgetDto>.Conflict($"There is already a budget \"{copy.Name}\" for {copy.Year}.");
        await budgets.AddAsync(copy, ct);
        return await new BudgetReader(accounts, access).DtoAsync(copy, ct);
    }
}

public sealed record ImportBudgetCommand(string Company, int Id, int Version, string? Text) : ICommand<Result<BudgetDto>>;

/// <summary>
/// Puts pasted rows (see <see cref="BudgetPaste"/>) into a draft: an account in the paste replaces that account's row, the others stay. Nothing is saved if any line is wrong.
/// </summary>
public sealed class ImportBudgetHandler(IRepository<Budget> budgets, IReadRepository<AccountCopy> accounts, IAccessScopes access) : ICommandHandler<ImportBudgetCommand, Result<BudgetDto>>
{
    public async ValueTask<Result<BudgetDto>> Handle(ImportBudgetCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        var budget = await budgets.FirstOrDefaultAsync(new BudgetByIdSpec(company, command.Id), ct);
        if (budget is null) return Result<BudgetDto>.NotFound($"There is no budget {command.Id} in {command.Company}.");
        if (budget.Version != command.Version) return Result<BudgetDto>.Conflict(Stale.Message($"The budget {budget.Year} {budget.Name}"));
        if (budget.Status != BudgetStatus.Draft) return Result<BudgetDto>.Conflict("Only a draft budget can be changed.");
        var pasted = BudgetPaste.Parse(command.Text);
        if (pasted.Count == 0) return Result<BudgetDto>.Invalid(new ValidationError("text", "Nothing to import: paste one account per line."));
        var chart = await new BudgetReader(accounts, access).AccountsAsync(company, ct);
        var latest = pasted.GroupBy(r => Core.Rules.AccountCode(r.AccountCode)).ToDictionary(g => g.Key, g => g.Last()); // a code pasted twice: the last wins
        var merged = budget.Rows.Where(r => !latest.ContainsKey(r.AccountCode)).Concat(latest.Values.Select(r => r with { AccountCode = Core.Rules.AccountCode(r.AccountCode) })).OrderBy(r => r.AccountCode, StringComparer.Ordinal).ToList();
        budget.Edit(budget.Name, merged, chart.Values);
        await budgets.UpdateAsync(budget, ct);
        return BudgetDto.Of(budget, chart, access.UserId);
    }
}
