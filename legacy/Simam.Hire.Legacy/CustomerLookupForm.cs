// Built by Junaid Malik · Simam Digital
using System.Data;

namespace Simam.Hire.Legacy;

/// <summary>
/// Customer lookup (legacy screen frmCustomerLookup). Search by name or account number, then edit contact details and
/// the on-stop flag in the panel below the grid. New accounts were set up by the accounts office, not here.
/// Known behaviour, kept as it was: no email or postcode validation, an on-stop reason is optional, and the last save
/// wins if two counters edit the same customer.
/// </summary>
internal sealed class CustomerLookupForm : Form
{
    private readonly TextBox txtSearch = new() { Location = new Point(92, 14), Width = 260 };
    private readonly Button btnSearch = new() { Text = "&Search", Location = new Point(360, 12), Size = new Size(80, 25) };
    private readonly DataGridView grdCustomers = new()
    {
        Location = new Point(12, 46),
        Size = new Size(776, 250),
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
        RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells,
        BackgroundColor = SystemColors.Window,
    };

    private readonly TextBox txtAccount = new() { ReadOnly = true };
    private readonly TextBox txtName = new() { ReadOnly = true };
    private readonly TextBox txtContact = new();
    private readonly TextBox txtPhone = new();
    private readonly TextBox txtEmail = new();
    private readonly TextBox txtAddress1 = new();
    private readonly TextBox txtAddress2 = new();
    private readonly TextBox txtTown = new();
    private readonly TextBox txtPostcode = new();
    private readonly CheckBox chkOnStop = new() { Text = "On stop" };
    private readonly TextBox txtOnStopReason = new();
    private readonly Button btnSave = new() { Text = "Sa&ve", Size = new Size(90, 28), Enabled = false };
    private readonly Button btnClose = new() { Text = "Close", Size = new Size(90, 28), DialogResult = DialogResult.Cancel };

    private int? selectedId;

    public CustomerLookupForm()
    {
        Text = "Customer Lookup";
        Font = LegacyFonts.Body();
        ClientSize = new Size(800, 560);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;

        Controls.Add(new Label { Text = "Name/A/C:", Location = new Point(12, 17), AutoSize = true });
        Controls.AddRange([txtSearch, btnSearch, grdCustomers]);

        var box = new GroupBox { Text = "Customer details", Location = new Point(12, 304), Size = new Size(776, 210) };
        AddField(box, "Account", txtAccount, 0, 0);
        AddField(box, "Name", txtName, 1, 0);
        AddField(box, "Contact", txtContact, 2, 0);
        AddField(box, "Phone", txtPhone, 3, 0);
        AddField(box, "Email", txtEmail, 4, 0);
        AddField(box, "Address 1", txtAddress1, 0, 1);
        AddField(box, "Address 2", txtAddress2, 1, 1);
        AddField(box, "Town", txtTown, 2, 1);
        AddField(box, "Postcode", txtPostcode, 3, 1);
        chkOnStop.Location = new Point(400, 22 + (4 * 34));
        chkOnStop.AutoSize = true;
        txtOnStopReason.Location = new Point(480, 20 + (4 * 34));
        txtOnStopReason.Width = 280;
        box.Controls.AddRange([chkOnStop, txtOnStopReason]);
        Controls.Add(box);

        btnSave.Location = new Point(598, 522);
        btnClose.Location = new Point(698, 522);
        Controls.AddRange([btnSave, btnClose]);
        CancelButton = btnClose;
        AcceptButton = btnSearch;

        btnSearch.Click += (_, _) => Search();
        grdCustomers.SelectionChanged += (_, _) => ShowSelected();
        btnSave.Click += (_, _) => Save();
    }

    private static void AddField(GroupBox box, string label, TextBox input, int row, int column)
    {
        var left = column == 0 ? 12 : 400;
        box.Controls.Add(new Label { Text = label + ":", Location = new Point(left, 24 + (row * 34)), AutoSize = true });
        input.Location = new Point(left + 80, 20 + (row * 34));
        input.Width = 280;
        box.Controls.Add(input);
    }

    private void Search()
    {
        try
        {
            const string sql = """
                SELECT TOP (200) c.Id, c.AccountNumber AS [A/C], c.Name, c.ContactName AS Contact, c.Phone, c.Town,
                       c.Postcode, c.AccountType AS [Type], c.CreditLimit AS [Limit],
                       CASE WHEN c.OnStop = 1 THEN 'STOP' ELSE '' END AS [Stop]
                FROM hire.Customers c
                WHERE c.Name LIKE @term OR c.AccountNumber LIKE @term
                ORDER BY c.Name;
                """;
            grdCustomers.DataSource = Db.Query(sql, Db.P("@term", "%" + txtSearch.Text.Trim() + "%"));
            grdCustomers.Columns["Id"]!.Visible = false;
            if (grdCustomers.Rows.Count == 0)
            {
                MessageBox.Show(this, "No customers found.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
        {
            Db.ShowError(this, ex);
        }
    }

    private void ShowSelected()
    {
        if (grdCustomers.CurrentRow?.DataBoundItem is not DataRowView row)
        {
            return;
        }

        selectedId = (int)row["Id"];
        var detail = Db.Query("SELECT * FROM hire.Customers WHERE Id = @id", Db.P("@id", selectedId));
        var c = detail.Rows[0];
        txtAccount.Text = c["AccountNumber"].ToString();
        txtName.Text = c["Name"].ToString();
        txtContact.Text = c["ContactName"].ToString();
        txtPhone.Text = c["Phone"].ToString();
        txtEmail.Text = c["Email"].ToString();
        txtAddress1.Text = c["AddressLine1"].ToString();
        txtAddress2.Text = c["AddressLine2"].ToString();
        txtTown.Text = c["Town"].ToString();
        txtPostcode.Text = c["Postcode"].ToString();
        chkOnStop.Checked = (bool)c["OnStop"];
        txtOnStopReason.Text = c["OnStopReason"].ToString();
        btnSave.Enabled = true;
    }

    private void Save()
    {
        if (selectedId is null)
        {
            return;
        }

        try
        {
            using var connection = Db.Open();
            using var transaction = connection.BeginTransaction();
            const string sql = """
                UPDATE hire.Customers
                SET ContactName = @contact, Phone = @phone, Email = @email, AddressLine1 = @a1, AddressLine2 = @a2,
                    Town = @town, Postcode = @postcode, OnStop = @stop, OnStopReason = @reason
                WHERE Id = @id;
                """;
            Db.Execute(connection, transaction, sql,
                Db.P("@contact", txtContact.Text), Db.P("@phone", txtPhone.Text), Db.P("@email", txtEmail.Text),
                Db.P("@a1", txtAddress1.Text), Db.P("@a2", txtAddress2.Text.Length == 0 ? null : txtAddress2.Text),
                Db.P("@town", txtTown.Text), Db.P("@postcode", txtPostcode.Text), Db.P("@stop", chkOnStop.Checked),
                Db.P("@reason", txtOnStopReason.Text.Length == 0 ? null : txtOnStopReason.Text), Db.P("@id", selectedId));
            Db.Audit(connection, transaction, "CustomerUpdated", "Customer", selectedId.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                txtName.Text + " updated from the counter app" + (chkOnStop.Checked ? " (on stop)." : "."));
            transaction.Commit();
            MessageBox.Show(this, "Customer saved.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            Search();
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
        {
            Db.ShowError(this, ex);
        }
    }
}
