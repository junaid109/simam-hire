# ADR 0002: EF Core for the schema, stored procedures for the set-based work

*Built by Junaid Malik · Simam Digital*

**Status:** accepted, December 2026

## Context

Most of the app is record keeping: customers, quotes, contracts, check-in and check-out. A few operations are
set-based and run against the whole book: availability across a date range, the monthly invoicing run, credit notes
that must not race. Hire firms' DBAs also expect to see and tune that SQL.

## Decision

- **EF Core** owns the schema and migrations, and does the simple CRUD with `AsNoTracking` reads.
- **T-SQL** does availability, the calendar, utilisation, invoicing, credit notes and the dashboard counts. They're
  inline functions and procedures in `src/Simam.Hire.Data/Sql`, embedded and applied by a migration.
- **Dapper** calls the procedures through one `ProcedureGateway`, which times every call and turns business errors
  (`THROW 50000`–`50099`) into `HireRuleException`.
- The charging rule exists in both C# (`HireCharge`, used for quotes and on-screen totals) and T-SQL
  (`itvf_HireCharge`, used by the invoicing run). A test compares them for every day count up to a year.

## Consequences

- Invoicing is one transaction in the database, with a lock that stops two runs at once. That's simpler and safer
  than doing it in C#.
- The rule is written twice. The parity test is what makes that acceptable.
- Procedure changes are migrations, so the database and the app can't drift apart.
