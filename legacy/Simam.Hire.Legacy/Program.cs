// Built by Junaid Malik · Simam Digital
namespace Simam.Hire.Legacy;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        LegacyFonts.Load();
        Application.ThreadException += (_, e) =>
            MessageBox.Show("An unexpected error occurred:\r\n\r\n" + e.Exception.Message, "Kestrelmoor Hire Counter",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        Application.Run(new MainForm());
    }
}
