# Kestrelmoor Hire Counter (legacy WinForms app)

*Built by Junaid Malik · Simam Digital*

This is the "before" half of a worked migration example. It was written for this repository and never used by a real
business: Kestrelmoor Hire is fictional. It is a deliberately ordinary 2010s-style WinForms app: ADO.NET straight from the forms, dense
`DataGridView` grids, modal message boxes and no sign-in. It exists to show the WinForms → ASP.NET Core MVC migration:
each of its three screens is rebuilt in the web back office, with a parity checklist in
[`docs/migration`](../docs/migration/README.md).

| Legacy screen | Form | Web replacement | Parity checklist |
|---|---|---|---|
| Customer lookup | `CustomerLookupForm` (frmCustomerLookup) | `/office/customers` | [customers.md](../docs/migration/customers.md) |
| Check out | `CheckOutForm` (frmCheckOut) | `/office/contracts/{id}` → Check out | [check-out.md](../docs/migration/check-out.md) |
| Check in | `CheckInForm` (frmCheckIn) | `/office/contracts/{id}` → Check in | [check-in.md](../docs/migration/check-in.md) |

## Running it

It talks to the same SQL Server database as the web app, so set that up first:

1. Run `scripts/setup-local-db.ps1` once. It creates the `SimamHire` LocalDB instance; nothing else does.
2. Run the web app once in Development so the migrations run and the demo data is seeded.
3. Then:

```powershell
dotnet run --project legacy/Simam.Hire.Legacy
```

To point it at another database, set `HIRE_LEGACY_SQL` to a SQL Server connection string. Windows only
(`net10.0-windows`).

## What it does (and does not do)

The known quirks below are kept on purpose. They are the behaviours the migration fixes, and the parity documents say
how:

- A customer on stop only gets a warning at check-out; the counter can carry on.
- Inspection due dates are not checked at check-out.
- The hours meter is free text; anything that is not a whole number is dropped without a message.
- Fuel is always recorded as full on check-out and not recorded (stored as not full) on check-in.
- Returns are always dated today and cannot be back-dated.
- A machine goes back to Available whatever its condition, even grade D.
- Customer edits have no email or postcode validation, an on-stop reason is optional, and the last save wins.
- Who did the work is the Windows user name: there is no sign-in.

## Fonts

Headings use Simam Display and body text uses Simam Sans, loaded from `Fonts/` with `PrivateFontCollection`. The TTF
files are converted from the web app's woff2 files; the SIL Open Font Licence is in [`Fonts/OFL.txt`](Simam.Hire.Legacy/Fonts/OFL.txt).

## Licence

MIT. Copyright (c) 2026 Junaid Malik, Simam Digital.

*Built by Junaid Malik · Simam Digital*
