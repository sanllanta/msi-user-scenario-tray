using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using UserScenarioTray.Scenarios;

namespace UserScenarioTray;

/// <summary>
/// Renders a small tray icon for a scenario at runtime (a coloured disc with a
/// single glyph), so no binary .ico assets need to be shipped.
/// </summary>
internal static class ScenarioIcon
{
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public static Icon Create(UserScenario scenario)
    {
        (Color background, string glyph) = Style(scenario);

        using var bitmap = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using var fill = new SolidBrush(background);
            g.FillEllipse(fill, 1, 1, 30, 30);

            using var font = new Font("Segoe UI", 17, FontStyle.Bold, GraphicsUnit.Pixel);
            using var textBrush = new SolidBrush(Color.White);
            using var format = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
            };
            g.DrawString(glyph, font, textBrush, new RectangleF(0, 0, 32, 32), format);
        }

        IntPtr hIcon = bitmap.GetHicon();
        try
        {
            // Clone into a self-owned managed Icon so we can free the native handle now.
            using var temporary = Icon.FromHandle(hIcon);
            return (Icon)temporary.Clone();
        }
        finally
        {
            DestroyIcon(hIcon);
        }
    }

    private static (Color Background, string Glyph) Style(UserScenario scenario) => scenario switch
    {
        UserScenario.ExtremePerformance => (Color.FromArgb(200, 45, 45), "P"),
        UserScenario.Balanced => (Color.FromArgb(40, 110, 200), "B"),
        UserScenario.EcoSilent => (Color.FromArgb(40, 160, 70), "E"),
        UserScenario.SuperBattery => (Color.FromArgb(120, 90, 190), "S"),
        _ => (Color.FromArgb(110, 110, 110), "?"),
    };
}
