# Simam Hire

*Built by Junaid Malik · Simam Digital*

Rental and hire management for plant and tool hire depots: catalogue and availability, quotes, contracts, check-out
and check-in at the counter, monthly invoicing and credit notes, a customer portal, and a system management dashboard.
It comes with an example WinForms counter app to migrate from, and a parity write-up for three of its screens.

**This is a reference system, not a client project.** The hire firm, Kestrelmoor Hire, is made up, and the "legacy" app
was written for this repository with typical faults left in on purpose. All companies, people, addresses and phone numbers in the demo data are fictional. Phone numbers use Ofcom's drama
ranges and email addresses use `.example` domains.

![Back office: today at the counter](docs/screenshots/office-dashboard.png)

## What it does

| Area | For | Highlights |
| --- | --- | --- |
| **Customer portal** (`/`) | Account customers | Browse equipment with live availability, request a quote, accept a quote, see hires on site, invoices and credit notes |
| **Back office** (`/office`) | Counter staff and depot managers | Today's going-out and coming-back lists, customers and credit control, quotes, contracts with check-out, off-hire and check-in, the availability calendar, stock and the fleet register, invoicing runs, credit notes, utilisation |
| **System** (`/system`) | Administrators | Health checks, background jobs with run-now, stored-procedure timings, users and roles, the audit log, business settings |
| **Legacy** (`legacy/`) | Developers | An example WinForms counter app, written to show what a migration keeps, changes and fixes |

The hire rules a depot lives by are written down once and tested:

- Hire runs from check-out to the off-hire date, **both days included**. Each full week is charged at the week rate; the
  odd days at the day rate, but **never more than a week**.
- Nothing goes out to a customer **on stop**, and no unit goes out **overdue its inspection**.
- Off-hire can't be dated before the item went out, or before the date it's already invoiced to.
- A grade D return is **quarantined** until a depot manager releases it.
- Invoicing is **in arrears**, one invoice per contract per run, in one transaction. Only one run can happen at a time.

## What it does not do

- **Production sign-in.** Only the local demo sign-in is built. A real deployment needs an OpenID Connect provider wired
  in ([ADR 0003](docs/adr/0003-demo-sign-in.md)).
- **Payments, email or accounts exports.** Invoices and credit notes stay in the app. It takes no card payments, sends
  no messages and has no link to an accounting package.
- **Edit conflicts on customer records.** If two people edit the same customer, the last save wins. Both saves are in the
  audit log.
- **Deployment.** It runs on a Windows machine with LocalDB. There are no hosting scripts, and it has not been load
  tested.

## Screens

| | |
| --- | --- |
| ![Customer portal](docs/screenshots/portal-home.png) | ![Contract with check-in](docs/screenshots/office-contract.png) |
| Customer portal | A contract: check-out, off-hire and check-in per item |
| ![Availability calendar](docs/screenshots/office-availability.png) | ![Invoicing](docs/screenshots/office-invoicing.png) |
| Availability calendar from `hire.usp_GetAvailabilityCalendar` | Invoicing runs and the invoice register |
| ![System overview](docs/screenshots/system-overview.png) | ![Sign in as a demo person](docs/screenshots/sign-in.png) |
| System overview: health, jobs, procedure timings, recent changes | Demo sign-in: pick a person, no passwords |

## Built with

- **.NET 10** (LTS), ASP.NET Core MVC with Razor views, and a custom Bootstrap 5 theme (no stock look). See
  [docs/design.md](docs/design.md).
- **SQL Server** (LocalDB locally). **EF Core 10** owns the schema and migrations and does the simple CRUD. **T-SQL**
  inline functions and stored procedures do availability, invoicing, credit notes and the dashboard counts, called
  through **Dapper**. See [docs/sql.md](docs/sql.md) for the procedures and every index choice.
- **xUnit v3**, **Shouldly** and **WebApplicationFactory** for tests. The integration tests run the real app against a
  throwaway database, sign in through the real sign-in page, and post real forms.
- Central package management, warnings as errors, the recommended analysers, nullable on.
- A strict Content Security Policy: no inline scripts or styles.
- No MediatR, AutoMapper or FluentAssertions.

### Why MVC and not the Clean Architecture template

The other Simam products use a layered API with a separate front end. This one doesn't. Hire counters work in forms
and tables, and the firms that run them want one web app on their own Windows estate, next to SQL Server. So it's
three projects: `Domain` (entities and the hire rules, with no dependencies), `Data` (EF Core, the SQL and Dapper),
and `Web` (feature services, controllers and views). See [ADR 0001](docs/adr/0001-dotnet-10-lts.md) and
[ADR 0002](docs/adr/0002-ef-core-and-stored-procedures.md).

## Run it locally

You need the .NET 10 SDK and SQL Server Express LocalDB (it comes with Visual Studio, or as a standalone install).

1. Create the app's own LocalDB instance. It touches no other instance:

   ```powershell
   ./scripts/setup-local-db.ps1
   ```

2. Run the web app. In Development it migrates the database, seeds the demo data (dates relative to today) and turns
   on demo sign-in:

   ```powershell
   dotnet run --project src/Simam.Hire.Web
   ```

3. Open <http://localhost:5310> and choose **Sign in**. Pick a person:

   | Person | Role | Lands on |
   | --- | --- | --- |
   | A counter assistant | Counter | Back office, their depot |
   | A depot manager | Depot manager | Back office, with invoicing and credit control |
   | An administrator | Administrator | System overview |
   | A customer contact | Customer | Their hires on the portal |

Demo sign-in exists only when `Auth:DemoSignIn` is true, which is set only in `appsettings.Development.json`.

### The legacy counter app

```powershell
dotnet run --project legacy/Simam.Hire.Legacy
```

It connects to the same database. See [legacy/README.md](legacy/README.md) and the parity write-ups in
[docs/migration](docs/migration/README.md): customer lookup, check-out and check-in, each with what was kept, what was
fixed and why.

## Tests

```powershell
dotnet test --solution Simam.Hire.slnx
```

- **Unit tests:** the charging rule (day and week rates, the weekly cap, VAT rounding), the check-out, off-hire and
  check-in rules, contract status, and customer validation.
- **Integration tests:** the customer pages, check-out and check-in over HTTP with role checks, the T-SQL charge
  function against the C# rule for every day count up to a year, availability, the invoicing run and credit-note
  limits. They create and drop their own database on the `SimamHire` instance (or the server in `HIRE_TEST_SQL`). If
  the instance isn't there they're skipped, not failed.

CI runs both on every push and pull request: [GitHub Actions](.github/workflows/ci.yml) and
[Azure Pipelines](azure-pipelines.yml). Build and test only; there's no deploy.

## Repository layout

```text
src/
  Simam.Hire.Domain/   entities, hire rules, pricing (no dependencies)
  Simam.Hire.Data/     EF Core context and migrations, Sql/ (functions, procedures), Dapper gateway, demo seed
  Simam.Hire.Web/      Features/ (services and view models), Controllers/ (portal), Areas/Office, Areas/System
legacy/                example WinForms counter app to migrate from
tests/                 unit and integration tests
docs/                  sql.md, design.md, adr/, migration/, screenshots/
scripts/               setup-local-db.ps1
```

## Licence

MIT. See [LICENSE](LICENSE).

*Built by Junaid Malik · Simam Digital*
