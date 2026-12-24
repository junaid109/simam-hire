# SQL: schema, procedures and index choices

*Built by Junaid Malik · Simam Digital*

Simam Hire uses SQL Server (LocalDB on a workstation). EF Core owns the schema and migrations and does the simple
reads and writes. The set-based work that a hire desk leans on (availability, the invoicing run, credit notes, the
dashboard counts) lives in T-SQL and is called through Dapper. This note explains where each lives and why each
index exists.

## Schemas

| Schema | What is in it |
| --- | --- |
| `hire` | Depots, catalogue, assets, customers, quotes, contracts, movements, charges, invoices, credit notes, runs |
| `ops` | Users, audit log, settings, job runs, procedure timings, and the EF migrations history |

Enums are stored as words (`OnHire`, not `1`), so ad-hoc queries and the filtered indexes below read naturally.
Money is `decimal(12,2)`. Paperwork numbers come from sequences (`hire.QuoteNumbers`, `hire.ContractNumbers`,
`hire.InvoiceNumbers`, `hire.CreditNoteNumbers`, `hire.AccountNumbers`), not `MAX()+1`, so two counters can't take
the same number.

## How the SQL is deployed

The `.sql` files in `src/Simam.Hire.Data/Sql` are embedded in the assembly. The `StoredProcedures` migration applies
them in order (functions, then procedures). Every script is `CREATE OR ALTER`, so a later migration that changes a
procedure just re-runs `SqlScripts.ApplyAll`. `Down` drops them.

## Functions

| Object | Why |
| --- | --- |
| `hire.itvf_HireCharge(@DayRate, @WeekRate, @Days)` | The charging rule in one place for T-SQL. Inline table-valued, not a scalar UDF, so the optimiser folds it into the invoicing query instead of calling it row by row. `ProcedureTests` checks it against the C# `HireCharge` for 0 to 365 days. |
| `hire.itvf_Days(@From, @To)` | A calendar of dates from a stacked-CTE tally. No calendar table to maintain. |
| `hire.itvf_Commitments(@From, @To, @DepotId)` | Units committed per model per day: reserved and on-hire lines, plus accepted quotes as "provisional". Shared by availability and the calendar so they can't disagree. |

## Procedures

| Procedure | Called from | Notes |
| --- | --- | --- |
| `hire.usp_GetAvailability` | Catalogue, quote and contract forms | Fleet, out of service, **peak** daily commitment over the range, and what's left. Peak, not total: a unit out on Monday and back on Tuesday can go out again on Wednesday. |
| `hire.usp_GetAvailabilityCalendar` | Office availability calendar | The same numbers per day for up to 42 days. |
| `hire.usp_GetUtilisation` | Utilisation report | Unit-days on hire over unit-days owned, by category, with hire value at contract rates. |
| `hire.usp_RunInvoicing` | Invoicing screen | One transaction. `sp_getapplock` makes sure only one run happens at a time. Every line not fully invoiced is billed from the day after `InvoicedThrough` (or its on-hire date) to the run date or its off-hire date, whichever is first. Raised damage charges are added. Invoice numbers come from `NEXT VALUE FOR … OVER (ORDER BY ContractId)`, so a run's numbers are contiguous and in contract order. A failed run is rolled back and recorded as failed in its own statement. |
| `hire.usp_IssueCreditNote` | Invoice screen | Reads the invoice `WITH (UPDLOCK, HOLDLOCK)` so two people crediting the same invoice queue instead of both passing the "left to credit" check. VAT is credited in proportion; the credit that clears the invoice takes exactly the VAT that's left, so pennies never strand. |
| `hire.usp_GetBackOfficeKpis` | Office dashboard and nav badges | All the counter's numbers in one round trip. |
| `hire.usp_GetOverdueHires` | Dashboard, overnight job | Items still on hire after their expected return date plus the `Jobs.OverdueGraceDays` setting, oldest first. |

Procedures raise business errors with `THROW 500xx`. `ProcedureGateway` turns errors 50000 to 50099 into
`HireRuleException`, which the web app shows as a message on the page. Anything else is a real fault. The gateway also
times every call into `ops.ProcedureTimings` (System > Procedure timings).

## Index choices

Every index below is there for a named query. Nothing is indexed "just in case".

| Table | Index | Serves |
| --- | --- | --- |
| `hire.ContractLines` | `IX_ContractLines_Live` on `(ModelId, Status)` **filtered** to `Status IN ('Reserved','OnHire','OffHired')`, including `ContractId, Quantity, OnHireDate, OffHireDate, InvoicedThrough` | `itvf_Commitments`, so availability and the calendar. Returned and cancelled lines are most of the table after a year and are never part of availability, so they're left out: the index stays small and covers the query. |
| `hire.ContractLines` | `IX_ContractLines_ToInvoice` on `Status` **filtered** to `FullyInvoiced = 0`, including the rates, dates and quantity | The invoicing run. Lines that are fully billed drop out, so each month's run reads only the work in hand. `FullyInvoiced` is a stored flag set by the run for exactly this. |
| `hire.ContractLines` | `(AssetId)` | Asset history and "which contract is this unit on". |
| `hire.Assets` | `(ModelId, DepotId)` including `Status, NextInspectionDue` | Fleet counts for availability, the stock page and the check-out unit list, without touching the base table. |
| `hire.Assets` | unique `(AssetTag)` | Fleet number lookups and the rule that a plate is never reused. |
| `hire.BulkStock` | unique `(ModelId, DepotId)` including `Quantity` | Bulk availability. One row per model per depot. |
| `hire.Contracts` | `(DepotId, Status)` including `HireStart, ExpectedEnd` | The depot's contract list and the dashboard. |
| `hire.Quotes` | `(Status, DepotId)` | "Requests to price" and the quote tabs. |
| `hire.DamageCharges` | `(Status)` **filtered** to `Status = 'Raised'` | The invoicing run's charge pick-up and the "damage to invoice" figure. |
| `hire.Invoices` | `(CustomerId, IssuedOn)`, `(ContractId)`, `(InvoiceRunId)` | Customer statement, contract page, run summary. |
| `hire.Customers` | unique `(AccountNumber)`, `(Name)` | Counter search. |
| `ops.AuditLog` | `(At DESC)`, `(EntityType, EntityId)` | The audit page (newest first) and "history of this record". |
| `ops.JobRuns` | `(JobName, StartedAt DESC)` | Last run per job on the system dashboard. |
| `ops.ProcedureTimings` | `(Procedure, At)` including `DurationMs, Rows, Failed` | The timings page: per-procedure figures for a time window from the index alone. |

### Things deliberately not done

- **No indexed views.** The KPI counts run in single-digit milliseconds on the demo data. An indexed view would make
  every check-out and check-in pay for maintaining it.
- **No columnstore.** The utilisation report is the only analytical query, and it reads a few thousand rows.
- **No `NOLOCK`.** Availability must not read a half-written reservation. READ COMMITTED SNAPSHOT is the better fix if
  readers ever block writers; it's a database setting, not a hint.
