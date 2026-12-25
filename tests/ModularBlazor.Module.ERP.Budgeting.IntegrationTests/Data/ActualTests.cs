using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Budgeting.Core.AccountAggregate;
using ModularBlazor.Module.ERP.Budgeting.Core.ActualAggregate;
using ModularBlazor.Module.ERP.Budgeting.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Budgeting.Infrastructure.Data;
using ModularBlazor.Module.ERP.Budgeting.UseCases;
using ModularBlazor.Module.ERP.Budgeting.UseCases.Actuals;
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
}
