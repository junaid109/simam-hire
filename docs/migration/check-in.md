# Parity checklist: check in

*Built by Junaid Malik · Simam Digital*

| | |
|---|---|
| Legacy screen | `CheckInForm` (frmCheckIn), `legacy/Simam.Hire.Legacy/CheckInForm.cs` |
| Web screen | `/office/contracts/{id}`, check-in form on each line that is out (`POST /office/contracts/{id}/check-in`) |
| Status | Rebuilt; desktop screen can be retired |

## 1. Original behaviour

| | Legacy behaviour | Control | Web |
|---|---|---|---|
| [x] | Lists everything out (on hire or called off) across all depots | `grdOut` | Changed: the dashboard's "due back" and "overdue" lists, plus the contract page |
| [x] | Filter by contract number or fleet number | `txtFilter`, `btnRefresh` | Kept: the contracts search accepts either |
| [x] | Grid shows contract, customer, item, fleet number, quantity, out date, due date, status and depot | `grdOut` | Kept on the contract page |
| [x] | "Check in … ?" Yes/No confirmation | `MessageBox` | Changed: the form itself is the confirmation |
| [x] | Condition grade A to D, defaults to B | `cboCondition` | Kept |
| [x] | Hours meter is free text | `txtHours` | **Fixed: whole number, validated** |
| [x] | Fuel not recorded (stored as not full) | `FuelFull = 0` | **Fixed: a fuel-full tick box** |
| [x] | Free-text notes | `txtNotes` | Kept |
| [x] | One optional damage charge: description and amount | `chkDamage`, `txtDamageDesc`, `txtDamageAmount` | Kept, validated on the server |
| [x] | Return date is always today | `GETDATE()` | **Fixed: return date defaults to today and can be back-dated, never before the on-hire date or into the future** |
| [x] | Off-hire date set to the return date if it was not called off first | `COALESCE(OffHireDate, …)` | Kept |
| [x] | Unit goes back to Available whatever its condition | `UPDATE hire.Assets` | **Fixed: grade D quarantines the unit; any grade can be sent to the workshop** |
| [x] | Check-in movement row written | `INSERT hire.AssetMovements` | Kept |
| [x] | Damage charge raised for the next invoicing run | `INSERT hire.DamageCharges` | Kept: `hire.usp_RunInvoicing` picks up raised charges |
| [x] | Contract status worked out from its lines | `Db.RefreshContractStatus` | Kept, through `HireRules.StatusFromLines` |
| [x] | Audit row `CheckedIn` as the Windows user | `Db.Audit` | Kept, as the signed-in user |
| [x] | All in one transaction | `BeginTransaction` | Kept: one `SaveChanges` |

## 2. Design

On the contract page each line that is out has a check-in form: return date, condition, hours meter, fuel full,
notes, a send-to-workshop tick, and an optional damage charge (description and amount). After saving, the line shows "Returned" with the
check-in details and any charge, and the contract status updates.

## 3. Decisions

Kestrelmoor Hire is fictional, so these are design decisions for a made-up depot, not feedback from real users.

- **Return date:** the old screen always used today, so a return booked in the next morning was charged an extra day.
  Returns can now be back-dated within the hire.
- **Damaged machines:** the old screen made every return available again. Grade D now quarantines the unit until a depot
  manager releases it, and the counter can send any return to the workshop.
- **Fuel:** it's recorded on the way back as well as on the way out, so a refuelling charge has a record behind it.
- **Kept as it was:** one damage charge per check-in (more can be added from the contract page), and the off-hire rule.

## 4. Build

- `Areas/Office/Controllers/ContractsController.CheckIn` (POST): binds `CheckInForm`, calls the service, redirects
  back to the contract; a `HireRuleException` becomes the page message.
- `Features/Contracts/ContractService.CheckInAsync`: loads the line and unit, applies `HireRules.EnsureCanCheckIn`
  and the return-date checks, then updates the line (returned, return date, off-hire date if unset), the unit
  (available, quarantined for grade D, or in the workshop when ticked), the movement, any damage charge, the contract status and the audit log
  in one `SaveChanges`.

## 5. Tests

- `tests/Simam.Hire.UnitTests/HireRulesTests`: only lines that are out can be checked in; contract status after a
  partial and a full return.
- `tests/Simam.Hire.IntegrationTests/CheckInTests`: a clean return goes back to the fleet with the new hours and
  closes the contract; a damage charge is raised for the next invoice; grade D quarantines the unit; a back-dated
  return is saved, and one before the on-hire date is refused; an hours reading lower than at check-out is refused.

*Built by Junaid Malik · Simam Digital*
