using ModularBlazor.Module.ERP.Budgeting.UseCases.Budgets;

namespace ModularBlazor.Module.ERP.Budgeting.Web.Endpoints;

/// <summary>A company's budgets: write, import, copy, submit, approve or reject.</summary>
public static class BudgetEndpoints
{
    public sealed record NewBudget(BudgetInput Input);
    public sealed record BudgetEdit(int Version, BudgetInput Input);

    /// <param name="Version">The budget's version, as the page showed it.</param>
    public sealed record VersionBody(int Version);

    public sealed record RejectBody(int Version, string? Reason);

    /// <param name="Text">Rows pasted from a spreadsheet: tab-separated, one account per line (see the README).</param>
    public sealed record ImportBody(int Version, string? Text);

    /// <param name="Percent">100 keeps the amounts; 110 adds a tenth. Default 100.</param>
    public sealed record CopyBody(int Year, string? Name, decimal? Percent);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(BudgetingPermissions.BudgetsRead).WithName("Budgeting_ListBudgets");
        group.MapGet("/{company}/{id:int}", GetAsync).RequirePermission(BudgetingPermissions.BudgetsRead).WithName("Budgeting_GetBudget");
        group.MapGet("/{company}/{id:int}/actual", CompareAsync).RequirePermission(BudgetingPermissions.BudgetsRead).WithName("Budgeting_CompareBudget");
        group.MapGet("/{company}/{id:int}/export", ExportAsync).RequirePermission(BudgetingPermissions.Export).WithName("Budgeting_ExportBudget");
        group.MapGet("/{company}/{id:int}/actual/export", ExportComparisonAsync).RequirePermission(BudgetingPermissions.Export).WithName("Budgeting_ExportComparison");
        group.MapPost("/{company}/replay", ReplayAsync).RequirePermission(BudgetingPermissions.Replay).WithName("Budgeting_Replay");
        group.MapPost("/{company}", CreateAsync).RequirePermission(BudgetingPermissions.BudgetsWrite).WithName("Budgeting_CreateBudget");
        group.MapPut("/{company}/{id:int}", UpdateAsync).RequirePermission(BudgetingPermissions.BudgetsWrite).WithName("Budgeting_UpdateBudget");
        group.MapDelete("/{company}/{id:int}", DeleteAsync).RequirePermission(BudgetingPermissions.BudgetsWrite).WithName("Budgeting_DeleteBudget");
        group.MapPost("/{company}/{id:int}/import", ImportAsync).RequirePermission(BudgetingPermissions.BudgetsWrite).WithName("Budgeting_ImportBudget");
        group.MapPost("/{company}/{id:int}/copy", CopyAsync).RequirePermission(BudgetingPermissions.BudgetsWrite).WithName("Budgeting_CopyBudget");
        group.MapPost("/{company}/{id:int}/submit", SubmitAsync).RequirePermission(BudgetingPermissions.BudgetsWrite).WithName("Budgeting_SubmitBudget");
        group.MapPost("/{company}/{id:int}/reopen", ReopenAsync).RequirePermission(BudgetingPermissions.BudgetsWrite).WithName("Budgeting_ReopenBudget");
        group.MapPost("/{company}/{id:int}/approve", ApproveAsync).RequirePermission(BudgetingPermissions.BudgetsApprove).WithName("Budgeting_ApproveBudget");
        group.MapPost("/{company}/{id:int}/reject", RejectAsync).RequirePermission(BudgetingPermissions.BudgetsApprove).WithName("Budgeting_RejectBudget");
    }

    private static async Task<Results<Ok<IReadOnlyList<BudgetSummaryDto>>, ProblemHttpResult>> ListAsync(string company, int? year, string? status, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListBudgetsQuery(company, year, status), ct)).ToOkResult();

    private static async Task<Results<Ok<BudgetDto>, ProblemHttpResult>> GetAsync(string company, int id, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetBudgetQuery(company, id), ct)).ToOkResult();

    private static async Task<Results<Ok<ReplayDto>, ProblemHttpResult>> ReplayAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ReplayCommand(company), ct)).ToOkResult();

    private static async Task<Results<Ok<ExportDto>, ProblemHttpResult>> ExportAsync(string company, int id, ISender sender, CancellationToken ct, bool arabic = false) =>
        (await sender.Send(new ExportBudgetQuery(company, id, arabic), ct)).ToOkResult();

    private static async Task<Results<Ok<ExportDto>, ProblemHttpResult>> ExportComparisonAsync(string company, int id, int? through, ISender sender, CancellationToken ct, bool arabic = false) =>
        (await sender.Send(new ExportComparisonQuery(company, id, through, arabic), ct)).ToOkResult();

    private static async Task<Results<Ok<ComparisonDto>, ProblemHttpResult>> CompareAsync(string company, int id, int? through, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CompareBudgetQuery(company, id, through), ct)).ToOkResult();

    private static async Task<Results<Created<BudgetDto>, ProblemHttpResult>> CreateAsync(string company, NewBudget b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateBudgetCommand(company, b.Input), ct)).ToCreatedResult(x => $"budgets/{x.CompanyCode}/{x.Id}");

    private static async Task<Results<Ok<BudgetDto>, ProblemHttpResult>> UpdateAsync(string company, int id, BudgetEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateBudgetCommand(company, id, b.Version, b.Input), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(string company, int id, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DeleteBudgetCommand(company, id), ct)).ToNoContentResult();

    private static async Task<Results<Ok<BudgetDto>, ProblemHttpResult>> ImportAsync(string company, int id, ImportBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ImportBudgetCommand(company, id, b.Version, b.Text), ct)).ToOkResult();

    private static async Task<Results<Created<BudgetDto>, ProblemHttpResult>> CopyAsync(string company, int id, CopyBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CopyBudgetCommand(company, id, b.Year, b.Name, b.Percent ?? 100m), ct)).ToCreatedResult(x => $"budgets/{x.CompanyCode}/{x.Id}");

    private static async Task<Results<Ok<BudgetDto>, ProblemHttpResult>> SubmitAsync(string company, int id, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveBudgetCommand(company, id, b.Version, BudgetStep.Submit), ct)).ToOkResult();

    private static async Task<Results<Ok<BudgetDto>, ProblemHttpResult>> ReopenAsync(string company, int id, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveBudgetCommand(company, id, b.Version, BudgetStep.Reopen), ct)).ToOkResult();

    private static async Task<Results<Ok<BudgetDto>, ProblemHttpResult>> ApproveAsync(string company, int id, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveBudgetCommand(company, id, b.Version, BudgetStep.Approve), ct)).ToOkResult();

    private static async Task<Results<Ok<BudgetDto>, ProblemHttpResult>> RejectAsync(string company, int id, RejectBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveBudgetCommand(company, id, b.Version, BudgetStep.Reject, b.Reason), ct)).ToOkResult();
}
