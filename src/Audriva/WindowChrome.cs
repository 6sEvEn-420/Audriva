using System.Drawing;
using System.Runtime.InteropServices;

namespace Audriva;

/// <summary>
/// Applies native Windows title-bar and border colours from a theme palette.
/// </summary>
internal static class WindowChrome
{
    internal const int UseImmersiveDarkMode = 20;
    internal const int UseImmersiveDarkModeLegacy = 19;
    internal const int WindowCornerPreference = 33;
    internal const int BorderColor = 34;
    internal const int CaptionColor = 35;
    internal const int TextColor = 36;
    internal const int ColorDefault = unchecked((int)0xFFFFFFFF);
    internal const int CornerRound = 2;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(
        IntPtr hwnd, int attribute, ref int attributeValue, int attributeSize);

    internal static int SetAttribute(IntPtr hwnd, int attribute, int value) =>
        DwmSetWindowAttribute(hwnd, attribute, ref value, sizeof(int));

    internal static int ToColorRef(Color color) =>
        color.R | (color.G << 8) | (color.B << 16);

    internal static void ApplyForPalette(IntPtr hwnd, ThemePalette palette, bool darkMode, bool highContrast)
    {
        var dark = darkMode && !highContrast;
        var build = Environment.OSVersion.Version.Build;
        var enabled = dark ? 1 : 0;
        var result = SetAttribute(hwnd, UseImmersiveDarkMode, enabled);
        if (result < 0 && build is >= 18985 and < 22000)
            _ = SetAttribute(hwnd, UseImmersiveDarkModeLegacy, enabled);

        if (highContrast || build < 22000)
            return;

        // Match the native caption, close-button area and 1 px window border to
        // the same palette as the body in both light and dark themes.
        _ = SetAttribute(hwnd, CaptionColor, ToColorRef(palette.Background));
        _ = SetAttribute(hwnd, TextColor, ToColorRef(palette.Foreground));
        _ = SetAttribute(hwnd, BorderColor, ToColorRef(palette.Border));
        _ = SetAttribute(hwnd, WindowCornerPreference, CornerRound);
    }
}
