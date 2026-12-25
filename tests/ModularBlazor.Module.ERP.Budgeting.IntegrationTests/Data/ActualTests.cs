using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Budgeting.Core.AccountAggregate;
using ModularBlazor.Module.ERP.Budgeting.Core.ActualAggregate;
using ModularBlazor.Module.ERP.Budgeting.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Budgeting.Infrastructure.Data;
using ModularBlazor.Module.ERP.Budgeting.UseCases;
using ModularBlazor.Module.ERP.Budgeting.UseCases.Actuals;
using ModularBlazor.Module.ERP.Budgeting.UseCases.Budgets;
using ModularBlazor.Module.ERP.Budgeting.Core.BudgetAggregate;
using ModularBlazor.Module.ERP.Budgeting.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Budgeting.IntegrationTests.Data;

/// <summary>The copy of Finance's posted entries by account and month, and the actuals read from it, on a real PostgreSQL built by the module's migrations.</summary>
public sealed class ActualTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private static IntegrationEnvelope Envelope(JournalPosted entry) =>
        new(Guid.NewGuid(), BudgetingEvents.JournalPosted, "copy", $"entry:{entry.CompanyCode}:{entry.Number}", DateTimeOffset.UnixEpoch, "test", "erp-finance",
            System.Text.Json.JsonSerializer.SerializeToElement(entry, IntegrationEnvelope.JsonOptions));

    private static async Task PostAsync(BudgetingDbContext context, string number, DateOnly date, params JournalPostedLine[] lines)
    {
        // The platform saves with the inbox row; the test saves in its place.
        await new JournalPostedHandler(new EfRepository<PostedEntryMark>(context), new EfRepository<ActualBalance>(context)).HandleAsync(Envelope(new JournalPosted("hq", number, date, lines)), Ct);
        await context.SaveChangesAsync(Ct);
    }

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

    private static ActualsHandler Handler(BudgetingDbContext c) =>
        new(new CompanyDirectory(new EfRepository<CompanyCopy>(c), new NoCompanies()), new EfRepository<ActualBalance>(c), new EfRepository<AccountCopy>(c));

    [Fact]
    public async Task EntriesAddUpByAccountAndMonthAndTheSameEntryTwiceCountsOnce()
    {
        await using var context = await SeededAsync(database, "act1");

        await PostAsync(context, "JV-1", new(2027, 3, 5), new("5110", 100m, 0m), new("1101", 0m, 100m));
        await PostAsync(context, "JV-2", new(2027, 3, 20), new("5110", 50m, 0m), new("5110", 0m, 10m), new("1101", 0m, 40m));
        await PostAsync(context, "JV-2", new(2027, 3, 20), new("5110", 50m, 0m), new("5110", 0m, 10m), new("1101", 0m, 40m)); // a replay
        await PostAsync(context, "JV-3", new(2027, 4, 1), new("5110", 7m, 0m), new("1101", 0m, 7m));

        await using var read = database.For("act1");
        var travel = await read.ActualBalances.Where(b => b.Account == "5110").OrderBy(b => b.Month).ToListAsync(Ct);
        travel.Select(b => (b.Year, b.Month, b.Debit, b.Credit)).ShouldBe([(2027, 3, 150m, 10m), (2027, 4, 7m, 0m)]);
        (await read.PostedEntryMarks.CountAsync(Ct)).ShouldBe(3);
    }

    [Fact]
    public async Task TheActualsAreTheRevenueAndExpenseAccountsByMonthWithTheRightSide()
    {
        await using var context = await SeededAsync(database, "act2");
        await PostAsync(context, "JV-1", new(2027, 1, 10), new("5110", 100m, 0m), new("4101", 0m, 100m));
        await PostAsync(context, "JV-2", new(2027, 2, 10), new("1101", 500m, 0m), new("4101", 0m, 500m));
        await PostAsync(context, "JV-3", new(2027, 2, 12), new("4101", 30m, 0m), new("1101", 0m, 30m)); // a sales return
        await PostAsync(context, "JV-4", new(2026, 12, 31), new("5110", 999m, 0m), new("1101", 0m, 999m)); // another year
        await PostAsync(context, "JV-6", new(2027, 6, 1), new("5110", 198.4615m, 0m), new("1101", 0m, 198.4615m)); // Finance posts four decimals
        await PostAsync(context, "JV-5", new(2027, 5, 1), new("9999", 5m, 0m), new("1101", 0m, 5m)); // an account the copy does not know

        var actuals = (await Handler(context).Handle(new ActualsQuery("hq", 2027), Ct)).Value;

        (actuals.CompanyCode, actuals.Year, actuals.Currency).ShouldBe(("HQ", 2027, "EGP"));
        actuals.Rows.Select(r => (r.AccountCode, r.Type, r.Total)).ShouldBe([("4101", "Revenue", 570m), ("5110", "Expense", 298.4615m)]);
        actuals.Rows[0].Months[0].ShouldBe(100m);
        actuals.Rows[0].Months[1].ShouldBe(470m);
        actuals.Rows[1].Months[0].ShouldBe(100m);
        (actuals.RevenueMonths[0], actuals.RevenueMonths[1], actuals.RevenueTotal).ShouldBe((100m, 470m, 570m));
        (actuals.ExpenseMonths[0], actuals.ExpenseTotal).ShouldBe((100m, 298.4615m));
    }

    [Fact]
    public async Task ACompanyWithoutEntriesHasNoRowsAndAnUnknownCompanyIsNotFound()
    {
        await using var context = await SeededAsync(database, "act3");

        var none = (await Handler(context).Handle(new ActualsQuery("HQ", 2027), Ct)).Value;
        var unknown = await Handler(context).Handle(new ActualsQuery("ZZ", 2027), Ct);

        none.Rows.ShouldBeEmpty();
        (none.RevenueTotal, none.ExpenseTotal).ShouldBe((0m, 0m));
        unknown.Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class Access : soft.square.net.WebApi.Contracts.Security.IAccessScopes
    {
        public string? UserId => "ann";
        public Task<bool> HasPermissionAsync(string permission, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> HasPermissionAsync(string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
        public Task<IReadOnlyList<string>> ScopesAsync(string permission, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>([]);
        public Task<IReadOnlyCollection<string>> PermissionsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyCollection<string>>([]);
        public Task<bool> UserHasPermissionAsync(string userId, string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
    }

    private static CompareBudgetHandler Compare(BudgetingDbContext c, DateTimeOffset? now = null, decimal warn = 90m, decimal over = 100m) =>
        new(new EfRepository<Budget>(c), new EfRepository<ActualBalance>(c), new EfRepository<AccountCopy>(c),
            Microsoft.Extensions.Options.Options.Create(new BudgetingOptions { WarningPercent = warn, OverPercent = over }), new FixedClock(now ?? new(2027, 12, 31, 0, 0, 0, TimeSpan.Zero)));

    [Fact]
    public async Task ABudgetIsComparedWithWhatWasPostedThroughTheChosenMonth()
    {
        await using var context = await SeededAsync(database, "cmp1");
        // Travel budgeted 100 a month, revenue 1000 a month; March: travel 95 spent (warning), April: 20 more (over); a refund of 10 in February on revenue.
        var created = await new CreateBudgetHandler(new EfRepository<Budget>(context), new EfRepository<AccountCopy>(context), new CompanyDirectory(new EfRepository<CompanyCopy>(context), new NoCompanies()), new Access(), new FixedClock(DateTimeOffset.UnixEpoch))
            .Handle(new CreateBudgetCommand("HQ", new BudgetInput(2027, "Original", [new("5110", Enumerable.Repeat(100m, 12).ToArray()), new("4101", Enumerable.Repeat(1000m, 12).ToArray())])), Ct);
        await PostAsync(context, "JV-1", new(2027, 1, 5), new("5110", 50m, 0m), new("1101", 0m, 50m));
        await PostAsync(context, "JV-2", new(2027, 2, 5), new("1101", 900m, 0m), new("4101", 0m, 900m));
        await PostAsync(context, "JV-3", new(2027, 2, 9), new("4101", 10m, 0m), new("1101", 0m, 10m));
        await PostAsync(context, "JV-4", new(2027, 3, 5), new("5110", 45m, 0m), new("1101", 0m, 45m));
        await PostAsync(context, "JV-5", new(2027, 4, 5), new("5110", 20m, 0m), new("1101", 0m, 20m));
        await PostAsync(context, "JV-6", new(2027, 3, 6), new("1101", 1m, 0m), new("5112", 0m, 1m)); // an account that is not in the copy as revenue or expense

        var march = (await Compare(context).Handle(new CompareBudgetQuery("HQ", created.Value.Id, 3), Ct)).Value;
        var april = (await Compare(context).Handle(new CompareBudgetQuery("HQ", created.Value.Id, 4), Ct)).Value;

        march.Through.ShouldBe(3);
        var travel = march.Rows.Single(x => x.AccountCode == "5110");
        (travel.BudgetSoFar, travel.ActualSoFar, travel.Difference, travel.PercentUsed, travel.Standing).ShouldBe((300m, 95m, -205m, 31.7m, "ok"));
        var aprilTravel = april.Rows.Single(x => x.AccountCode == "5110");
        (aprilTravel.ActualSoFar, aprilTravel.PercentUsed, aprilTravel.Standing).ShouldBe((115m, 28.8m, "ok"));
        var revenue = march.Rows.Single(x => x.AccountCode == "4101");
        (revenue.ActualSoFar, revenue.Standing).ShouldBe((890m, "ok"));
        march.Rows.Select(x => x.AccountCode).ShouldBe(["4101", "5110"]);
        var totals = march.Totals.ToDictionary(x => x.Type);
        (totals["Revenue"].BudgetSoFar, totals["Revenue"].ActualSoFar, totals["Revenue"].BudgetYear).ShouldBe((3000m, 890m, 12000m));
        (totals["Expense"].BudgetSoFar, totals["Expense"].ActualSoFar, totals["Expense"].ActualYear).ShouldBe((300m, 95m, 115m));
    }

    [Fact]
    public async Task TheLimitsComeFromTheOptionsAndSpendingWithoutABudgetIsAnOverRow()
    {
        await using var context = await SeededAsync(database, "cmp2");
        var created = await new CreateBudgetHandler(new EfRepository<Budget>(context), new EfRepository<AccountCopy>(context), new CompanyDirectory(new EfRepository<CompanyCopy>(context), new NoCompanies()), new Access(), new FixedClock(DateTimeOffset.UnixEpoch))
            .Handle(new CreateBudgetCommand("HQ", new BudgetInput(2027, "Original", [new("4101", Enumerable.Repeat(10m, 12).ToArray())])), Ct);
        await PostAsync(context, "JV-1", new(2027, 1, 5), new("5110", 5m, 0m), new("1101", 0m, 5m)); // travel has no budget

        var cmp = (await Compare(context, warn: 50m, over: 80m).Handle(new CompareBudgetQuery("HQ", created.Value.Id, null), Ct)).Value;

        (cmp.WarningPercent, cmp.OverPercent).ShouldBe((50m, 80m));
        var travel = cmp.Rows.Single(x => x.AccountCode == "5110");
        (travel.BudgetSoFar, travel.ActualSoFar, travel.PercentUsed, travel.Standing).ShouldBe((0m, 5m, null, "over"));
    }

    [Fact]
    public async Task TheMonthDefaultsToThisMonthForTheCurrentYearAndDecemberForAnotherYear()
    {
        await using var context = await SeededAsync(database, "cmp3");
        var handler = new CreateBudgetHandler(new EfRepository<Budget>(context), new EfRepository<AccountCopy>(context), new CompanyDirectory(new EfRepository<CompanyCopy>(context), new NoCompanies()), new Access(), new FixedClock(DateTimeOffset.UnixEpoch));
        var current = (await handler.Handle(new CreateBudgetCommand("HQ", new BudgetInput(2027, "Original", [])), Ct)).Value;
        var past = (await handler.Handle(new CreateBudgetCommand("HQ", new BudgetInput(2026, "Original", [])), Ct)).Value;
        var inJune = new DateTimeOffset(2027, 6, 15, 0, 0, 0, TimeSpan.Zero);

        (await Compare(context, inJune).Handle(new CompareBudgetQuery("HQ", current.Id, null), Ct)).Value.Through.ShouldBe(6);
        (await Compare(context, inJune).Handle(new CompareBudgetQuery("HQ", past.Id, null), Ct)).Value.Through.ShouldBe(12);
        (await Compare(context, inJune).Handle(new CompareBudgetQuery("HQ", current.Id, 13), Ct)).Status.ShouldBe(Ardalis.Result.ResultStatus.Invalid);
        (await Compare(context, inJune).Handle(new CompareBudgetQuery("HQ", 99999, null), Ct)).Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
    }
}
