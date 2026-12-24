using soft.square.net.ModularBlazor.Abstractions;
using soft.square.net.ModularBlazor.Abstractions.Shell;

// Default settings of this client module: read by the WebApi's client-modules core module when the file is uploaded.
// Open to every signed-in user: what each one may do is decided by the API (erp-budgeting.* permissions in the user's
// tenant), and the page shows its answer.
[assembly: ClientModule(Name = "Budgeting", Layout = "default", RoutePrefixes = new[] { "erp-budgeting" },
    Dependencies = new[] { "ModularBlazor.Module.ERP.Budgeting.Client" }, Styles = new[] { "erp-budgeting.css" })]

// Its group in the main menu. The title is English; i18n/ar.json translates it.
[assembly: MenuGroup("budgeting", "Budgeting", Icon = "chart-bar", Order = 59)]
[assembly: MenuLink("erp-budgeting-dashboard", "Dashboard", "erp-budgeting/dashboard", Parent = "budgeting", Order = 0)]
[assembly: MenuLink("erp-budgeting-budgets", "Budgets", "erp-budgeting/budgets", Parent = "budgeting", Order = 10)]
