// Built by Junaid Malik · Simam Digital
using System.Data;
using System.Globalization;

namespace Simam.Hire.Legacy;

/// <summary>
/// Check in (legacy screen frmCheckIn). Lists everything out, filtered by contract or fleet number; the counter picks a
/// line, grades it and can raise one damage charge. Known behaviour, kept as it was:
/// <list type="bullet">
/// <item>The return date is always today; a late-booked return cannot be back-dated.</item>
/// <item>Fuel is not recorded (stored as not full).</item>
/// <item>The hours meter is free text, as on check-out.</item>
/// <item>The machine goes back to Available whatever its condition, even grade D.</item>
/// </list>
/// </summary>
internal sealed class CheckInForm : Form
{
    private readonly TextBox txtFilter = new() { Location = new Point(142, 14), Width = 160, CharacterCasing = CharacterCasing.Upper };
    private readonly Button btnRefresh = new() { Text = "&Refresh", Location = new Point(310, 12), Size = new Size(80, 25) };
    private readonly DataGridView grdOut = new()
    {
        Location = new Point(12, 46),
        Size = new Size(860, 250),
        ReadOnly = true,
        AllowUserToAddRows = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
        RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells,
        BackgroundColor = SystemColors.Window,
    };

    private readonly ComboBox cboCondition = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
    private readonly TextBox txtHours = new() { Width = 200 };
    private readonly TextBox txtNotes = new() { Width = 560, Height = 50, Multiline = true };
    private readonly CheckBox chkDamage = new() { Text = "Raise damage charge", AutoSize = true };
    private readonly TextBox txtDamageDesc = new() { Width = 360, Enabled = false };
    private readonly TextBox txtDamageAmount = new() { Width = 90, Enabled = false };
    private readonly Button btnCheckIn = new() { Text = "Check &In", Size = new Size(110, 30) };
    private readonly Button btnClose = new() { Text = "Close", Size = new Size(90, 30), DialogResult = DialogResult.Cancel };

    public CheckInForm()
    {
        Text = "Check In";
        Font = LegacyFonts.Body();
        ClientSize = new Size(884, 500);
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;

        cboCondition.Items.AddRange(["A - As new", "B - Normal wear", "C - Damaged, working", "D - Not fit for hire"]);
        cboCondition.SelectedIndex = 1;

        Controls.Add(new Label { Text = "Contract / fleet no:", Location = new Point(12, 17), AutoSize = true });
        Controls.AddRange([txtFilter, btnRefresh, grdOut]);
        AddRow("Condition:", cboCondition, 310);
        AddRow("Hours meter:", txtHours, 340);
        AddRow("Notes:", txtNotes, 370);
        chkDamage.Location = new Point(12, 432);
        txtDamageDesc.Location = new Point(160, 430);
        txtDamageAmount.Location = new Point(560, 430);
        Controls.AddRange([chkDamage, txtDamageDesc, new Label { Text = "£", Location = new Point(544, 433), AutoSize = true }, txtDamageAmount]);
        btnCheckIn.Location = new Point(660, 462);
        btnClose.Location = new Point(782, 462);
        Controls.AddRange([btnCheckIn, btnClose]);
        AcceptButton = btnRefresh;
        CancelButton = btnClose;

        btnRefresh.Click += (_, _) => LoadOut();
        chkDamage.CheckedChanged += (_, _) => txtDamageDesc.Enabled = txtDamageAmount.Enabled = chkDamage.Checked;
        btnCheckIn.Click += (_, _) => CheckIn();
        Load += (_, _) => LoadOut();
    }

    private void AddRow(string label, Control input, int top)
    {
        Controls.Add(new Label { Text = label, Location = new Point(12, top + 3), AutoSize = true });
        input.Location = new Point(142, top);
        Controls.Add(input);
    }

    private void LoadOut()
    {
        try
        {
            const string sql = """
                SELECT cl.Id, c.Id AS ContractId, c.Number AS Contract, cu.Name AS Customer, m.Name AS Item, a.Id AS AssetId,
                       a.AssetTag AS [Fleet no], cl.Quantity AS Qty, cl.OnHireDate AS [Out], c.ExpectedEnd AS Due,
                       cl.Status, d.Code AS Depot
                FROM hire.ContractLines cl
                JOIN hire.Contracts c ON c.Id = cl.ContractId
                JOIN hire.Customers cu ON cu.Id = c.CustomerId
                JOIN hire.Models m ON m.Id = cl.ModelId
                JOIN hire.Depots d ON d.Id = c.DepotId
                LEFT JOIN hire.Assets a ON a.Id = cl.AssetId
                WHERE cl.Status IN (N'OnHire', N'OffHired')
                  AND (@filter = '' OR c.Number LIKE @like OR a.AssetTag LIKE @like)
                ORDER BY c.ExpectedEnd, c.Number;
                """;
            var filter = txtFilter.Text.Trim();
            grdOut.DataSource = Db.Query(sql, Db.P("@filter", filter), Db.P("@like", "%" + filter + "%"));
            grdOut.Columns["Id"]!.Visible = false;
            grdOut.Columns["ContractId"]!.Visible = false;
            grdOut.Columns["AssetId"]!.Visible = false;
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
        {
            Db.ShowError(this, ex);
        }
    }

    private void CheckIn()
    {
        if (grdOut.CurrentRow?.DataBoundItem is not DataRowView line)
        {
            MessageBox.Show(this, "Select an item first.", Text);
            return;
        }

        decimal damage = 0;
        if (chkDamage.Checked
            && (txtDamageDesc.Text.Trim().Length == 0
                || !decimal.TryParse(txtDamageAmount.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out damage)
                || damage <= 0))
        {
            MessageBox.Show(this, "Enter a description and an amount for the damage charge.", Text, MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
            return;
        }

        if (MessageBox.Show(this, "Check in " + line["Item"] + " from " + line["Contract"] + "?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }

        int? hours = int.TryParse(txtHours.Text.Trim(), NumberStyles.Integer, CultureInfo.CurrentCulture, out var h) ? h : null;
        var condition = cboCondition.Text[..1];
        var lineId = (int)line["Id"];
        var contractId = (int)line["ContractId"];
        var assetId = line["AssetId"] is int a ? a : (int?)null;

        try
        {
            using var connection = Db.Open();
            using var transaction = connection.BeginTransaction();
            Db.Execute(connection, transaction, """
                UPDATE hire.ContractLines
                SET Status = N'Returned', ReturnedOn = CAST(GETDATE() AS date),
                    OffHireDate = COALESCE(OffHireDate, CAST(GETDATE() AS date))
                WHERE Id = @id;
                """, Db.P("@id", lineId));
            if (assetId is not null)
            {
                Db.Execute(connection, transaction,
                    "UPDATE hire.Assets SET Status = N'Available', HoursMeter = COALESCE(@hours, HoursMeter) WHERE Id = @id;",
                    Db.P("@hours", hours), Db.P("@id", assetId));
            }

            Db.Execute(connection, transaction, """
                INSERT hire.AssetMovements (ContractLineId, Type, At, RecordedBy, Condition, HoursMeter, FuelFull, Notes)
                VALUES (@line, N'CheckIn', SYSDATETIMEOFFSET(), @by, @condition, @hours, 0, @notes);
                """,
                Db.P("@line", lineId), Db.P("@by", Db.CurrentUser), Db.P("@condition", condition), Db.P("@hours", hours),
                Db.P("@notes", txtNotes.Text.Length == 0 ? null : txtNotes.Text));

            if (chkDamage.Checked)
            {
                Db.Execute(connection, transaction, """
                    INSERT hire.DamageCharges (ContractLineId, Description, Amount, Status, RaisedAt, RaisedBy)
                    VALUES (@line, @description, @amount, N'Raised', SYSDATETIMEOFFSET(), @by);
                    """,
                    Db.P("@line", lineId), Db.P("@description", txtDamageDesc.Text.Trim()), Db.P("@amount", damage), Db.P("@by", Db.CurrentUser));
            }

            Db.RefreshContractStatus(connection, transaction, contractId);
            Db.Audit(connection, transaction, "CheckedIn", "Contract", contractId.ToString(CultureInfo.InvariantCulture),
                (line["Fleet no"] is string tag ? tag : line["Qty"] + " x " + line["Item"]) + " back from " + line["Contract"]
                + ", condition " + condition + (chkDamage.Checked ? ", damage charge raised" : "") + " (counter app).");
            transaction.Commit();
            MessageBox.Show(this, "Checked in.", Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            txtHours.Clear();
            txtNotes.Clear();
            chkDamage.Checked = false;
            txtDamageDesc.Clear();
            txtDamageAmount.Clear();
            LoadOut();
        }
        catch (Microsoft.Data.SqlClient.SqlException ex)
        {
            Db.ShowError(this, ex);
        }
    }
}
