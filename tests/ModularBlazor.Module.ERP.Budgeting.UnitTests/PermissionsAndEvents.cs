using ModularBlazor.Module.ERP.Budgeting.UseCases;

namespace ModularBlazor.Module.ERP.Budgeting.UnitTests;

public sealed class PermissionsAndEvents
{
    [Fact]
    public void ThePermissionsAreUnderThePrefixAndApprovalIsApartFromWriting()
    {
        BudgetingPermissions.All.Select(p => p.Name).ShouldBe(["erp-budgeting.read", "erp-budgeting.budgets.read", "erp-budgeting.budgets.write", "erp-budgeting.budgets.approve", "erp-budgeting.export", "erp-budgeting.replay"]);
        BudgetingPermissions.All.ShouldAllBe(p => p.Name.StartsWith("erp-budgeting."));
    }

    [Fact]
    public void TheCompanyAndAccountEventsAreRead() =>
        BudgetingEvents.Subscriptions.ShouldBe(["erp-masterdata.company-changed.v1", "erp-finance.account-changed.v1", "erp-finance.journal-posted.v1"]);
}
