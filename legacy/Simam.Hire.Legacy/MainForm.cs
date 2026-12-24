// Built by Junaid Malik · Simam Digital
namespace Simam.Hire.Legacy;

/// <summary>The counter's main menu: three big buttons and a menu bar, unchanged since the app was written.</summary>
internal sealed class MainForm : Form
{
    public const string Watermark = "Built by Junaid Malik · Simam Digital";

    public MainForm()
    {
        Text = "Kestrelmoor Hire Counter v3.2";
        Font = LegacyFonts.Body();
        ClientSize = new Size(640, 420);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = SystemColors.Control;

        var menu = new MenuStrip();
        var file = new ToolStripMenuItem("&File");
        file.DropDownItems.Add("E&xit", null, (_, _) => Close());
        var counter = new ToolStripMenuItem("&Counter");
        counter.DropDownItems.Add("&Customer lookup...\tF2", null, (_, _) => Open(new CustomerLookupForm()));
        counter.DropDownItems.Add("Check &out...\tF3", null, (_, _) => Open(new CheckOutForm()));
        counter.DropDownItems.Add("Check &in...\tF4", null, (_, _) => Open(new CheckInForm()));
        var help = new ToolStripMenuItem("&Help");
        help.DropDownItems.Add("&About...", null, (_, _) => Open(new AboutForm()));
        menu.Items.AddRange([file, counter, help]);

        var title = new Label
        {
            Text = "KESTRELMOOR HIRE",
            Font = LegacyFonts.Heading(20f),
            AutoSize = true,
            Location = new Point(24, 44),
            ForeColor = Color.Navy,
        };
        var subtitle = new Label
        {
            Text = "Counter system  -  choose a task",
            AutoSize = true,
            Location = new Point(27, 84),
        };

        var buttons = new[]
        {
            Button("F2  Customer lookup", 120, () => Open(new CustomerLookupForm())),
            Button("F3  Check out", 190, () => Open(new CheckOutForm())),
            Button("F4  Check in", 260, () => Open(new CheckInForm())),
        };

        var status = new StatusStrip { SizingGrip = false };
        status.Items.Add(new ToolStripStatusLabel(Watermark) { Spring = true, TextAlign = ContentAlignment.MiddleLeft });
        status.Items.Add(new ToolStripStatusLabel(LegacyFonts.Loaded ? "Fonts OK" : "Fonts missing: using Windows font"));
        status.Items.Add(new ToolStripStatusLabel("User: " + Environment.UserName));

        Controls.AddRange([title, subtitle, .. buttons, status, menu]);
        MainMenuStrip = menu;
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            switch (e.KeyCode)
            {
                case Keys.F2: Open(new CustomerLookupForm()); break;
                case Keys.F3: Open(new CheckOutForm()); break;
                case Keys.F4: Open(new CheckInForm()); break;
            }
        };
    }

    private static Button Button(string text, int top, Action click)
    {
        var button = new Button
        {
            Text = text,
            Location = new Point(30, top),
            Size = new Size(260, 52),
            TextAlign = ContentAlignment.MiddleLeft,
            Font = LegacyFonts.Body(11f, FontStyle.Bold),
        };
        button.Click += (_, _) => click();
        return button;
    }

    private void Open(Form form)
    {
        using (form)
        {
            form.ShowDialog(this);
        }
    }
}
