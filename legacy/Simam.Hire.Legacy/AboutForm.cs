// Built by Junaid Malik · Simam Digital
namespace Simam.Hire.Legacy;

internal sealed class AboutForm : Form
{
    public AboutForm()
    {
        Text = "About Kestrelmoor Hire Counter";
        Font = LegacyFonts.Body();
        ClientSize = new Size(440, 250);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;

        var heading = new Label { Text = "Kestrelmoor Hire Counter", Font = LegacyFonts.Heading(15f), AutoSize = true, Location = new Point(20, 18) };
        var body = new Label
        {
            Location = new Point(22, 60),
            Size = new Size(400, 130),
            Text = "Version 3.2 (legacy desktop edition)\r\n\r\n"
                + "The original counter app, kept to show the move to the Simam Hire web back office.\r\n\r\n"
                + "Copyright (c) 2026 Junaid Malik, Simam Digital. MIT licence.\r\n"
                + "Fonts: Simam Display and Simam Sans, SIL Open Font Licence 1.1.\r\n\r\n"
                + MainForm.Watermark,
        };
        var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(342, 208), Size = new Size(80, 26) };
        AcceptButton = ok;
        Controls.AddRange([heading, body, ok]);
    }
}
