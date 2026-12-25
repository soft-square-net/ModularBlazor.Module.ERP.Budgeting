# ModularBlazor.Module.ERP.Budgeting

Budgeting for the ModularBlazor ERP: budgets per account and month, compared with what Finance posted. See `erp-architecture-plan.md`, phase 13 (slices B0 to B5).

**Status: B5, replay (module version 0.6.0).** B0 is the module itself: its own copies of MasterData's companies (`erp-masterdata.company-changed.v1`) and of Finance's chart of accounts (`erp-finance.account-changed.v1`), one permission, an empty dashboard and the list of accounts a budget may name. B1 adds budgets (below).

- **API** (`/api/erp-budgeting`): `dashboard/{company}` (header only until B4) and `accounts/{company}?search=&budgetableOnly=` (up to 500 accounts, by code; the removed ones are left out). Needs `erp-budgeting.read`.
- **Accounts that take a budget:** revenue and expense accounts that are not groups, are active and were not deleted in Finance. Equity, assets and liabilities do not.
- **A company or account the module has not heard of** (made before Budgeting was installed): the company is asked of MasterData once, as the caller. Accounts are not asked for: Finance's replay sends the chart again for a module added later (`POST /api/erp-finance/replay/{company}?events=account-changed`, added to Finance's replay for this module; run it once after installing Budgeting).
- **Screen** (menu *Budgeting*): *Dashboard*, MudTail's page header and plain markup for the company picker and the cards (MudTail has no card or form components yet).

## Budgets (B1)

A budget is a company's plan for one year under a name (its version: *Original*, *Revised* ...): an amount per revenue or expense account and month, in the company's base currency. The year is the calendar year. One name is used once per company and year (compared without regard to case). A budget books nothing in Finance.

- **Status:** draft, then submitted, then approved by someone other than the person who submitted it, or rejected with a reason (a rejected budget is reopened as a draft). An approved budget is locked: to revise it, copy it under a new name. Only drafts are changed or deleted. Submit needs at least one amount and checks again that every account still takes a budget (Finance may have switched one off since).
- **Rows:** the API and the screen work in rows, an account with twelve months (January first). A month is an amount with at most two decimals, not negative; a month left at zero is no line. At most 500 accounts a budget.
- **Permissions:** `erp-budgeting.budgets.read`, `budgets.write` (write, change, import, copy, submit, reopen, delete) and `budgets.approve` (approve and reject), apart so the approver can be a different role.
- **API** (`/api/erp-budgeting/budgets/{company}`): `GET ?year=&status=`, `GET /{id}`, `POST`, `PUT /{id}`, `DELETE /{id}`, `POST /{id}/submit|approve|reject|reopen` (a body with the `version` the page showed; a stale one is a conflict), `POST /{id}/copy` (`year`, `name`, `percent`, default 100) and `POST /{id}/import`.
- **Copy** works from a budget in any status: it scales each amount by the percent, rounds half away from zero to two decimals and starts a new draft (`copiedFrom` names the source). The accounts are checked when the copy is submitted, not when it is made.
- **Paste import** takes text copied from a spreadsheet: one account per line, tab-separated. A line is the account code and twelve months, or the code and one yearly amount (spread over twelve months, the last month takes the rounding). A first line whose second cell is not a number is a heading and skipped. Amounts may have spaces, thousands commas or Arabic-Indic digits; an empty cell is zero. An account in the paste replaces its row, the other rows stay; a wrong line (named in the error) saves nothing.
- **Screen** (*Budgeting > Budgets*): a MudTail data table lists the budgets (filter by year and status); the chosen budget shows as a card with its grid and the moves. The grid and its edit form are **plain markup** (a table of number inputs): MudTail has no editable grid component yet. Cards, forms and the company picker are plain markup as before.

## Actuals (B2)

The module keeps its own copy of what Finance posted, from `erp-finance.journal-posted.v1`: a running debit and credit total per company, account, year and month (the entries' lines are not kept), and a mark per entry number so an entry that arrives twice (a replay) counts once. A reversal is an entry of its own with the sides swapped, so it is added like any other. The month is the month of the entry's date.

- **API:** `GET /api/erp-budgeting/actuals/{company}/{year}` (needs `budgets.read`): one row per revenue or expense account with postings, twelve months, a total, and revenue and expense summed apart (by month and in total; adding them would mean nothing). Amounts keep four decimals, as Finance posts them. Revenue is credits less debits; an expense is debits less credits (a refund can make a month negative). Accounts of other types are left out, and so is an account the copy of the chart has not heard of yet.
- **A module added later:** run Finance's replay for the journal once (`POST /api/erp-finance/replay/{company}?events=journal-posted`; run `account-changed` first so the accounts are known). Replays are safe to repeat.

## Budget against actual (B3)

`GET /api/erp-budgeting/budgets/{company}/{id}/actual?through=` (needs `budgets.read`) sets a budget beside what Finance posted in its year. It works for a budget in any status.

- **So far** is year to date through the chosen month (`through`, 1 to 12). Left out, it is the current month for a budget of this year and December for any other year.
- **Per account** (revenue and expense accounts that have a budget or postings): the twelve months of each, budget and actual so far, the difference (*actual minus budget*, so over zero is an expense overspent or revenue ahead of plan), and the percent used (actual so far over budget so far, one decimal; none when nothing is budgeted so far). Spending on an account with no budget is a row of its own and counts as over.
- **Standing** warns about expenses only: at or over `Budgeting:WarningPercent` (default 90) of the budget so far is a warning, over `Budgeting:OverPercent` (default 100) is over. Revenue is never a warning; a shortfall shows in the difference and percent. The page shows the standing in words as well as colour.
- **Totals** are revenue and expense apart, each with so far and whole year, never added together.
- **Screen:** *Compare with actual* on a budget's card, with a month picker; plain markup table, like the grid.

## Excel (B4)

Both reports can be downloaded as an `.xlsx` workbook, in English or Arabic (`arabic=true`; Arabic sheets are right to left). Needs `erp-budgeting.export`. The workbook is written by the module itself (no spreadsheet library); numbers are numbers, so Excel can add them.

- `GET /api/erp-budgeting/budgets/{company}/{id}/export` - the budget as written: a row per account with its twelve months, then revenue and expenses totalled apart.
- `GET /api/erp-budgeting/budgets/{company}/{id}/actual/export?through=` - the comparison as the screen shows it, with the standing in words for expenses.
- **Screen:** *Export to Excel* on the budget card and on the comparison; the file is offered as a download link.

## Event for Reporting (B4)

A move (submit, approve, reject, reopen) publishes `erp-budgeting.status-changed.v1`: company, budget id, year, name, status, currency, the budget's version, and the plan as twelve revenue and twelve expense amounts (January first), never an account or a line. It is published before the budget is saved, as the other modules do. Reporting keeps it for its *Budget used* tile (it counts a budget only while `approved`). Creating, editing, importing and copying a draft publish nothing.

## Replay (B5)

`POST /api/erp-budgeting/budgets/{company}/replay` (needs `erp-budgeting.replay`) sends `erp-budgeting.status-changed.v1` again for every budget of the company, in any status, as it is now, at its own version, for a module that joined after the budget was moved (Reporting). The platform keeps sent events for seven days only, so the event is built from the stored budget by the same code a move uses. A module that already holds that version ignores it, so a second replay changes nothing. No budget changes; the answer lists how many were sent.

## Plan

| Slice | Delivers |
| --- | --- |
| B0 **Done** | This repo: the module, company and account copies, permission, dashboard, added to the Suite as the thirteenth module |
| B1 **Done** | Budgets: per company, year and version; lines per account and month; paste import; copy; approve by a second person |
| B2 **Done** | Actuals: a copy of the posted lines from `erp-finance.journal-posted.v1` |
| B3 **Built (local)** | Budget against actual per account and month, year to date, warning and over limits |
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
