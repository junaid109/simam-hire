// Built by Junaid Malik · Simam Digital
using System.Drawing.Text;

namespace Simam.Hire.Legacy;

/// <summary>
/// Loads Simam Display (headings) and Simam Sans (body) from the TTF files in <c>Fonts\</c> (SIL OFL 1.1, see
/// <c>Fonts\OFL.txt</c>). If the files are missing the app falls back to the Windows UI font and says so in the
/// status bar, rather than failing to start.
/// </summary>
internal static class LegacyFonts
{
    private static readonly PrivateFontCollection Collection = new();

    public static bool Loaded { get; private set; }

    public static FontFamily Sans { get; private set; } = SystemFonts.DefaultFont.FontFamily;

    public static FontFamily Display { get; private set; } = SystemFonts.DefaultFont.FontFamily;

    public static void Load()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Fonts");
        foreach (var file in new[] { "SimamSans-Regular.ttf", "SimamSans-SemiBold.ttf", "SimamDisplay-Bold.ttf" })
        {
            var path = Path.Combine(folder, file);
            if (File.Exists(path))
            {
                Collection.AddFontFile(path);
            }
        }

        Sans = Find("Simam Sans") ?? Sans;
        Display = Find("Simam Display") ?? Display;
        Loaded = Sans.Name.StartsWith("Simam", StringComparison.Ordinal);
    }

    /// <summary>Body text, 9 pt by default: dense, as the counter staff were used to.</summary>
    public static Font Body(float size = 9f, FontStyle style = FontStyle.Regular) => new(Sans, size, style);

    public static Font Heading(float size = 14f) =>
        new(Display, size, Display.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : FontStyle.Regular);

    private static FontFamily? Find(string name) =>
        Collection.Families.FirstOrDefault(f => f.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase));
}
