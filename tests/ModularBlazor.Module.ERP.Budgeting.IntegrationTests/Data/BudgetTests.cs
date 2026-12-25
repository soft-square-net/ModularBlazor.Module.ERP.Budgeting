using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Budgeting.Core.AccountAggregate;
using ModularBlazor.Module.ERP.Budgeting.Core.BudgetAggregate;
using ModularBlazor.Module.ERP.Budgeting.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Budgeting.Infrastructure.Data;
using ModularBlazor.Module.ERP.Budgeting.UseCases;
using ModularBlazor.Module.ERP.Budgeting.UseCases.Budgets;
using ModularBlazor.Module.ERP.Budgeting.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Budgeting.IntegrationTests.Data;

/// <summary>Budgets on a real PostgreSQL built by the module's migrations, through the handlers.</summary>
public sealed class BudgetTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 3, 15, 9, 0, 0, TimeSpan.Zero);
    }

    private sealed class Access(string? user) : IAccessScopes
    {
        public string? UserId => user;
        public Task<bool> HasPermissionAsync(string permission, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> HasPermissionAsync(string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
        public Task<IReadOnlyList<string>> ScopesAsync(string permission, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>([]);
        public Task<IReadOnlyCollection<string>> PermissionsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyCollection<string>>([]);
        public Task<bool> UserHasPermissionAsync(string userId, string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
    }

    private static EfRepository<T> Repo<T>(BudgetingDbContext c) where T : class, IAggregateRoot => new(c);

    private static async Task<BudgetingDbContext> SeededAsync(PostgreSqlDatabase database, string tenant)
    {
        var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        context.Add(AccountCopy.Create("HQ", "5110", "Travel", "سفر", "Expense", "5", false, true, false, 1));
        context.Add(AccountCopy.Create("HQ", "4101", "Service revenue", "إيرادات", "Revenue", "4", false, true, false, 1));
        context.Add(AccountCopy.Create("HQ", "1101", "Cash", "نقدية", "Asset", null, false, true, false, 1));
        await context.SaveChangesAsync(Ct);
        return context;
    }

    private static CompanyDirectory Companies(BudgetingDbContext c) => new(Repo<CompanyCopy>(c), new NoCompanies());

    private static BudgetInput Input(string name = "Original", int year = 2027, decimal each = 100m) =>
        new(year, name, [new BudgetRowInput("5110", Enumerable.Repeat(each, 12).ToArray())]);

    private static async Task<Result<BudgetDto>> CreateAsync(BudgetingDbContext c, string user, BudgetInput? input = null) =>
        await new CreateBudgetHandler(Repo<Budget>(c), Repo<AccountCopy>(c), Companies(c), new Access(user), new Clock()).Handle(new CreateBudgetCommand("hq", input ?? Input()), Ct);

    private sealed class RecordingEvents : IIntegrationEvents
    {
        public List<(string Type, object Data, string Subject)> Published { get; } = [];

        public IntegrationEnvelope Publish(string type, object data, string subject, string? unitPath = null, string? orgId = null)
        {
            Published.Add((type, data, subject));
            return null!;
        }
    }

    private readonly RecordingEvents Events = new();

    private async Task<Result<BudgetDto>> MoveAsync(BudgetingDbContext c, string user, BudgetDto budget, BudgetStep step, string? reason = null) =>
        await new MoveBudgetHandler(Repo<Budget>(c), Repo<AccountCopy>(c), new Access(user), new Clock(), Events).Handle(new MoveBudgetCommand("HQ", budget.Id, budget.Version, step, reason), Ct);

    [Fact]
    public async Task ABudgetIsWrittenSubmittedApprovedByASecondPersonAndLocked()
    {
        await using var context = await SeededAsync(database, "bud1");

        var draft = (await CreateAsync(context, "ann")).Value;
        var submitted = await MoveAsync(context, "ann", draft, BudgetStep.Submit);
        var byTheSame = await MoveAsync(context, "ann", submitted.Value, BudgetStep.Approve);
        var byAnother = await MoveAsync(context, "bob", submitted.Value, BudgetStep.Approve);
        var edit = await new UpdateBudgetHandler(Repo<Budget>(context), Repo<AccountCopy>(context), new Access("ann"))
            .Handle(new UpdateBudgetCommand("HQ", draft.Id, byAnother.Value.Version, Input("Original", 2027, 5m)), Ct);
        var delete = await new DeleteBudgetHandler(Repo<Budget>(context)).Handle(new DeleteBudgetCommand("HQ", draft.Id), Ct);

        (draft.Year, draft.Name, draft.Status, draft.Currency, draft.ExpenseTotal, draft.RevenueTotal, draft.Rows.Count).ShouldBe((2027, "Original", "draft", "EGP", 1200m, 0m, 1));
        draft.Rows[0].NameEn.ShouldBe("Travel");
        draft.ExpenseMonths.ShouldAllBe(m => m == 100m);
        (submitted.Value.Status, submitted.Value.CanBeDecidedByMe).ShouldBe(("submitted", false));
        byTheSame.Status.ShouldBe(ResultStatus.Conflict);
        byTheSame.Errors.Single().ShouldContain("cannot approve");
        (byAnother.Value.Status, byAnother.Value.DecidedBy).ShouldBe(("approved", "bob"));
        edit.Status.ShouldBe(ResultStatus.Conflict);
        delete.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task EveryMoveSendsTheStatusAndThePlanApartByTypeAndARefusedMoveSendsNothing()
    {
        await using var context = await SeededAsync(database, "bud2e");
        var made = (await CreateAsync(context, "ann", new BudgetInput(2027, "Original", [new("5110", Enumerable.Repeat(10m, 12).ToArray()), new("4101", Enumerable.Repeat(100m, 12).ToArray())]))).Value;

        var submitted = await MoveAsync(context, "ann", made, BudgetStep.Submit);
        await MoveAsync(context, "ann", submitted.Value, BudgetStep.Approve); // refused: the same person
        var approved = await MoveAsync(context, "bob", submitted.Value, BudgetStep.Approve);

        Events.Published.Select(e => e.Type).ShouldBe(["erp-budgeting.status-changed.v1", "erp-budgeting.status-changed.v1"]);
        var sent = (BudgetStatusChanged)Events.Published[^1].Data;
        (sent.CompanyCode, sent.BudgetId, sent.Year, sent.Name, sent.Status, sent.Currency, sent.Version).ShouldBe(("HQ", made.Id, 2027, "Original", "approved", "EGP", approved.Value.Version));
        sent.RevenueMonths.ShouldAllBe(m => m == 100m);
        sent.ExpenseMonths.ShouldAllBe(m => m == 10m);
        ((BudgetStatusChanged)Events.Published[0].Data).Version.ShouldBeLessThan(sent.Version);
    }

    [Fact]
    public async Task AReplaySendsEveryBudgetAgainAtItsOwnVersionAndChangesNothing()
    {
        await using var context = await SeededAsync(database, "bud2r");
        var first = (await CreateAsync(context, "ann")).Value;
        var submitted = await MoveAsync(context, "ann", first, BudgetStep.Submit);
        var approved = (await MoveAsync(context, "bob", submitted.Value, BudgetStep.Approve)).Value;
        var second = (await CreateAsync(context, "ann", Input("Revised", 2027))).Value;
        Events.Published.Clear();

        var replayed = await new ReplayHandler(Repo<Budget>(context), Repo<AccountCopy>(context), Companies(context), new Access("ann"), Events).Handle(new ReplayCommand("hq"), Ct);

        replayed.Value.Sent.Select(s => (s.Event, s.Count)).ShouldBe([("erp-budgeting.status-changed.v1", 2)]);
        var sent = Events.Published.Select(e => (BudgetStatusChanged)e.Data).OrderBy(e => e.BudgetId).ToList();
        sent.Select(e => (e.BudgetId, e.Status, e.Version)).ShouldBe([(first.Id, "approved", approved.Version), (second.Id, "draft", second.Version)]);
        sent[0].ExpenseMonths.ShouldAllBe(m => m == 100m);
        Events.Published.Select(e => e.Subject).ShouldContain($"budget-status:HQ:{first.Id}:{approved.Version}");
        await using var read = database.For("bud2r");
        (await read.Budgets.OrderBy(b => b.Id).Select(b => b.Version).ToListAsync(Ct)).ShouldBe([approved.Version, second.Version]);
    }

    [Fact]
    public async Task TheLinesAreKeptAndReadBackAsRows()
    {
        await using var context = await SeededAsync(database, "bud2");
        var months = new decimal[12];
        months[0] = 10.5m; months[11] = 20m;

        var made = (await CreateAsync(context, "ann", new BudgetInput(2027, "Original", [new("5110", months), new("4101", Enumerable.Repeat(1m, 12).ToArray())]))).Value;
        (made.RevenueTotal, made.ExpenseTotal, made.RevenueMonths[3], made.ExpenseMonths[0]).ShouldBe((12m, 30.5m, 1m, 10.5m));

        await using var read = database.For("bud2");
        var budget = await read.Budgets.Include(b => b.Lines).SingleAsync(Ct);
        budget.Lines.Count.ShouldBe(14);
        budget.Total.ShouldBe(42.5m);
        var travel = budget.Rows.Single(r => r.AccountCode == "5110");
        (travel.Months[0], travel.Months[11], travel.Months[5]).ShouldBe((10.5m, 20m, 0m));
        made.Id.ShouldBe(budget.Id);
    }

    [Fact]
    public async Task ASecondBudgetOfTheSameYearAndNameIsRefusedInAnyCaseButAnotherNameOrYearIsFine()
    {
        await using var context = await SeededAsync(database, "bud3");
        await CreateAsync(context, "ann");

        var same = await CreateAsync(context, "ann", Input("ORIGINAL"));
        var revised = await CreateAsync(context, "ann", Input("Revised"));
        var nextYear = await CreateAsync(context, "ann", Input("Original", 2028));

        same.Status.ShouldBe(ResultStatus.Conflict);
        same.Errors.Single().ShouldContain("already a budget");
        revised.IsSuccess.ShouldBeTrue();
        nextYear.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task ABudgetOfAnUnknownCompanyIsNotFoundAndANonBudgetableAccountIsRefused()
    {
        await using var context = await SeededAsync(database, "bud4");

        var unknown = await new CreateBudgetHandler(Repo<Budget>(context), Repo<AccountCopy>(context), Companies(context), new Access("ann"), new Clock()).Handle(new CreateBudgetCommand("ZZ", Input()), Ct);

        unknown.Status.ShouldBe(ResultStatus.NotFound);
        await Should.ThrowAsync<DomainException>(async () => await CreateAsync(context, "ann", new BudgetInput(2027, "Original", [new("1101", Enumerable.Repeat(1m, 12).ToArray())])));
    }

    [Fact]
    public async Task ARejectedBudgetIsReopenedCorrectedAndSubmittedAgain()
    {
        await using var context = await SeededAsync(database, "bud5");
        var submitted = (await MoveAsync(context, "ann", (await CreateAsync(context, "ann")).Value, BudgetStep.Submit)).Value;

        var noReason = await Record.ExceptionAsync(async () => await MoveAsync(context, "bob", submitted, BudgetStep.Reject, " "));
        var rejected = (await MoveAsync(context, "bob", submitted, BudgetStep.Reject, "Too high")).Value;
        var reopened = (await MoveAsync(context, "ann", rejected, BudgetStep.Reopen)).Value;
        var corrected = (await new UpdateBudgetHandler(Repo<Budget>(context), Repo<AccountCopy>(context), new Access("ann"))
            .Handle(new UpdateBudgetCommand("HQ", reopened.Id, reopened.Version, Input("Original", 2027, 80m)), Ct)).Value;
        var again = (await MoveAsync(context, "ann", corrected, BudgetStep.Submit)).Value;

        noReason.ShouldBeOfType<DomainException>();
        (rejected.Status, rejected.RejectedReason, rejected.DecidedBy).ShouldBe(("rejected", "Too high", "bob"));
        reopened.Status.ShouldBe("draft");
        (again.Status, again.ExpenseTotal, again.RejectedReason).ShouldBe(("submitted", 960m, null));
    }

    [Fact]
    public async Task AStaleVersionAndAWrongMoveAreConflicts()
    {
        await using var context = await SeededAsync(database, "bud6");
        var draft = (await CreateAsync(context, "ann")).Value;

        var wrongMove = await MoveAsync(context, "bob", draft, BudgetStep.Approve);
        await MoveAsync(context, "ann", draft, BudgetStep.Submit);
        var stale = await MoveAsync(context, "ann", draft, BudgetStep.Submit);

        wrongMove.Status.ShouldBe(ResultStatus.Conflict);
        wrongMove.Errors.Single().ShouldContain("Only a submitted");
        stale.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task ASubmitFailsWhenFinanceSwitchedTheAccountOffAfterTheCopyOrTheBudgetIsEmpty()
    {
        await using var context = await SeededAsync(database, "bud7");
        var draft = (await CreateAsync(context, "ann")).Value;
        var empty = (await CreateAsync(context, "ann", new BudgetInput(2027, "Empty", []))).Value;
        var account = await context.Accounts.SingleAsync(a => a.Code == "5110", Ct);
        account.Apply("Travel", "سفر", "Expense", "5", false, false, false, 2);
        await context.SaveChangesAsync(Ct);

        var offAccount = await Record.ExceptionAsync(async () => await MoveAsync(context, "ann", draft, BudgetStep.Submit));
        var noAmounts = await Record.ExceptionAsync(async () => await MoveAsync(context, "ann", empty, BudgetStep.Submit));

        offAccount.ShouldBeOfType<DomainException>().Message.ShouldContain("5110");
        noAmounts.ShouldBeOfType<DomainException>().Message.ShouldContain("at least one amount");
    }

    [Fact]
    public async Task ACopyOfAnApprovedBudgetIsANewDraftAndTheSourceStaysLocked()
    {
        await using var context = await SeededAsync(database, "bud8");
        var approved = (await MoveAsync(context, "bob", (await MoveAsync(context, "ann", (await CreateAsync(context, "ann")).Value, BudgetStep.Submit)).Value, BudgetStep.Approve)).Value;
        var copy = new CopyBudgetHandler(Repo<Budget>(context), Repo<AccountCopy>(context), new Access("carl"), new Clock());

        var revised = await copy.Handle(new CopyBudgetCommand("HQ", approved.Id, 2027, "Revised", 110m), Ct);
        var taken = await copy.Handle(new CopyBudgetCommand("HQ", approved.Id, 2027, "Revised", 100m), Ct);
        var missing = await copy.Handle(new CopyBudgetCommand("HQ", 99999, 2028, "X", 100m), Ct);

        (revised.Value.Status, revised.Value.CopiedFrom, revised.Value.ExpenseTotal, revised.Value.CreatedBy, revised.Value.Id).ShouldBe(("draft", "2027 Original", 1320m, "carl", revised.Value.Id));
        revised.Value.Id.ShouldNotBe(approved.Id);
        taken.Status.ShouldBe(ResultStatus.Conflict);
        missing.Status.ShouldBe(ResultStatus.NotFound);
        (await new GetBudgetHandler(Repo<Budget>(context), Repo<AccountCopy>(context), new Access("ann")).Handle(new GetBudgetQuery("HQ", approved.Id), Ct)).Value.Status.ShouldBe("approved");
    }

    [Fact]
    public async Task APastedImportReplacesTheAccountsItNamesAndKeepsTheRest()
    {
        await using var context = await SeededAsync(database, "bud9");
        var draft = (await CreateAsync(context, "ann")).Value;
        var import = new ImportBudgetHandler(Repo<Budget>(context), Repo<AccountCopy>(context), new Access("ann"));

        var done = await import.Handle(new ImportBudgetCommand("HQ", draft.Id, draft.Version, "4101\t1200\n5110\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t0\t7"), Ct);
        var bad = await Record.ExceptionAsync(async () => await import.Handle(new ImportBudgetCommand("HQ", draft.Id, done.Value.Version, "4101\t5\n5110\tabc"), Ct));
        var none = await import.Handle(new ImportBudgetCommand("HQ", draft.Id, done.Value.Version, "  "), Ct);

        done.Value.Rows.Select(r => (r.AccountCode, r.Total)).ShouldBe([("4101", 1200m), ("5110", 7m)]);
        bad.ShouldBeOfType<DomainException>().Message.ShouldContain("Line 2");
        none.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task TheListIsNewestYearFirstAndFilteredByYearAndStatus()
    {
        await using var context = await SeededAsync(database, "bud10");
        var first = (await CreateAsync(context, "ann")).Value;
        await CreateAsync(context, "ann", Input("Original", 2028));
        await MoveAsync(context, "ann", first, BudgetStep.Submit);
        var list = new ListBudgetsHandler(Repo<Budget>(context), Companies(context), Repo<AccountCopy>(context));

        var all = (await list.Handle(new ListBudgetsQuery("HQ", null, null), Ct)).Value;
        var y2027 = (await list.Handle(new ListBudgetsQuery("HQ", 2027, null), Ct)).Value;
        var submitted = (await list.Handle(new ListBudgetsQuery("HQ", null, "submitted"), Ct)).Value;

        all.Select(b => b.Year).ShouldBe([2028, 2027]);
        y2027.ShouldHaveSingleItem().Status.ShouldBe("submitted");
        submitted.ShouldHaveSingleItem().Year.ShouldBe(2027);
        await Should.ThrowAsync<DomainException>(async () => await list.Handle(new ListBudgetsQuery("HQ", null, "nope"), Ct));
    }

    [Fact]
    public async Task OnlyADraftIsDeletedAndItsLinesGoWithIt()
    {
        await using var context = await SeededAsync(database, "bud11");
        var draft = (await CreateAsync(context, "ann")).Value;

        var deleted = await new DeleteBudgetHandler(Repo<Budget>(context)).Handle(new DeleteBudgetCommand("HQ", draft.Id), Ct);

        deleted.IsSuccess.ShouldBeTrue();
        (await context.Budgets.CountAsync(Ct)).ShouldBe(0);
        await using var read = database.For("bud11");
        (await read.Set<Budget>().CountAsync(Ct)).ShouldBe(0);
    }
}
