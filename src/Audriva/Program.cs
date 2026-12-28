using System.Runtime.InteropServices;

namespace Audriva;

internal static class Program
{
    private const string MutexName = @"Local\Audriva";
    private const string TrayArgument = "--tray";
    private const string MainWindowTitle = "Audriva";
    internal const int ActivateExistingMessage = 0x8000 + 0x451;
    private const int SwRestore = 9;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindWindow(string? className, string? windowName);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool ShowWindowAsync(IntPtr hwnd, int command);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetForegroundWindow(IntPtr hwnd);

    [STAThread]
    private static void Main()
    {
        using var singleInstance = new Mutex(initiallyOwned: true, name: MutexName, out var createdNew);
        if (!createdNew)
        {
            if (!ActivateExistingInstance())
            {
                MessageBox.Show(
                    "Audriva is already running. Its window could not be activated automatically; check the notification area.",
                    "Audriva",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            return;
        }

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        // Establish the notification identity before any window is created so
        // Windows uses Audriva's own name and icon on toast notifications.
        NotificationIdentity.Register();

        Application.ThreadException += (_, e) => ShowUnexpectedError(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception ex)
                ShowUnexpectedError(ex);
        };

        try
        {
            Application.Run(new MainForm(startHidden: HasTrayArgument()));
        }
        catch (Exception ex)
        {
            ShowUnexpectedError(ex);
        }
    }

    private static bool HasTrayArgument()
    {
        foreach (var arg in Environment.GetCommandLineArgs())
        {
            if (string.Equals(arg, TrayArgument, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private static bool ActivateExistingInstance()
    {
        // The mutex is acquired before WinForms creates the main window handle.
        // Retry briefly so a second launch during startup can still activate it.
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var hwnd = FindWindow(null, MainWindowTitle);
            if (hwnd != IntPtr.Zero)
            {
                ShowWindowAsync(hwnd, SwRestore);
                PostMessage(hwnd, ActivateExistingMessage, IntPtr.Zero, IntPtr.Zero);
                SetForegroundWindow(hwnd);
                return true;
            }

            Thread.Sleep(50);
        }

        return false;
    }

    private static void ShowUnexpectedError(Exception exception)
    {
        var details = $"{exception.GetType().Name}: {exception.Message}\n\nError code: 0x{exception.HResult:X8}";
        try
        {
            MessageBox.Show(
                $"Audriva encountered an unexpected error.\n\n{details}",
                "Audriva",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        catch
        {
            // Avoid raising another exception during process teardown.
        }
    }
}
