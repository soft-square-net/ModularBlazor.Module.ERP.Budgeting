using ModularBlazor.Module.ERP.Budgeting.Admin.Pages;

namespace ModularBlazor.Module.ERP.Budgeting.Admin.Tests;

public sealed class BudgetsPageTests : BudgetingTestContext
{
    private IRenderedComponent<Budgets> Render()
    {
        var page = Render<Budgets>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-budgeting/budgets/HQ")));
        page.WaitForAssertion(() => page.Find("#rp-count"));
        return page;
    }

    private void OpenBudget(IRenderedComponent<Budgets> page)
    {
        // The list is a MudTail table; the card opens as the table reports a row click, which the page handles by id.
        page.InvokeAsync(() => page.Instance.GetType().GetMethod("OpenAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(page.Instance, ["7"]));
        page.WaitForAssertion(() => page.Find("#rp-budget-card"));
    }

    [Fact]
    public void ItListsTheBudgetsOfTheFirstCompanyAndCountsThem()
    {
        var page = Render();

        page.Find("#rp-count").TextContent.ShouldContain("1");
        page.FindAll("#rp-company option").Select(o => o.GetAttribute("value")).ShouldBe(["HQ"]);
        page.FindAll("#rp-f-status option").Select(o => o.GetAttribute("value")).ShouldBe(["", "draft", "submitted", "approved", "rejected"]);
    }

    [Fact]
    public void ANewBudgetOffersTheBudgetableAccountsAndOneEmptyRowOfTwelveMonths()
    {
        var page = Render();

        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-budget-form"));

        page.FindAll(".rp-r-account option").Select(o => o.GetAttribute("value")).ShouldBe(["", "4101", "5110"]);
        page.FindAll(".rp-form-row").Count.ShouldBe(1);
        page.FindAll(".rp-r-month").Count.ShouldBe(12);
        Api.Calls.ShouldContain(("GET", "/api/erp-budgeting/accounts/HQ"));
    }

    [Fact]
    public void ARowIsAddedAndRemoved()
    {
        var page = Render();
        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-budget-form"));

        page.Find("#rp-add-row").Click();
        page.FindAll(".rp-form-row").Count.ShouldBe(2);
        page.FindAll(".rp-r-remove")[0].Click();

        page.FindAll(".rp-form-row").Count.ShouldBe(1);
    }

    [Fact]
    public void SavingANewBudgetPostsItsYearNameAndRowsAndShowsTheGrid()
    {
        var page = Render();
        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-budget-form"));

        page.Find("#rp-b-year").Change("2027");
        page.Find("#rp-b-name").Change("Original");
        page.Find(".rp-r-account").Change("5110");
        page.FindAll(".rp-r-month")[0].Change("100");
        page.Find("#rp-budget-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-budgeting/budgets/HQ")));
        var body = Api.Bodies["POST /api/erp-budgeting/budgets/HQ"];
        body.ShouldContain("\"year\":2027");
        body.ShouldContain("\"name\":\"Original\"");
        body.ShouldContain("\"accountCode\":\"5110\"");
        page.WaitForAssertion(() => page.Find("#rp-budget-status").TextContent.ShouldBe("Draft"));
        page.Find("#rp-grid-revenue").TextContent.ShouldBe("0.00");
        page.Find("#rp-grid-expenses").TextContent.ShouldBe("1,200.00");
        page.FindAll("tr[data-grid-total]").Select(r => r.GetAttribute("data-grid-total")).ShouldBe(["Revenue", "Expense"]);
        page.FindAll("#rp-budget-rows tbody tr").Count.ShouldBe(1);
    }

    [Fact]
    public void ADraftCanBeSubmittedAndThenOnlyASecondPersonDecides()
    {
        var page = Render();
        OpenBudget(page);

        page.Find("#rp-submit").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-budgeting/budgets/HQ/7/submit")));
        page.WaitForAssertion(() => page.Find("#rp-budget-status").TextContent.ShouldBe("Submitted"));
        page.FindAll("#rp-approve").Count.ShouldBe(0); // the fake says the signed-in user submitted it
        page.Find("#rp-second-person").TextContent.ShouldContain("second person");
    }

    [Fact]
    public void ASubmittedBudgetShowsApproveAndRejectToAnotherPerson()
    {
        Api.Answers["/api/erp-budgeting/budgets/HQ/7"] = FakeApi.Budget("submitted", canDecide: true);
        var page = Render();
        OpenBudget(page);

        page.Find("#rp-approve").ShouldNotBeNull();
        page.Find("#rp-reject").Click();

        page.Find("#rp-reject-reason").ShouldNotBeNull();
    }

    [Fact]
    public void AnApprovedBudgetIsLockedAndOffersOnlyACopy()
    {
        Api.Answers["/api/erp-budgeting/budgets/HQ/7"] = FakeApi.Budget("approved");
        var page = Render();
        OpenBudget(page);

        page.FindAll("#rp-edit, #rp-submit, #rp-delete, #rp-import").Count.ShouldBe(0);
        page.Find("#rp-copy").Click();
        page.Find("#rp-copy-year").GetAttribute("value").ShouldBe("2028");
        page.Find("#rp-copy-percent").GetAttribute("value").ShouldBe("100");
        page.Find("#rp-copy-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-budgeting/budgets/HQ/7/copy")));
        Api.Bodies["POST /api/erp-budgeting/budgets/HQ/7/copy"].ShouldContain("\"year\":2028");
    }

    [Fact]
    public void PastedRowsAreSentToTheImportEndpoint()
    {
        var page = Render();
        OpenBudget(page);

        page.Find("#rp-import").Click();
        page.Find("#rp-import-text").Change("5110\t1200");
        page.Find("#rp-import-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-budgeting/budgets/HQ/7/import")));
        Api.Bodies["POST /api/erp-budgeting/budgets/HQ/7/import"].ShouldContain("5110");
    }

    [Fact]
    public void ComparingShowsRevenueAndExpensesApartWithAStandingInWordsForEachAccount()
    {
        var page = Render();
        OpenBudget(page);

        page.Find("#rp-compare").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-budgeting/budgets/HQ/7/actual")));
        page.WaitForAssertion(() => page.Find("#rp-comparison-rows"));
        page.FindAll("#rp-comparison-rows tr[data-account]").Select(r => r.GetAttribute("data-account")).ShouldBe(["4101", "5110", "5199"]);
        page.FindAll("tr[data-total]").Select(r => r.GetAttribute("data-total")).ShouldBe(["Revenue", "Expense"]);
        page.Find("tr[data-account='5110'] .rp-standing").TextContent.ShouldBe("Over budget");
        page.Find("tr[data-account='5110']").ClassList.ShouldContain("rp-standing-over");
        page.Find("tr[data-account='5199'] .rp-standing").TextContent.ShouldBe("Near the limit");
        page.Find("tr[data-account='4101'] .rp-standing").TextContent.ShouldBe("Within budget");
        page.Find("tr[data-account='5110']").TextContent.ShouldContain("103.3%");
        page.FindAll("#rp-through option").Count.ShouldBe(12);
    }

    [Fact]
    public void ChoosingAnotherMonthAsksForThatMonth()
    {
        var page = Render();
        OpenBudget(page);
        page.Find("#rp-compare").Click();
        page.WaitForAssertion(() => page.Find("#rp-through"));

        page.Find("#rp-through").Change("5");

        page.WaitForAssertion(() => Api.Requests.ShouldContain("GET /api/erp-budgeting/budgets/HQ/7/actual?through=5"));
    }

    [Fact]
    public void ExportingTheBudgetOffersTheFileAsADownloadLink()
    {
        var page = Render();
        OpenBudget(page);

        page.Find("#rp-budget-card .rp-export-button").Click();

        page.WaitForAssertion(() => page.Find("#rp-budget-card a.rp-download").GetAttribute("download").ShouldBe("budget-HQ-2027-7.xlsx"));
        page.Find("#rp-budget-card a.rp-download").GetAttribute("href").ShouldEndWith("base64,AQID");
    }

    [Fact]
    public void ExportingTheComparisonAsksForThePickedMonth()
    {
        var page = Render();
        OpenBudget(page);
        page.Find("#rp-compare").Click();
        page.WaitForAssertion(() => page.Find("#rp-comparison"));

        page.Find("#rp-comparison .rp-export-button").Click();

        page.WaitForAssertion(() => page.Find("#rp-comparison a.rp-download").GetAttribute("download").ShouldBe("budget-vs-actual-HQ-2027-7-m03.xlsx"));
        Api.Requests.ShouldContain(r => r.StartsWith("GET /api/erp-budgeting/budgets/HQ/7/actual/export"));
    }
}
