using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Audriva;

/// <summary>
/// Gives the process a stable notification identity so Windows shows Audriva's
/// own name and icon on tray-balloon / toast notifications.
///
/// Without an explicit identity, Windows derives one from the executable path
/// and caches its icon the first time a notification is shown. If that first
/// notification happened before the exe had an icon, the placeholder icon can
/// stick around forever. Registering the identity ourselves makes the icon
/// deterministic and refreshable on every launch.
/// </summary>
internal static class NotificationIdentity
{
    private const string AppUserModelId = "Audriva.Audriva";
    private const string DisplayName = "Audriva";
    private const string RegistryPath = @"Software\Classes\AppUserModelId\" + AppUserModelId;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SetCurrentProcessExplicitAppUserModelID(string appId);

    public static void Register()
    {
        try
        {
            SetCurrentProcessExplicitAppUserModelID(AppUserModelId);
        }
        catch (Exception)
        {
            // Cosmetic only; the tray icon still works without an explicit identity.
        }

        try
        {
            var iconPath = WriteNotificationIcon();
            using var key = Registry.CurrentUser.CreateSubKey(RegistryPath);
            if (key is null)
            {
                return;
            }

            key.SetValue("DisplayName", DisplayName, RegistryValueKind.ExpandString);
            if (!string.IsNullOrEmpty(iconPath))
            {
                key.SetValue("IconUri", iconPath, RegistryValueKind.ExpandString);
            }
        }
        catch (Exception)
        {
            // Best effort. Notification metadata must never block startup.
        }
    }

    private static string WriteNotificationIcon()
    {
        using var icon = MainForm.LoadApplicationIcon();

        var directory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Audriva");
        Directory.CreateDirectory(directory);

        var path = Path.Combine(directory, "NotificationIcon.png");
        using var bitmap = icon.ToBitmap();
        bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        return path;
    }
}
