using System.Drawing;
using System.Runtime.InteropServices;

namespace Audriva;

/// <summary>
/// Themed modal dialog for the "How to fix" steps of the headset call-quality
/// warning. Uses the main window's palette, fonts and StudioButton so it
/// matches light, dark and High Contrast themes instead of the system MessageBox.
/// </summary>
internal sealed class CallQualityHelpDialog : Form
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaUseImmersiveDarkModeLegacy = 19;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaTextColor = 36;
    private const int DwmwcpRound = 2;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(
        IntPtr hwnd, int attribute, ref int attributeValue, int attributeSize);

    private static readonly string[] Steps =
    [
        "Close that app, or choose another microphone in its input settings (built-in or USB).",
        "Make the built-in microphone the default input in Windows Sound settings.",
        "If you only listen on the headset, turn off Handsfree Telephony for it in Devices and Printers → the headset's Properties → Services.",
        "If the sound does not return to normal, reconnect the headset."
    ];

    private readonly ThemePalette _palette;
    private readonly bool _darkMode;
    private readonly Font _headingFont;

    internal CallQualityHelpDialog(
        ThemePalette palette,
        bool darkMode,
        Font bodyFont,
        Font semiBoldFont,
        Font smallFont,
        string holder,
        Action openSoundSettings,
        float dpiScale)
    {
        _palette = palette;
        _darkMode = darkMode;
        _headingFont = StudioFonts.CreateSemiBold(12F);

        int S(float pixels) => (int)Math.Round(pixels * dpiScale);
        const int modalWidth = 560;
        const int horizontalPadding = 22;
        var contentWidth = modalWidth - (horizontalPadding * 2);
        var columnWidth = S(contentWidth);

        Text = "Audriva — Audio quality";
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ShowIcon = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = palette.Background;
        ForeColor = palette.Foreground;
        Font = bodyFont;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;

        var root = new BufferedTableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 6,
            Padding = new Padding(S(horizontalPadding), S(18), S(horizontalPadding), S(18)),
            Margin = Padding.Empty,
            BackColor = palette.Background
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, columnWidth));
        for (var row = 0; row < 6; row++)
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var heading = MakeLabel("Bluetooth audio is in call quality", _headingFont, palette.WarningStatus, palette.Background);
        heading.MaximumSize = new System.Drawing.Size(columnWidth, 0);
        heading.Margin = new Padding(0, 0, 0, S(8));
        root.Controls.Add(heading, 0, 0);

        var explanation = MakeLabel(
            "Windows switches a Bluetooth headset to Hands-Free call mode (16 kHz mono) while any app uses its microphone, so all PC audio sounds like a phone call.",
            bodyFont, palette.Foreground, palette.Background);
        explanation.MaximumSize = new System.Drawing.Size(columnWidth, 0);
        explanation.Margin = new Padding(0, 0, 0, S(6));
        root.Controls.Add(explanation, 0, 1);

        var holderLabel = MakeLabel(holder, semiBoldFont, palette.Foreground, palette.Background);
        holderLabel.MaximumSize = new System.Drawing.Size(columnWidth, 0);
        holderLabel.Margin = new Padding(0, 0, 0, S(14));
        root.Controls.Add(holderLabel, 0, 2);

        var stepsTitle = MakeLabel("To restore full stereo sound:", semiBoldFont, palette.Foreground, palette.Background);
        stepsTitle.MaximumSize = new System.Drawing.Size(columnWidth, 0);
        stepsTitle.Margin = new Padding(0, 0, 0, S(6));
        root.Controls.Add(stepsTitle, 0, 3);

        var numberWidth = S(26);
        var stepTextWidth = columnWidth - numberWidth;
        var steps = new BufferedTableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 2,
            RowCount = Steps.Length,
            Margin = Padding.Empty,
            BackColor = palette.Background
        };
        steps.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, numberWidth));
        steps.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, stepTextWidth));
        for (var i = 0; i < Steps.Length; i++)
        {
            steps.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var bottomMargin = i == Steps.Length - 1 ? 0 : S(8);
            var number = MakeLabel($"{i + 1}.", bodyFont, palette.WarningStatus, palette.Background);
            number.Margin = new Padding(0, 0, 0, bottomMargin);
            steps.Controls.Add(number, 0, i);
            var text = MakeLabel(Steps[i], bodyFont, palette.Foreground, palette.Background);
            text.MaximumSize = new System.Drawing.Size(stepTextWidth, 0);
            text.Margin = new Padding(0, 0, 0, bottomMargin);
            steps.Controls.Add(text, 1, i);
        }
        root.Controls.Add(steps, 0, 4);

        var buttons = new BufferedTableLayoutPanel
        {
            AutoSize = false,
            Height = S(34),
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, S(16), 0, 0),
            BackColor = palette.Background
        };
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var soundLink = new BufferedLinkLabel
        {
            Text = "Open Sound settings",
            Font = smallFont,
            AutoSize = true,
            LinkColor = palette.Link,
            ActiveLinkColor = palette.ActiveLink,
            VisitedLinkColor = palette.Link,
            LinkBehavior = LinkBehavior.HoverUnderline,
            Anchor = AnchorStyles.Left,
            Margin = Padding.Empty,
            BackColor = palette.Background,
            TabIndex = 0
        };
        soundLink.AccessibleName = "Open Sound settings";
        soundLink.AccessibleDescription = "Opens Windows Sound settings to change the default input device.";
        soundLink.LinkClicked += (_, _) => openSoundSettings();
        buttons.Controls.Add(soundLink, 0, 0);

        var okButton = new StudioButton
        {
            Text = "OK",
            Font = bodyFont,
            Size = new System.Drawing.Size(S(88), S(32)),
            Margin = Padding.Empty,
            Anchor = AnchorStyles.Right,
            BackColor = palette.ButtonBackground,
            ForeColor = palette.Foreground,
            FlatAppearance =
            {
                BorderSize = 1,
                BorderColor = palette.Border,
                MouseOverBackColor = palette.ButtonHover
            },
            PressedBackColor = palette.ButtonHover,
            DisabledBackColor = palette.Background,
            DisabledForeColor = palette.Muted,
            DisabledBorderColor = palette.Border,
            DialogResult = DialogResult.OK,
            TabIndex = 1
        };
        okButton.AccessibleName = "OK";
        buttons.Controls.Add(okButton, 1, 0);
        root.Controls.Add(buttons, 0, 5);

        Controls.Add(root);
        AcceptButton = okButton;
        CancelButton = okButton;
        ActiveControl = okButton;
    }

    private static Label MakeLabel(string text, Font font, Color foreground, Color background) => new()
    {
        Text = text,
        Font = font,
        ForeColor = foreground,
        BackColor = background,
        AutoSize = true,
        Margin = Padding.Empty,
        UseMnemonic = false
    };

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyTitleBarTheme();
    }

    private void ApplyTitleBarTheme()
    {
        var highContrast = SystemInformation.HighContrast;
        var dark = _darkMode && !highContrast;
        var build = Environment.OSVersion.Version.Build;
        var enabled = dark ? 1 : 0;
        var result = DwmSetWindowAttribute(Handle, DwmwaUseImmersiveDarkMode, ref enabled, sizeof(int));
        if (result < 0 && build is >= 18985 and < 22000)
            _ = DwmSetWindowAttribute(Handle, DwmwaUseImmersiveDarkModeLegacy, ref enabled, sizeof(int));

        if (highContrast || build < 22000)
            return;

        // Match the native caption, close-button area and 1 px window border to
        // the same palette as the dialog body in both light and dark themes.
        var captionColor = ToColorRef(_palette.Background);
        var textColor = ToColorRef(_palette.Foreground);
        var borderColor = ToColorRef(_palette.Border);
        var corners = DwmwcpRound;
        _ = DwmSetWindowAttribute(Handle, DwmwaCaptionColor, ref captionColor, sizeof(int));
        _ = DwmSetWindowAttribute(Handle, DwmwaTextColor, ref textColor, sizeof(int));
        _ = DwmSetWindowAttribute(Handle, DwmwaBorderColor, ref borderColor, sizeof(int));
        _ = DwmSetWindowAttribute(Handle, DwmwaWindowCornerPreference, ref corners, sizeof(int));
    }

    private static int ToColorRef(Color color) =>
        color.R | (color.G << 8) | (color.B << 16);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _headingFont.Dispose();
        base.Dispose(disposing);
    }
}
