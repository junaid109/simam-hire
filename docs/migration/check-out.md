# Parity checklist: check out

*Built by Junaid Malik · Simam Digital*

| | |
|---|---|
| Legacy screen | `CheckOutForm` (frmCheckOut), `legacy/Simam.Hire.Legacy/CheckOutForm.cs` |
| Web screen | `/office/contracts/{id}`, check-out form on each reserved line (`POST /office/contracts/{id}/check-out`) |
| Status | Rebuilt; desktop screen can be retired |

## 1. Original behaviour

| | Legacy behaviour | Control | Web |
|---|---|---|---|
| [x] | Find a contract by its number | `txtContract`, `btnFind` | Changed: open the contract from the contracts list, the dashboard's "going out today" list or a search |
| [x] | "Contract not found." message box | `MessageBox` | Changed: a 404 page with a link back to the list |
| [x] | Header shows number, customer, hire dates and site | `lblHeader` | Kept, as the contract page header |
| [x] | Customer on stop: warning with Yes/No; Yes carries on | `MessageBox.Show(… YesNo)` | **Fixed: on stop blocks check-out** |
| [x] | Grid of reserved lines only | `grdLines` | Kept: reserved lines show a check-out form |
| [x] | Fleet number list: available units of that model at the contract's depot | `cboFleetNo` | Kept |
| [x] | Inspection due dates not checked | `LoadFleet` | **Fixed: a unit overdue its inspection cannot go out** |
| [x] | Bulk items (fence panels, props) have no fleet number | `cboFleetNo.Enabled = false` | Kept |
| [x] | Condition grade A to D, defaults to A | `cboCondition` | Kept |
| [x] | Hours meter is free text; anything that is not a whole number is dropped silently | `txtHours` | **Fixed: a number field with a message if it is not a whole number** |
| [x] | Fuel always recorded as full | `FuelFull = 1` | **Fixed: a fuel-full tick box, recorded as given** |
| [x] | Free-text notes | `txtNotes` | Kept |
| [x] | Sets the line on hire from today, assigns the unit | `UPDATE hire.ContractLines` | Kept |
| [x] | Unit set to on hire; hours meter updated if given | `UPDATE hire.Assets` | Kept |
| [x] | Check-out movement row written | `INSERT hire.AssetMovements` | Kept |
| [x] | Contract status worked out from its lines | `Db.RefreshContractStatus` | Kept, through `HireRules.StatusFromLines` |
| [x] | Audit row `CheckedOut` as the Windows user | `Db.Audit` | Kept, as the signed-in user |
| [x] | All in one transaction | `BeginTransaction` | Kept: one `SaveChanges` |
| [x] | Two counters could pick the same unit at once | none | **Fixed: the unit must still be available when the save runs** |

## 2. Design

The contract page lists every line with its status in words. Each reserved line has a compact check-out form: fleet
number (only units that can go out are offered), condition, hours meter, fuel full and notes. Rule failures come back
as one plain message at the top of the page, written for the person at the counter (for example
"EXC015-04 is overdue its inspection (due 3 Dec 2026).").

## 3. Decisions

Kestrelmoor Hire is fictional, so these are design decisions for a made-up depot, not feedback from real users.

- **On stop:** a warning can be clicked through, so on stop now blocks check-out until the stop is cleared.
- **Inspections:** nothing in the old screen stopped a machine going out overdue its inspection. It's now blocked, and
  the message shows the due date.
- **Fuel:** the old screen always recorded "full", which is no help in a refuelling dispute. Fuel is recorded as given.
- **Hours meter:** the old screen dropped a mistyped reading without saying so. It's now validated as a whole number.
- **Kept as it was:** the grade scale, the free-text notes and the one-line-at-a-time flow.

## 4. Build

- `Areas/Office/Controllers/ContractsController.CheckOut` (POST): binds `CheckOutForm`, calls the service, redirects
  back to the contract with a confirmation; a `HireRuleException` becomes the page message.
- `Features/Contracts/ContractService.CheckOutAsync`: loads the line, the unit and the customer, applies
  `HireRules.EnsureCanHire` and `HireRules.EnsureCanCheckOut` (status, model, depot, unit available, inspection due)
  and the hours-meter check,
  then updates the line, the unit, the movement, the contract status and the audit log in one `SaveChanges`.
- `Simam.Hire.Domain/Hires/HireRules`: the rules, with no database access.

## 5. Tests

- `tests/Simam.Hire.UnitTests/HireRulesTests`: on stop blocks; inspection overdue blocks; wrong model, wrong depot
  and unavailable unit block; bulk lines need no unit; contract status from lines.
- `tests/Simam.Hire.IntegrationTests/CheckOutTests`: a reserved line goes on hire from today with the unit, the
  movement and the contract status; an on-stop customer is refused; a unit overdue inspection is refused; an hours
  reading lower than the unit's last is refused.

*Built by Junaid Malik · Simam Digital*
