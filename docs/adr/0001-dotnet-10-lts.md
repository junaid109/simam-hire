# ADR 0001: .NET 10 LTS, MVC and SQL Server

*Built by Junaid Malik · Simam Digital*

**Status:** accepted, December 2026

## Context

Hire and rental firms run their counters on Windows PCs with SQL Server behind them, often next to an old desktop
system. The replacement has to run on the same estate, be supportable by a small in-house team, and last several
years between platform upgrades.

## Decision

- .NET 10, the current long-term support release. The runtime, ASP.NET Core and EF Core stay on the 10.0 servicing
  line (`Directory.Packages.props`, `global.json`).
- ASP.NET Core MVC with Razor views and a custom Bootstrap 5 theme. Server-rendered pages, a little plain JavaScript,
  no front-end build. Counter screens are forms and tables; they don't need a SPA.
- SQL Server. LocalDB on a workstation, any edition in production.
- Central package management, `TreatWarningsAsErrors`, and the recommended analysers.
- No MediatR, AutoMapper or FluentAssertions. Controllers call feature services directly; mapping is written out.

## Consequences

- One deployable web app plus the database. No node toolchain in CI.
- Upgrading to the next LTS is a planned job, not a surprise.
- The trade-off is less interactivity on the calendar and forms. That's acceptable for a counter tool.
