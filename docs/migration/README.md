# Migration: WinForms counter app to the web back office

*Built by Junaid Malik · Simam Digital*

The Kestrelmoor Hire counter ran on a WinForms app ([`legacy/`](../../legacy/README.md)) that read and wrote the
database straight from its forms. Simam Hire replaces it with an ASP.NET Core MVC back office. The migration goes one
screen at a time, and each screen is signed off against a parity checklist before the desktop screen is retired.

| Screen | Legacy form | Web | Checklist |
|---|---|---|---|
| Customer lookup and edit | `CustomerLookupForm` | `/office/customers` | [customers.md](customers.md) |
| Check out | `CheckOutForm` | `/office/contracts/{id}` | [check-out.md](check-out.md) |
| Check in | `CheckInForm` | `/office/contracts/{id}` | [check-in.md](check-in.md) |

## How each checklist works

Every screen goes through the same five steps, and its document has a section for each:

1. **Original behaviour.** Every behaviour of the legacy screen, written down from the code and from watching the
   counter use it, with the form and control names. Each one is ticked when the web version matches it, or marked as
   changed with the reason.
2. **Design.** How the screen works on the web: route, layout and what the user sees.
3. **Feedback.** What counter staff and the depot managers said, and the decisions that came out of it: what is kept,
   what is fixed and why.
4. **Build.** The controller, service, view model and domain rules that implement it.
5. **Tests.** The tests that prove parity and the fixes.

Both apps work against the same schema during the changeover, so a depot can move to the web screens while another
still uses the desktop app. Status values are stored as words (`N'OnHire'`) and both apps write to the same audit log.

## Rules for the changeover

- No behaviour is dropped silently. If the web version does something differently, the checklist says so and why.
- Business rules move out of the forms and into `Simam.Hire.Domain` (`HireRules`), where they are unit-tested once and
  used by every screen.
- Data access moves out of the forms into services (EF Core for simple reads and writes, stored procedures through
  Dapper for the heavy queries).
- Every change is audited with the signed-in person's name, not the Windows user name.

*Built by Junaid Malik · Simam Digital*
