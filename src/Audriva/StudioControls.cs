using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Audriva;

/// <summary>
/// Resolves Windows 11 Segoe UI Variable optical fonts once with automatic
/// fallback to classic Segoe UI on Windows 10.
/// </summary>
internal static class StudioFonts
{
    private static readonly HashSet<string> InstalledFamilies = LoadInstalledFamilies();

    private static HashSet<string> LoadInstalledFamilies()
    {
        try
        {
            using var collection = new InstalledFontCollection();
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var family in collection.Families)
                set.Add(family.Name);
            return set;
        }
        catch (Exception)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static string PickFamily(params string[] candidates)
    {
        foreach (var name in candidates)
        {
            if (InstalledFamilies.Contains(name))
                return name;
        }
        return "Segoe UI";
    }

    public static Font CreateTitle(float sizePt = 17.5F)
    {
        var family = PickFamily("Segoe UI Variable Display Semib", "Segoe UI Variable Display", "Segoe UI Semibold", "Segoe UI");
        var style = family.Contains("Semib", StringComparison.OrdinalIgnoreCase) ? FontStyle.Regular : FontStyle.Bold;
        return new Font(family, sizePt, style, GraphicsUnit.Point);
    }

    public static Font CreateBody(float sizePt = 9F)
    {
        var family = PickFamily("Segoe UI Variable Text", "Segoe UI");
        return new Font(family, sizePt, FontStyle.Regular, GraphicsUnit.Point);
    }

    public static Font CreateSemiBold(float sizePt = 9F)
    {
        var family = PickFamily("Segoe UI Variable Text Semibold", "Segoe UI Semibold", "Segoe UI");
        var style = family.Contains("Semibold", StringComparison.OrdinalIgnoreCase) ? FontStyle.Regular : FontStyle.Bold;
        return new Font(family, sizePt, style, GraphicsUnit.Point);
    }

    public static Font CreateSmall(float sizePt = 8.25F)
    {
        var family = PickFamily("Segoe UI Variable Small", "Segoe UI Variable Text", "Segoe UI");
        return new Font(family, sizePt, FontStyle.Regular, GraphicsUnit.Point);
    }
}

/// <summary>
/// Flat volume slider replacing the native Win32 TrackBar.
/// Eliminates the bright white bar/thumb in dark mode and prevents any flicker
/// during theme transitions while keeping full mouse, wheel, and keyboard control.
/// </summary>
internal sealed partial class FlatVolumeSlider : Control
{
    internal const string InputGainAccessibleName = "Input gain";
    internal const string InputGainAccessibleDescription =
        "Adjusts the phone's incoming audio level from 0 to 100 percent. Changes only the phone audio stream.";

    private int _minimum;
    private int _maximum = 100;
    private int _value = 100;
    private int _smallChange = 1;
    private int _largeChange = 10;
    private bool _hovered;
    private bool _dragging;
    private bool _muted;

    private Color _trackColor = Color.FromArgb(62, 66, 74);
    private Color _fillColor = Color.FromArgb(203, 213, 225);
    private Color _thumbColor = Color.FromArgb(236, 239, 244);
    private Color _disabledTrackColor = Color.FromArgb(46, 49, 55);
    private Color _disabledFillColor = Color.FromArgb(74, 78, 86);
    private Color _disabledThumbColor = Color.FromArgb(98, 103, 112);
    private Color _focusRingColor = Color.FromArgb(148, 163, 184);

    public event EventHandler? ValueChanged;
    internal event EventHandler? DragCompleted;

    public FlatVolumeSlider()
    {
        SetStyle(ControlStyles.UserPaint |
                 ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw |
                 ControlStyles.Selectable |
                 ControlStyles.SupportsTransparentBackColor, true);
        TabStop = true;
        AccessibleRole = AccessibleRole.Slider;
        AccessibleName = InputGainAccessibleName;
        AccessibleDescription = InputGainAccessibleDescription;
        Cursor = Cursors.Hand;
        Size = new System.Drawing.Size(112, 30);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Minimum
    {
        get => _minimum;
        set
        {
            _minimum = value;
            if (_maximum < _minimum) _maximum = _minimum;
            Value = _value;
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Maximum
    {
        get => _maximum;
        set
        {
            _maximum = Math.Max(_minimum, value);
            Value = _value;
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SmallChange
    {
        get => _smallChange;
        set => _smallChange = Math.Max(1, value);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int LargeChange
    {
        get => _largeChange;
        set => _largeChange = Math.Max(1, value);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Muted
    {
        get => _muted;
        set
        {
            if (_muted == value)
                return;
            var oldMuted = _muted;
            _muted = value;
            Invalidate();
            OnMutedChanged(oldMuted);
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => _value;
        set
        {
            var clamped = Math.Clamp(value, _minimum, _maximum);
            if (clamped == _value)
                return;
            var oldValue = _value;
            _value = clamped;
            Invalidate();
            OnValueChanged(oldValue);
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void ApplyTheme(
        Color background,
        Color track,
        Color fill,
        Color thumb,
        Color disabledTrack,
        Color disabledFill,
        Color disabledThumb,
        Color focusRing)
    {
        if (BackColor != background) BackColor = background;
        _trackColor = track;
        _fillColor = fill;
        _thumbColor = thumb;
        _disabledTrackColor = disabledTrack;
        _disabledFillColor = disabledFill;
        _disabledThumbColor = disabledThumb;
        _focusRingColor = focusRing;
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        if (!Enabled)
        {
            EndDrag(releaseCapture: false);
            if (Capture)
                Capture = false;
            _hovered = false;
        }
        Invalidate();
        OnEnabledChangedForAccessibility();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (Enabled)
        {
            _hovered = true;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        Invalidate();
    }

    internal bool IsDragging => _dragging;

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (!Enabled || e.Button != MouseButtons.Left)
            return;
        Focus();
        _dragging = true;
        Capture = true;
        SetValueFromX(e.X);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging && Enabled)
            SetValueFromX(e.X);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        EndDrag(releaseCapture: true);
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture)
            EndDrag(releaseCapture: false);
    }

    private void EndDrag(bool releaseCapture)
    {
        if (!_dragging)
            return;
        _dragging = false;
        if (releaseCapture && Capture)
            Capture = false;
        Invalidate();
        DragCompleted?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!Enabled)
            return;
        if (e is HandledMouseEventArgs handled)
            handled.Handled = true;
        Value += e.Delta > 0 ? _smallChange * 2 : -_smallChange * 2;
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
        OnFocusChangedForAccessibility();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override bool IsInputKey(Keys keyData)
    {
        Keys keyCode = keyData & Keys.KeyCode;
        return keyCode is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown
            || base.IsInputKey(keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!Enabled)
            return;

        switch (e.KeyCode)
        {
            case Keys.Left:
            case Keys.Down:
                Value -= _smallChange;
                e.Handled = true;
                break;
            case Keys.Right:
            case Keys.Up:
                Value += _smallChange;
                e.Handled = true;
                break;
            case Keys.PageDown:
                Value -= _largeChange;
                e.Handled = true;
                break;
            case Keys.PageUp:
                Value += _largeChange;
                e.Handled = true;
                break;
            case Keys.Home:
                Value = _minimum;
                e.Handled = true;
                break;
            case Keys.End:
                Value = _maximum;
                e.Handled = true;
                break;
        }
    }

    private void SetValueFromX(int x)
    {
        float scale = DeviceDpi / 96f;
        float pad = 7f * scale;
        float usable = Math.Max(1f, Width - (pad * 2f));
        float fraction = Math.Clamp((x - pad) / usable, 0f, 1f);
        Value = _minimum + (int)Math.Round((_maximum - _minimum) * fraction);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        Color bg = Parent?.BackColor ?? BackColor;
        using (var bgBrush = new SolidBrush(bg))
            g.FillRectangle(bgBrush, ClientRectangle);

        float scale = DeviceDpi / 96f;
        float pad = 7f * scale;
        float cy = Height / 2f;
        float trackLeft = pad;
        float trackRight = Math.Max(trackLeft + 1f, Width - pad);
        float trackWidth = trackRight - trackLeft;
        float trackH = Math.Max(2f, 2f * scale);
        float fraction = _maximum > _minimum
            ? (float)(_value - _minimum) / (_maximum - _minimum)
            : 0f;
        float thumbX = trackLeft + (trackWidth * fraction);

        Color track = Enabled ? _trackColor : _disabledTrackColor;
        Color fill = Enabled && !_muted ? _fillColor : _disabledFillColor;
        Color thumb = Enabled && !_muted ? _thumbColor : _disabledThumbColor;

        // Hairline background track.
        using (var trackPen = new Pen(track, trackH) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(trackPen, trackLeft, cy, trackRight, cy);

        // Filled progress segment.
        if (thumbX > trackLeft + 0.5f)
        {
            using var fillPen = new Pen(fill, trackH) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(fillPen, trackLeft, cy, thumbX, cy);
        }

        // Thumb grows slightly on hover or drag.
        float diameter = ((_hovered || _dragging) && Enabled ? 12f : 10f) * scale;
        float r = diameter / 2f;
        if (Focused && ShowFocusCues && Enabled)
        {
            float ringR = r + (3f * scale);
            using var focusPen = new Pen(_focusRingColor, 1f * scale);
            g.DrawEllipse(focusPen, thumbX - ringR, cy - ringR, ringR * 2f, ringR * 2f);
        }

        using var thumbBrush = new SolidBrush(thumb);
        g.FillEllipse(thumbBrush, thumbX - r, cy - r, diameter, diameter);
    }
}

/// <summary>
/// Right-aligned connection status label with a 6 px status dot
/// (muted slate for Standby, light or ink for Live, amber for Connecting/Retry).
/// </summary>
internal sealed partial class StatusIndicatorLabel : Control
{
    private Color _dotColor = Color.FromArgb(100, 108, 120);
    private System.Windows.Forms.Timer? _pulseTimer;
    private System.Diagnostics.Stopwatch? _pulseClock;
    private bool _isPulsing;
    private string? _measuredText;
    private Font? _measuredFont;
    private int _measuredAvailableWidth;
    private int _measuredHeight;
    private Size _measuredSize;

    public StatusIndicatorLabel()
    {
        SetStyle(ControlStyles.UserPaint |
                 ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        TabStop = false;
        AccessibleRole = AccessibleRole.StaticText;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsPulsing
    {
        get => _isPulsing;
        set
        {
            if (_isPulsing == value)
                return;
            _isPulsing = value;
            if (_isPulsing)
            {
                _pulseClock ??= new System.Diagnostics.Stopwatch();
                _pulseClock.Restart();
                if (_pulseTimer is null)
                {
                    _pulseTimer = new System.Windows.Forms.Timer { Interval = 33 };
                    _pulseTimer.Tick += (_, _) => Invalidate();
                }
                _pulseTimer.Start();
            }
            else
            {
                _pulseTimer?.Stop();
                _pulseClock?.Stop();
            }
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color DotColor
    {
        get => _dotColor;
        set
        {
            if (_dotColor == value)
                return;
            _dotColor = value;
            Invalidate();
        }
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Invalidate();
    }

    protected override void OnForeColorChanged(EventArgs e)
    {
        base.OnForeColorChanged(e);
        Invalidate();
    }

    protected override void OnBackColorChanged(EventArgs e)
    {
        base.OnBackColorChanged(e);
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        Color bg = Parent?.BackColor ?? BackColor;
        using var brush = new SolidBrush(bg);
        pevent.Graphics.FillRectangle(brush, pevent.ClipRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        float scale = DeviceDpi / 96f;
        float dotSize = 6f * scale;
        float gap = 7f * scale;
        var text = Text ?? string.Empty;
        int availableWidth = Math.Max(1, Width - (int)Math.Ceiling(dotSize + gap));
        if (!string.Equals(_measuredText, text, StringComparison.Ordinal) ||
            !ReferenceEquals(_measuredFont, Font) ||
            _measuredAvailableWidth != availableWidth ||
            _measuredHeight != Height)
        {
            _measuredText = text;
            _measuredFont = Font;
            _measuredAvailableWidth = availableWidth;
            _measuredHeight = Height;
            _measuredSize = TextRenderer.MeasureText(
                g,
                text,
                Font,
                new System.Drawing.Size(availableWidth, Height),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
        var textSize = _measuredSize;

        float totalW = dotSize + gap + textSize.Width;
        float startX = Math.Max(0f, Width - totalW);
        float dotY = (Height - dotSize) / 2f;

        Color effectiveDot = _dotColor;
        if (_isPulsing && _pulseClock is not null)
        {
            double phase = _pulseClock.Elapsed.TotalSeconds * (Math.PI * 2.0 / 1.35);
            double wave = 0.5 + (0.5 * Math.Sin(phase));
            int alpha = (int)Math.Round(96 + (159 * wave));
            effectiveDot = Color.FromArgb(alpha, _dotColor.R, _dotColor.G, _dotColor.B);
        }

        using (var dotBrush = new SolidBrush(effectiveDot))
            g.FillEllipse(dotBrush, startX, dotY, dotSize, dotSize);

        var textRect = new Rectangle(
            (int)Math.Round(startX + dotSize + gap),
            0,
            Math.Max(1, Width - (int)Math.Round(startX + dotSize + gap)),
            Height);

        TextRenderer.DrawText(
            g,
            text,
            Font,
            textRect,
            ForeColor,
            Color.Transparent,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _pulseTimer?.Stop();
            _pulseTimer?.Dispose();
            _pulseTimer = null;
            _pulseClock?.Stop();
            _pulseClock = null;
        }
        base.Dispose(disposing);
    }
}

/// <summary>
/// Flat owner-drawn list box replacing the default Windows blue selection
/// bar with generous row height, calm slate highlight, and a quiet right-aligned
/// "Connected" tag on the active device row.
/// </summary>
internal sealed class StudioDeviceListBox : ListBox
{
    private Color _rowSelectionColor = Color.FromArgb(43, 48, 56);
    private Color _rowHoverBorderColor = Color.FromArgb(72, 79, 90);
    private Color _mutedTextColor = Color.FromArgb(156, 163, 175);
    private Font _tagFont;
    private string? _activeDeviceId;

    public StudioDeviceListBox()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        BorderStyle = BorderStyle.None;
        IntegralHeight = false;
        DoubleBuffered = true;
        ItemHeight = 32;
        _tagFont = StudioFonts.CreateSmall(8F);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string? ActiveDeviceId
    {
        get => _activeDeviceId;
        set
        {
            if (string.Equals(_activeDeviceId, value, StringComparison.Ordinal))
                return;
            _activeDeviceId = value;
            Invalidate();
        }
    }

    public void UpdateRowHeightForDpi()
    {
        float scale = DeviceDpi / 96f;
        int target = Math.Max(26, (int)Math.Round(32 * scale));
        if (ItemHeight != target)
            ItemHeight = target;
    }

    public void ApplyStudioPalette(Color backColor, Color foreColor, Color mutedColor, Color selectionColor, Color selectionEdge)
    {
        if (BackColor != backColor) BackColor = backColor;
        if (ForeColor != foreColor) ForeColor = foreColor;
        _mutedTextColor = mutedColor;
        _rowSelectionColor = selectionColor;
        _rowHoverBorderColor = selectionEdge;
        Invalidate();
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Items.Count)
        {
            using var emptyBg = new SolidBrush(BackColor);
            e.Graphics.FillRectangle(emptyBg, e.Bounds);
            return;
        }

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        float scale = DeviceDpi / 96f;
        int padX = (int)Math.Round(10 * scale);
        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;

        using (var bgBrush = new SolidBrush(BackColor))
            g.FillRectangle(bgBrush, e.Bounds);

        if (selected)
        {
            var inner = new Rectangle(
                e.Bounds.X + (int)Math.Round(4 * scale),
                e.Bounds.Y + (int)Math.Round(2 * scale),
                Math.Max(1, e.Bounds.Width - (int)Math.Round(8 * scale)),
                Math.Max(1, e.Bounds.Height - (int)Math.Round(4 * scale)));
            using var selBrush = new SolidBrush(_rowSelectionColor);
            g.FillRectangle(selBrush, inner);
            using var accentBar = new SolidBrush(_rowHoverBorderColor);
            g.FillRectangle(accentBar, inner.X, inner.Y + (int)Math.Round(5 * scale), Math.Max(2, (int)Math.Round(2 * scale)), Math.Max(1, inner.Height - (int)Math.Round(10 * scale)));
        }

        var item = Items[e.Index];
        string label = item?.ToString() ?? string.Empty;
        bool isLinked = item is BluetoothSource src &&
                        !string.IsNullOrEmpty(_activeDeviceId) &&
                        string.Equals(src.Id, _activeDeviceId, StringComparison.Ordinal);

        int rightReserve = 0;
        bool highContrastSelection = selected && SystemInformation.HighContrast;
        if (isLinked)
        {
            const string tag = "Connected";
            var tagSize = TextRenderer.MeasureText(g, tag, _tagFont, new System.Drawing.Size(200, e.Bounds.Height), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            rightReserve = tagSize.Width + padX + (int)Math.Round(6 * scale);
            var tagRect = new Rectangle(
                e.Bounds.Right - padX - tagSize.Width,
                e.Bounds.Y,
                tagSize.Width,
                e.Bounds.Height);
            TextRenderer.DrawText(
                g,
                tag,
                _tagFont,
                tagRect,
                highContrastSelection ? SystemColors.HighlightText : _mutedTextColor,
                Color.Transparent,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }

        var textRect = new Rectangle(
            e.Bounds.X + padX + (selected ? (int)Math.Round(4 * scale) : 0),
            e.Bounds.Y,
            Math.Max(1, e.Bounds.Width - (padX * 2) - rightReserve),
            e.Bounds.Height);

        TextRenderer.DrawText(
            g,
            label,
            Font,
            textRect,
            highContrastSelection ? SystemColors.HighlightText : ForeColor,
            Color.Transparent,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _tagFont.Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>
/// Flat button that keeps native keyboard, focus and hover behaviour, with
/// readable disabled text. WinForms' default disabled colour is too dark on
/// the dark palette.
/// </summary>
internal sealed class StudioButton : Button
{
    private bool _hovered;
    private bool _pressed;

    public StudioButton()
    {
        DoubleBuffered = true;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 1;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color DisabledBackColor { get; set; } = Color.FromArgb(42, 44, 48);

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color DisabledForeColor { get; set; } = Color.FromArgb(133, 141, 153);

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color DisabledBorderColor { get; set; } = Color.FromArgb(62, 66, 74);

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color PressedBackColor { get; set; } = Color.FromArgb(74, 80, 90);

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hovered = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hovered = false;
        _pressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs mevent)
    {
        base.OnMouseDown(mevent);
        if (mevent.Button == MouseButtons.Left && Enabled)
        {
            _pressed = true;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs mevent)
    {
        base.OnMouseUp(mevent);
        _pressed = false;
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        if (!Enabled)
        {
            _hovered = false;
            _pressed = false;
        }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        var rect = ClientRectangle;
        Color bg;
        Color fg;
        Color border;

        if (!Enabled)
        {
            bg = DisabledBackColor;
            fg = DisabledForeColor;
            border = DisabledBorderColor;
        }
        else if (_pressed)
        {
            bg = PressedBackColor;
            fg = ForeColor;
            border = FlatAppearance.BorderColor;
        }
        else if (_hovered)
        {
            bg = FlatAppearance.MouseOverBackColor.IsEmpty ? BackColor : FlatAppearance.MouseOverBackColor;
            fg = ForeColor;
            border = FlatAppearance.BorderColor;
        }
        else
        {
            bg = BackColor;
            fg = ForeColor;
            border = FlatAppearance.BorderColor;
        }

        using (var bgBrush = new SolidBrush(bg))
            g.FillRectangle(bgBrush, rect);

        if (FlatAppearance.BorderSize > 0)
        {
            using var pen = new Pen(border, 1f);
            g.DrawRectangle(pen, 0, 0, Math.Max(0, rect.Width - 1), Math.Max(0, rect.Height - 1));
        }

        if (Focused && ShowFocusCues && Enabled)
        {
            var focusRect = Rectangle.Inflate(rect, -3, -3);
            if (focusRect.Width > 0 && focusRect.Height > 0)
                ControlPaint.DrawFocusRectangle(g, focusRect, fg, bg);
        }

        TextRenderer.DrawText(
            g,
            Text,
            Font,
            rect,
            fg,
            Color.Transparent,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
    }
}
