# ModularBlazor.Module.ERP.Budgeting

Budgeting for the ModularBlazor ERP: budgets per account and month, compared with what Finance posted. See `erp-architecture-plan.md`, phase 13 (slices B0 to B5).

**Status: B0 (module version 0.1.0).** The module itself: its own copies of MasterData's companies (`erp-masterdata.company-changed.v1`) and of Finance's chart of accounts (`erp-finance.account-changed.v1`), one permission, an empty dashboard and the list of accounts a budget may name. No budget yet.

- **API** (`/api/erp-budgeting`): `dashboard/{company}` (header only until B4) and `accounts/{company}?search=&budgetableOnly=` (up to 500 accounts, by code; the removed ones are left out). Needs `erp-budgeting.read`.
- **Accounts that take a budget:** revenue and expense accounts that are not groups, are active and were not deleted in Finance. Equity, assets and liabilities do not.
- **A company or account the module has not heard of** (made before Budgeting was installed): the company is asked of MasterData once, as the caller. Accounts are not asked for: Finance's replay sends the chart again for a module added later (`POST /api/erp-finance/replay/{company}?events=account-changed`, added to Finance's replay for this module; run it once after installing Budgeting).
- **Screen** (menu *Budgeting*): *Dashboard*, MudTail's page header and plain markup for the company picker and the cards (MudTail has no card or form components yet).

## Plan

| Slice | Delivers |
| --- | --- |
| B0 **Built (local)** | This repo: the module, company and account copies, permission, dashboard, added to the Suite as the thirteenth module |
| B1 | Budgets: per company, year and version; lines per account and month; paste import; copy; approve by a second person |
| B2 | Actuals: a copy of the posted lines from `erp-finance.journal-posted.v1` |
| B3 | Budget against actual per account and month, year to date, warning and over limits |
| B4 | Excel; a tenth tile on Reporting's dashboard through an event |
| B5 | Run in the Suite against Finance's trial balance; replay for a module added later |

Assumed until answered: budgets per account and month in the company's base currency, approved by a second person, no cost centres (Finance's posted lines carry none), no commitments.

## Layout

Same layers as the other ERP modules: `Core` (company and account copies), `UseCases`, `Infrastructure` (EF Core, migrations for PostgreSQL, SQL Server, MySQL and Oracle, tested on PostgreSQL only, HTTP to MasterData), `Web` (module entry, endpoints), `Client` (NSwag client from `src/openapi/erp-budgeting.json`), `Admin` (Blazor screen, Arabic and English). Tests: unit, integration (PostgreSQL in a container), Admin (bUnit).
Module id and route `erp-budgeting`; settings section `Budgeting` (`ApiBaseUrl`); schema `erp_budgeting`; API under `/api/erp-budgeting`.

## Developing

```powershell
dotnet build ModularBlazor.Module.ERP.Budgeting.slnx
dotnet run --project tests/ModularBlazor.Module.ERP.Budgeting.UnitTests
dotnet run --project tests/ModularBlazor.Module.ERP.Budgeting.IntegrationTests   # needs Docker
dotnet run --project tests/ModularBlazor.Module.ERP.Budgeting.Admin.Tests
```
