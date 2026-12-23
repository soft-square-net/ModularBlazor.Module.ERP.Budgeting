using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Budgeting.Core.AccountAggregate;
using ModularBlazor.Module.ERP.Budgeting.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Budgeting.UseCases;
using ModularBlazor.Module.ERP.Budgeting.UseCases.Accounts;
using ModularBlazor.Module.ERP.Budgeting.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Budgeting.IntegrationTests.Data;

/// <summary>The account copy, kept from Finance's events, and the list of accounts a budget may name, on a real PostgreSQL built by the module's migrations.</summary>
public sealed class AccountCopyTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private static IntegrationEnvelope Envelope(AccountChanged account) =>
        new(Guid.NewGuid(), BudgetingEvents.AccountChanged, "copy", $"account:{account.CompanyCode}:{account.Code}", DateTimeOffset.UnixEpoch, "test", "erp-finance",
            System.Text.Json.JsonSerializer.SerializeToElement(account, IntegrationEnvelope.JsonOptions));

    private static async Task HandleAsync(Infrastructure.Data.BudgetingDbContext context, AccountChanged account)
    {
        // The platform saves with the inbox row; the test saves in its place.
        await new AccountChangedHandler(new EfRepository<AccountCopy>(context)).HandleAsync(Envelope(account), Ct);
        await context.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task TheHandlerMakesTheCopyThenUpdatesItAndIgnoresAnOlderVersion()
    {
        await using var context = database.For("acc1");

        await HandleAsync(context, new AccountChanged("hq", "5110", "Travel", "سفر", "Expense", "5", false, true, false, 1));
        await HandleAsync(context, new AccountChanged("HQ", "5110", "Travel and stay", "سفر وإقامة", "Expense", "5", false, true, false, 3));
        await HandleAsync(context, new AccountChanged("HQ", "5110", "Old", "قديم", "Asset", null, true, false, true, 2));

        await using var read = database.For("acc1");
        var copy = await read.Accounts.SingleAsync(Ct);
        (copy.CompanyCode, copy.Code, copy.NameEn, copy.Type, copy.SourceVersion, copy.CanBeBudgeted).ShouldBe(("HQ", "5110", "Travel and stay", "Expense", 3, true));
    }

    [Fact]
    public async Task TheListHoldsTheCompanysAccountsAndTheBudgetableOnesAreOnlyRevenueAndExpenseLeaves()
    {
        await using var context = database.For("acc2");
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        await context.SaveChangesAsync(Ct);
        await HandleAsync(context, new AccountChanged("HQ", "5", "Expenses", "المصروفات", "Expense", null, true, true, false, 1));
        await HandleAsync(context, new AccountChanged("HQ", "5110", "Travel", "سفر", "Expense", "5", false, true, false, 1));
        await HandleAsync(context, new AccountChanged("HQ", "4100", "Sales", "مبيعات", "Revenue", null, false, true, false, 1));
        await HandleAsync(context, new AccountChanged("HQ", "1101", "Cash", "نقدية", "Asset", null, false, true, false, 1));
        await HandleAsync(context, new AccountChanged("HQ", "5199", "Gone", "ملغى", "Expense", "5", false, true, true, 1));
        await HandleAsync(context, new AccountChanged("OTH", "5110", "Other company", "شركة أخرى", "Expense", null, false, true, false, 1));
        var handler = new ListAccountsHandler(new CompanyDirectory(new EfRepository<CompanyCopy>(context), new NoCompanies()), new EfRepository<AccountCopy>(context));

        var all = (await handler.Handle(new ListAccountsQuery("hq", null, false), Ct)).Value;
        var budgetable = (await handler.Handle(new ListAccountsQuery("hq", null, true), Ct)).Value;
        var found = (await handler.Handle(new ListAccountsQuery("hq", "سفر", false), Ct)).Value;
        var unknown = await handler.Handle(new ListAccountsQuery("NOPE", null, false), Ct);

        all.Select(a => a.Code).ShouldBe(["1101", "4100", "5", "5110"]); // the removed one and the other company's are left out
        budgetable.Select(a => a.Code).ShouldBe(["4100", "5110"]);
        found.Select(a => a.Code).ShouldBe(["5110"]);
        unknown.Status.ShouldBe(Ardalis.Result.ResultStatus.NotFound);
    }
}
