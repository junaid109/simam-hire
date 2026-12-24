// Built by Junaid Malik · Simam Digital
using System.Data;
using System.Globalization;

namespace Simam.Hire.Legacy;

/// <summary>
/// Check out (legacy screen frmCheckOut). Find a contract by number, pick a reserved line, pick the fleet number and
/// record the condition. Known behaviour, kept as it was:
/// <list type="bullet">
/// <item>A customer on stop only gets a warning; the counter can carry on.</item>
/// <item>Inspection due dates are not checked.</item>
/// <item>The hours meter is free text; anything that is not a whole number is dropped without a message.</item>
/// <item>Fuel is always recorded as full.</item>
/// </list>
/// </summary>
internal sealed class CheckOutForm : Form
{
    private readonly TextBox txtContract = new() { Location = new Point(110, 14), Width = 140, CharacterCasing = CharacterCasing.Upper };
    private readonly Button btnFind = new() { Text = "&Find", Location = new Point(258, 12), Size = new Size(70, 25) };
    private readonly Label lblHeader = new() { Location = new Point(12, 46), Size = new Size(760, 40) };
    private readonly DataGridView grdLines = new()
    {
        Location = new Point(12, 92),
        Size = new Size(760, 190),
        ReadOnly = true,
        AllowUserToAddRows = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
        RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        BackgroundColor = SystemColors.Window,
    };

    private readonly ComboBox cboFleetNo = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    private readonly ComboBox cboCondition = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    private readonly TextBox txtHours = new() { Width = 200 };
    private readonly TextBox txtNotes = new() { Width = 520, Height = 60, Multiline = true };
    private readonly Button btnCheckOut = new() { Text = "Check &Out", Size = new Size(110, 30), Enabled = false };
    private readonly Button btnClose = new() { Text = "Close", Size = new Size(90, 30), DialogResult = DialogResult.Cancel };

    private int contractId;
    private int depotId;
    private string contractNumber = "";

    public CheckOutForm()
    {
        Text = "Check Out";
        Font = LegacyFonts.Body();
        ClientSize = new Size(784, 470);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;

        cboCondition.Items.AddRange(["A - As new", "B - Normal wear", "C - Damaged, working", "D - Not fit for hire"]);
        cboCondition.SelectedIndex = 0;

        Controls.Add(new Label { Text = "Contract no:", Location = new Point(12, 17), AutoSize = true });
        Controls.AddRange([txtContract, btnFind, lblHeader, grdLines]);
        AddRow("Fleet no:", cboFleetNo, 296);
        AddRow("Condition:", cboCondition, 326);
        AddRow("Hours meter:", txtHours, 356);
        AddRow("Notes:", txtNotes, 386);
        btnCheckOut.Location = new Point(560, 430);
        btnClose.Location = new Point(682, 430);
        Controls.AddRange([btnCheckOut, btnClose]);
        AcceptButton = btnFind;
        CancelButton = btnClose;

        btnFind.Click += (_, _) => FindContract();
        grdLines.SelectionChanged += (_, _) => LoadFleet();
        btnCheckOut.Click += (_, _) => CheckOut();
    }

    private void AddRow(string label, Control input, int top)
    {
        Controls.Add(new Label { Text = label, Location = new Point(12, top + 3), AutoSize = true });
        input.Location = new Point(110, top);
        Controls.Add(input);
    }

    private void FindContract()
    {
        try
        {
            const string sql = """
                SELECT c.Id, c.Number, c.DepotId, c.HireStart, c.ExpectedEnd, c.SiteAddress, cu.Name, cu.OnStop, cu.OnStopReason
                FROM hire.Contracts c JOIN hire.Customers cu ON cu.Id = c.CustomerId
                WHERE c.Number = @number;
                """;
            var found = Db.Query(sql, Db.P("@number", txtContract.Text.Trim()));
            if (found.Rows.Count == 0)
            {
                MessageBox.Show(this, "Contract not found.", Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
                return;
            }

            var c = found.Rows[0];
            if ((bool)c["OnStop"]
                && MessageBox.Show(this, "WARNING: " + c["Name"] + " is ON STOP.\r\n\r\n" + c["OnStopReason"] + "\r\n\r\nContinue anyway?",
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }

            contractId = (int)c["Id"];
            depotId = (int)c["DepotId"];
            contractNumber = (string)c["Number"];
            lblHeader.Text = string.Format(CultureInfo.CurrentCulture, "{0}   {1}   {2:d} to {3:d}\r\nSite: {4}",
                c["Number"], c["Name"], c["HireStart"], c["ExpectedEnd"], c["SiteAddress"]);
            LoadLines();
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
        {
            Db.ShowError(this, ex);
        }
    }

    private void LoadLines()
    {
        const string sql = """
            SELECT cl.Id, cl.ModelId, m.Code, m.Name AS Description, cl.Quantity AS Qty, m.IsSerialised, cl.Status
            FROM hire.ContractLines cl JOIN hire.Models m ON m.Id = cl.ModelId
            WHERE cl.ContractId = @id AND cl.Status = N'Reserved'
            ORDER BY cl.Id;
            """;
        grdLines.DataSource = Db.Query(sql, Db.P("@id", contractId));
        grdLines.Columns["Id"]!.Visible = false;
        grdLines.Columns["ModelId"]!.Visible = false;
        grdLines.Columns["IsSerialised"]!.Visible = false;
        btnCheckOut.Enabled = grdLines.Rows.Count > 0;
        if (grdLines.Rows.Count == 0)
        {
            MessageBox.Show(this, "Nothing left to check out on this contract.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private DataRowView? SelectedLine => grdLines.CurrentRow?.DataBoundItem as DataRowView;

    private void LoadFleet()
    {
        cboFleetNo.DataSource = null;
        if (SelectedLine is not { } line)
        {
            return;
        }

        var serialised = (bool)line["IsSerialised"];
        cboFleetNo.Enabled = serialised;
        if (!serialised)
        {
            return;
        }

        // Inspection due dates are not looked at here: the yard was meant to quarantine overdue machines.
        const string sql = """
            SELECT Id, AssetTag + '  (' + SerialNumber + ')' AS Display
            FROM hire.Assets
            WHERE ModelId = @model AND DepotId = @depot AND Status = N'Available'
            ORDER BY AssetTag;
            """;
        var fleet = Db.Query(sql, Db.P("@model", line["ModelId"]), Db.P("@depot", depotId));
        cboFleetNo.DisplayMember = "Display";
        cboFleetNo.ValueMember = "Id";
        cboFleetNo.DataSource = fleet;
    }

    private void CheckOut()
    {
        if (SelectedLine is not { } line)
        {
            MessageBox.Show(this, "Select a line first.", Text);
            return;
        }

        var serialised = (bool)line["IsSerialised"];
        if (serialised && cboFleetNo.SelectedValue is not int)
        {
            MessageBox.Show(this, "No fleet number available for this item at this depot.", Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
            return;
        }

        int? hours = int.TryParse(txtHours.Text.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out var h) ? h : null;
        var condition = cboCondition.Text[..1];
        var lineId = (int)line["Id"];
        int? asset = serialised ? (int)cboFleetNo.SelectedValue! : null;

        try
        {
            using var connection = Db.Open();
            using var transaction = connection.BeginTransaction();
            Db.Execute(connection, transaction,
                "UPDATE hire.ContractLines SET Status = N'OnHire', OnHireDate = CAST(GETDATE() AS date), AssetId = @asset WHERE Id = @id;",
                Db.P("@asset", asset), Db.P("@id", lineId));
            if (asset is not null)
            {
                Db.Execute(connection, transaction,
                    "UPDATE hire.Assets SET Status = N'OnHire', HoursMeter = COALESCE(@hours, HoursMeter) WHERE Id = @id;",
                    Db.P("@hours", hours), Db.P("@id", asset));
            }

            Db.Execute(connection, transaction, """
                INSERT hire.AssetMovements (ContractLineId, Type, At, RecordedBy, Condition, HoursMeter, FuelFull, Notes)
                VALUES (@line, N'CheckOut', SYSDATETIMEOFFSET(), @by, @condition, @hours, 1, @notes);
                """,
                Db.P("@line", lineId), Db.P("@by", Db.CurrentUser), Db.P("@condition", condition), Db.P("@hours", hours),
                Db.P("@notes", txtNotes.Text.Length == 0 ? null : txtNotes.Text));
            Db.RefreshContractStatus(connection, transaction, contractId);
            Db.Audit(connection, transaction, "CheckedOut", "Contract", contractId.ToString(CultureInfo.InvariantCulture),
                (asset is null ? line["Qty"] + " x " + line["Description"] : cboFleetNo.Text) + " out on " + contractNumber
                + ", condition " + condition + " (counter app).");
            transaction.Commit();
            MessageBox.Show(this, "Checked out.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            txtHours.Clear();
            txtNotes.Clear();
            LoadLines();
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
        {
            Db.ShowError(this, ex);
        }
    }
}
