using System.Net;
using System.Text;
using Microsoft.Extensions.Localization;
using soft.square.net.ModularBlazor.Abstractions.MudTail;
using soft.square.net.ModularBlazor.Abstractions.Shell;
using soft.square.net.Share.All.Localization;

namespace ModularBlazor.Module.ERP.Budgeting.Admin.Tests;

/// <summary>What every component test registers: the module's texts through the platform's own localizer, a fake API.</summary>
public abstract class BudgetingTestContext : BunitContext
{
    protected FakeApi Api { get; } = new();

    protected BudgetingTestContext()
    {
        // The host's localizer: each assembly's embedded i18n/{culture}.json, keys are the English texts.
        Services.AddSingleton<IStringLocalizerFactory>(new EmbeddedJsonStringLocalizerFactory());
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(Api) { BaseAddress = new Uri("http://localhost/") });
        Services.AddSingleton(factory);
        Services.AddScoped<MudTailRuntime>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        ComponentFactories.AddStub<PageHeader>();
    }

    /// <summary>Runs <paramref name="test"/> with the UI in <paramref name="culture"/>, as a user who chose that language.</summary>
    protected static void InCulture(string culture, Action test)
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(culture);
            test();
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }
}

/// <summary>The module's API, answered from memory; every call is recorded.</summary>
public sealed class FakeApi : HttpMessageHandler
{
    public List<(string Method, string Path)> Calls { get; } = [];

    /// <summary>The paths a POST creates something at: answered 201, as the API does.</summary>
    public HashSet<string> Created { get; } = ["/api/erp-budgeting/budgets/HQ", "/api/erp-budgeting/budgets/HQ/7/copy"];

    /// <summary>The body of each call that had one, by "METHOD path".</summary>
    public Dictionary<string, string> Bodies { get; } = [];

    public Dictionary<string, string> Answers { get; } = new()
    {
        ["/api/erp-masterdata/companies"] = """
            [ { "code": "HQ", "nameEn": "Nile Press", "nameAr": "دار النيل", "baseCurrency": "EGP" } ]
            """,
        ["/api/erp-budgeting/accounts/HQ"] = """
            [ { "companyCode": "HQ", "code": "4101", "nameEn": "Service revenue", "nameAr": "إيرادات الخدمات", "type": "Revenue", "parentCode": "4", "isGroup": false, "isActive": true, "canBeBudgeted": true },
              { "companyCode": "HQ", "code": "5110", "nameEn": "Travel", "nameAr": "سفر", "type": "Expense", "parentCode": "5", "isGroup": false, "isActive": true, "canBeBudgeted": true } ]
            """,
        ["/api/erp-budgeting/budgets/HQ"] = """
            [ { "id": 7, "companyCode": "HQ", "year": 2027, "name": "Original", "status": "draft", "currency": "EGP", "total": 1200.00, "accounts": 1, "createdAt": "2027-03-15T09:00:00+00:00" } ]
            """,
        ["POST /api/erp-budgeting/budgets/HQ"] = Budget("draft"),
        ["/api/erp-budgeting/budgets/HQ/7"] = Budget("draft"),
        ["PUT /api/erp-budgeting/budgets/HQ/7"] = Budget("draft"),
        ["POST /api/erp-budgeting/budgets/HQ/7/submit"] = Budget("submitted"),
        ["POST /api/erp-budgeting/budgets/HQ/7/import"] = Budget("draft"),
        ["POST /api/erp-budgeting/budgets/HQ/7/copy"] = Budget("draft", id: 8, year: 2028),
        ["/api/erp-budgeting/dashboard/HQ"] = """
            { "companyCode": "HQ", "nameEn": "Nile Press", "nameAr": "دار النيل", "baseCurrency": "EGP", "generatedAt": "2027-03-15T09:00:00+00:00", "tiles": [] }
            """,
    };

    /// <summary>A budget as the API answers it: one row (Travel, 100 a month); <paramref name="canDecide"/> is false for the person who submitted it.</summary>
    public static string Budget(string status, bool canDecide = false, int id = 7, int year = 2027) => $$"""
        { "id": {{id}}, "companyCode": "HQ", "year": {{year}}, "name": "Original", "status": "{{status}}", "currency": "EGP", "total": 1200.00,
          "rows": [ { "accountCode": "5110", "nameEn": "Travel", "nameAr": "سفر", "type": "Expense", "months": [100,100,100,100,100,100,100,100,100,100,100,100], "total": 1200.00 } ],
          "monthTotals": [100,100,100,100,100,100,100,100,100,100,100,100],
          "createdAt": "2027-03-15T09:00:00+00:00", "createdBy": "ann", "submittedAt": null, "submittedBy": null, "decidedAt": null, "decidedBy": null, "rejectedReason": null,
          "copiedFrom": null, "canBeDecidedByMe": {{(canDecide ? "true" : "false")}}, "version": 1 }
        """;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath.TrimEnd('/');
        Calls.Add((request.Method.Method, path));
        if (request.Content is { } content) Bodies[$"{request.Method.Method} {path}"] = await content.ReadAsStringAsync(cancellationToken);
        var json = Answers.TryGetValue($"{request.Method.Method} {path}", out var specific) ? specific : Answers.GetValueOrDefault(path);
        return json is not null
            ? new HttpResponseMessage(request.Method == HttpMethod.Post && Created.Contains(path) ? HttpStatusCode.Created : HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }
            : new HttpResponseMessage(HttpStatusCode.NotFound);
    }
}
