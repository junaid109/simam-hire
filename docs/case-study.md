# Case-study notes: Simam Hire

*Built by Junaid Malik · Simam Digital*

Notes for a showcase page. Rules for any public page: present tense, no test counts, no claimed clients or users, all
demo companies fictional, and no vendor's product names or screens.

## The problem

A plant and tool hire depot runs on three questions: *have we got one, when is it back, and what do we bill?* Many
depots still answer them from a desktop counter app written fifteen years ago. It works, but it lets a machine
overdue its inspection go out, it charges a day extra when a return is booked in the next morning, and the monthly
invoicing is a long manual job that nobody wants to repeat.

## What Simam Hire does

- **Availability you can trust.** One T-SQL function works out what each model has committed per day: reservations,
  items on hire, and accepted quotes not yet booked. The portal, the quote form and the 42-day calendar all read the
  same numbers.
- **The counter's day on one screen.** What's going out, what's coming back, what's overdue, which quotes to price,
  and which units are blocked for inspection. Grey with words; red only when someone has to act.
- **Check-out and check-in that hold the rules.** On stop blocks, inspection due blocks, the hours meter can't go
  backwards, returns can be back-dated within the hire, and a grade D return is quarantined.
- **An invoicing run that is one transaction.** Hire is billed in arrears per contract, at the same charge rule the
  quote used. Two people can't start a run at once, and a failed run leaves nothing half done.
- **A system area an IT team would expect.** Health checks, the overnight jobs with run-now, timings for every stored
  procedure call, users and roles, the audit log and business settings.

## How it is built

.NET 10 MVC with a custom theme, SQL Server, EF Core for the schema and simple CRUD, and stored procedures through
Dapper for the set-based work. The charging rule is written in both C# and T-SQL, and the tests compare the two for
every day count up to a year. The integration tests run the real app against a throwaway database and post real forms
as each role.

## The migration story

The WinForms counter app is in the repository. Three of its screens (customer lookup, check-out and check-in) have a
parity write-up. Each one lists every behaviour of the old screen, then says whether it was kept, changed or fixed and
why, and names the test that proves it. The fixes come from reading what the old screen did, not from
anybody using it: this product has no client and no users.

## Chips

Try it as any role · .NET 10 MVC · SQL Server stored procedures · WinForms migration

## Screenshots

`docs/screenshots/`: office dashboard, contract check-in, availability calendar, invoicing, system overview, portal.
