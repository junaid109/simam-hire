# Parity checklist: customer lookup and edit

*Built by Junaid Malik · Simam Digital*

| | |
|---|---|
| Legacy screen | `CustomerLookupForm` (frmCustomerLookup), `legacy/Simam.Hire.Legacy/CustomerLookupForm.cs` |
| Web screen | `/office/customers`, `/office/customers/details/{id}`, `/office/customers/create`, `/office/customers/edit/{id}` |
| Status | Rebuilt; desktop screen can be retired |

## 1. Original behaviour

| | Legacy behaviour | Control | Web |
|---|---|---|---|
| [x] | Search customers by part of the name or account number | `txtSearch`, `btnSearch` | Kept: one search box on the list |
| [x] | Enter in the search box runs the search | `AcceptButton = btnSearch` | Kept: the search is a GET form |
| [x] | Results grid shows account, name, contact, phone, town, postcode, type, limit and a STOP flag | `grdCustomers` | Kept, with the on-stop flag shown as words |
| [x] | Results capped at 200 rows | `SELECT TOP (200)` | Changed: paged, 25 a page |
| [x] | "No customers found." message box when nothing matches | `MessageBox` | Changed: an empty-state message on the page |
| [x] | Selecting a row loads the detail panel | `grdCustomers.SelectionChanged` | Changed: the row links to a details page |
| [x] | Account number and name are read-only | `txtAccount`, `txtName` | Changed: the name is editable by depot managers; the account number stays read-only |
| [x] | Edit contact, phone, email, two address lines, town and postcode | `txtContact` … `txtPostcode` | Kept |
| [x] | Put a customer on stop or take them off | `chkOnStop` | Kept |
| [x] | On-stop reason is optional | `txtOnStopReason` | Fixed: a reason is required when on stop |
| [x] | No validation of email or postcode | `btnSave` | Fixed: server-side validation of email, UK postcode and phone |
| [x] | Last save wins if two counters edit the same customer | `UPDATE … WHERE Id = @id` | Kept for now (see decisions) |
| [x] | Save writes an audit row (`CustomerUpdated`) as the Windows user | `Db.Audit` | Kept, as the signed-in user |
| [x] | No way to set up a new customer | none | Changed: `Create` for depot managers and administrators |
| [x] | Contracts and invoices for the customer are not shown | none | Added: the details page lists them |

## 2. Design

- **List** (`/office/customers`): a search box (name, account, contact, email or postcode), an on-stop filter, and a
  paged table with the account number, name, contact, town, account type, live contracts, last hire and status in words.
- **Details** (`/office/customers/details/{id}`): contact, address and account panels, the credit position, the
  on-stop banner with its reason, and the customer's contracts, quotes and invoices.
- **Edit and create**: one form with field-level messages. On-stop and its reason sit together; the reason box is
  required when the box is ticked.

## 3. Decisions

Kestrelmoor Hire is fictional, so these are design decisions for a made-up depot, not feedback from real users.

- **On-stop reason:** the old screen let a customer go on stop with no reason, so the next person couldn't tell why.
  The reason is now required.
- **Contact details:** a bad email address would mean an invoice never arrives. Email, postcode and phone are validated
  on the server.
- **New customers:** the old screen couldn't open an account. Depot managers can now; the counter can't.
- **Concurrency:** two people editing one customer at once should be rare, so last-save-wins stays. Every save is
  audited, so a lost edit can be traced and redone.

## 4. Build

- `Areas/Office/Controllers/CustomersController`: `Index`, `Details`, `Create`, `Edit`. Thin: it binds the view
  model, checks `ModelState`, calls the service and redirects.
- `Features/Customers/CustomerService`: search and paging (EF Core, `AsNoTracking`), create with the next account
  number from the `hire.AccountNumbers` sequence, update, and the audit entry in the same `SaveChanges`.
- `Features/Customers/CustomerEditModel`: data annotations for the field rules and `IValidatableObject` for "reason
  required when on stop".
- Authorisation: staff roles can view and edit; `Create` is limited to depot managers and administrators.

## 5. Tests

- `tests/Simam.Hire.UnitTests/CustomerEditModelTests`: postcode and phone shapes; on stop needs a reason; cash
  accounts have no credit limit; postcodes are stored in the standard form.
- `tests/Simam.Hire.IntegrationTests/CustomersPageTests`: the back office needs staff; portal customers are refused;
  the list searches by postcode; a bad postcode shows the field message and saves nothing; a manager opens an account
  with a tidied postcode and an audit row; the counter cannot reach `Create`, and a counter edit keeps the credit
  limit and stop unchanged.

*Built by Junaid Malik · Simam Digital*
