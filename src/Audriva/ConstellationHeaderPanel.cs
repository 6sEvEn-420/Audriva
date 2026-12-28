using System.ComponentModel;
using System.Drawing.Text;

namespace Audriva;

/// <summary>
/// Full-width header panel painting the top slice of the continuous deep-universe
/// sky (live seam-free gradient + straight-alpha celestial layer) plus transient
/// celestial events and Audriva's title/subtitle text with no opaque Label boxes.
/// </summary>
internal sealed class ConstellationHeaderPanel : Panel
{
    private const string AppTitle = "Audriva";
    private const string AppSubtitle = "Bluetooth audio relay";

    private readonly PlanetToggle _planetToggle;
    private readonly Func<int> _bandHeightProvider;
    private readonly CelestialEventController? _events;
    private readonly Font _titleFont;
    private readonly Font _subtitleFont;

    private Color _currentBackground;
    private Color _foreground;
    private Color _muted;
    private float _universeOpacity;
    private RectangleF _lastTitleBounds;
    private bool _titleBoundsValid;

    public ConstellationHeaderPanel(
        Color background,
        Color foreground,
        Color muted,
        PlanetToggle existingToggle,
        Func<int> bandHeightProvider,
        CelestialEventController? events)
    {
        _currentBackground = background;
        _foreground = foreground;
        _muted = muted;
        _planetToggle = existingToggle;
        _bandHeightProvider = bandHeightProvider;
        _events = events;

        SetStyle(ControlStyles.UserPaint |
                 ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);

        BackColor = _currentBackground;
        DoubleBuffered = true;

        _titleFont = StudioFonts.CreateTitle(17.5F);
        _subtitleFont = StudioFonts.CreateBody(9.25F);

        _planetToggle.Dock = DockStyle.None;
        _planetToggle.Margin = Padding.Empty;
        Controls.Add(_planetToggle);
        PositionPlanetToggle();
    }

    public RectangleF ToggleBounds => _planetToggle.Bounds;
    public RectangleF LastTitleBounds => _lastTitleBounds;

    public void UpdateVisualState(Color background, Color foreground, Color muted, float universeOpacity)
    {
        _currentBackground = background;
        _foreground = foreground;
        _muted = muted;
        _universeOpacity = Math.Clamp(universeOpacity, 0f, 1f);
        if (BackColor != background)
            BackColor = background;
        Invalidate();
    }

    public void InvalidateEventRegion(Rectangle? dirtyRect)
    {
        if (IsDisposed || !IsHandleCreated)
            return;
        if (dirtyRect.HasValue)
        {
            var clipped = Rectangle.Intersect(ClientRectangle, dirtyRect.Value);
            if (clipped.Width > 0 && clipped.Height > 0)
                Invalidate(clipped);
        }
        else
        {
            Invalidate();
        }
    }

    public RectangleF GetTitleBounds(Graphics g)
    {
        float scale = DeviceDpi / 96f;
        _lastTitleBounds = MeasureTitleBounds(g, scale);
        return _lastTitleBounds;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        _titleBoundsValid = false;
        PositionPlanetToggle();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        _titleBoundsValid = false;
        PositionPlanetToggle();
        Invalidate();
    }

    private void PositionPlanetToggle()
    {
        float scale = DeviceDpi / 96f;
        int padRight = (int)Math.Round(22 * scale);
        int padTop = (int)Math.Round(22 * scale);
        int rowHeight = (int)Math.Round(46 * scale);
        int toggleW = (int)Math.Round(38 * scale);
        int toggleH = (int)Math.Round(38 * scale);

        _planetToggle.Bounds = new Rectangle(
            Width - padRight - toggleW,
            padTop + ((rowHeight - toggleH) / 2),
            toggleW,
            toggleH);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        float scale = DeviceDpi / 96f;
        if (!_titleBoundsValid || _lastTitleBounds.IsEmpty)
        {
            _lastTitleBounds = MeasureTitleBounds(g, scale);
            _titleBoundsValid = true;
        }

        int bandHeight = Math.Max(ClientSize.Height, _bandHeightProvider());
        ConstellationHeaderRenderer.DrawSlice(
            g,
            sliceTop: 0,
            clipRect: e.ClipRectangle,
            fullWidth: ClientSize.Width,
            bandHeight: bandHeight,
            dpiScale: scale,
            currentBackground: _currentBackground,
            universeOpacity: _universeOpacity,
            toggleBounds: _planetToggle.Bounds,
            titleBounds: _lastTitleBounds);

        // Transient celestial events pass behind the Audriva wordmark & Saturn toggle.
        _events?.Draw(g, ClientSize.Width, bandHeight, ClientSize.Height, scale, _universeOpacity);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        float scale = DeviceDpi / 96f;
        int padLeft = (int)Math.Round(22 * scale);
        int padRight = (int)Math.Round(22 * scale);
        int padTop = (int)Math.Round(22 * scale);
        int titleRowHeight = (int)Math.Round(46 * scale);
        int subtitleRowHeight = (int)Math.Round(42 * scale);

        var titleRect = new Rectangle(padLeft, padTop, Math.Max(1, _planetToggle.Left - padLeft - 8), titleRowHeight);
        if (titleRect.IntersectsWith(e.ClipRectangle))
        {
            TextRenderer.DrawText(
                g,
                AppTitle,
                _titleFont,
                titleRect,
                _foreground,
                Color.Transparent,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }

        var subtitleRect = new Rectangle(
            padLeft,
            padTop + titleRowHeight,
            Math.Max(1, ClientSize.Width - padLeft - padRight),
            subtitleRowHeight);
        if (subtitleRect.IntersectsWith(e.ClipRectangle))
        {
            TextRenderer.DrawText(
                g,
                AppSubtitle,
                _subtitleFont,
                subtitleRect,
                _muted,
                Color.Transparent,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
    }

    private RectangleF MeasureTitleBounds(Graphics g, float scale)
    {
        int padLeft = (int)Math.Round(22 * scale);
        int padTop = (int)Math.Round(22 * scale);
        int titleRowHeight = (int)Math.Round(46 * scale);
        var measured = TextRenderer.MeasureText(
            g,
            AppTitle,
            _titleFont,
            new System.Drawing.Size(int.MaxValue, titleRowHeight),
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        return new RectangleF(
            padLeft,
            padTop + ((titleRowHeight - measured.Height) / 2f),
            measured.Width,
            measured.Height);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont.Dispose();
            _subtitleFont.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>
/// Body TableLayoutPanel that renders the seamless lower continuation of the
/// deep-universe sky band (ending on exact currentBackground — zero seam).
/// </summary>
internal sealed class UniverseBodyPanel : TableLayoutPanel
{
    private readonly Func<int> _sliceTopProvider;
    private readonly Func<int> _bandHeightProvider;
    private readonly Func<RectangleF> _toggleBoundsProvider;
    private readonly Func<Graphics, RectangleF> _titleBoundsProvider;

    private Color _currentBackground;
    private float _universeOpacity;

    public UniverseBodyPanel(
        Color initialBackground,
        Func<int> sliceTopProvider,
        Func<int> bandHeightProvider,
        Func<RectangleF> toggleBoundsProvider,
        Func<Graphics, RectangleF> titleBoundsProvider)
    {
        _currentBackground = initialBackground;
        _sliceTopProvider = sliceTopProvider;
        _bandHeightProvider = bandHeightProvider;
        _toggleBoundsProvider = toggleBoundsProvider;
        _titleBoundsProvider = titleBoundsProvider;

        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
    }

    public void UpdateVisualState(Color background, float universeOpacity)
    {
        _currentBackground = background;
        _universeOpacity = Math.Clamp(universeOpacity, 0f, 1f);
        if (BackColor != background)
            BackColor = background;
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        float scale = DeviceDpi / 96f;
        ConstellationHeaderRenderer.DrawSlice(
            e.Graphics,
            sliceTop: _sliceTopProvider(),
            clipRect: e.ClipRectangle,
            fullWidth: ClientSize.Width,
            bandHeight: _bandHeightProvider(),
            dpiScale: scale,
            currentBackground: _currentBackground,
            universeOpacity: _universeOpacity,
            toggleBounds: _toggleBoundsProvider(),
            titleBounds: _titleBoundsProvider(e.Graphics));
    }
}

/// <summary>Double-buffered TableLayoutPanel to prevent out-of-sync square flashes during theme fades.</summary>
internal sealed class BufferedTableLayoutPanel : TableLayoutPanel
{
    public BufferedTableLayoutPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color TopBorderColor { get; set; } = Color.Empty;

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!TopBorderColor.IsEmpty && Width > 0)
        {
            using var pen = new Pen(TopBorderColor, 1f);
            e.Graphics.DrawLine(pen, 0, 0, Width - 1, 0);
        }
    }
}

/// <summary>Double-buffered FlowLayoutPanel to prevent out-of-sync square flashes during theme fades.</summary>
internal sealed class BufferedFlowLayoutPanel : FlowLayoutPanel
{
    public BufferedFlowLayoutPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
    }
}

/// <summary>
/// Double-buffered LinkLabel whose background always paints using its parent's
/// exact current color so no flashing rectangle ever appears around "Audio settings"
/// during Light &lt;-&gt; Dark transitions.
/// </summary>
internal sealed class BufferedLinkLabel : LinkLabel
{
    public BufferedLinkLabel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
    }

    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
        Color bg = Parent?.BackColor ?? BackColor;
        using var brush = new SolidBrush(bg);
        pevent.Graphics.FillRectangle(brush, pevent.ClipRectangle);
    }
}

/// <summary>
/// Double-buffered GroupBox whose border stops cleanly on both sides of its
/// caption text (never draws a stray line through "Audio devices"
/// or flickers during theme transitions / DrawToBitmap).
/// </summary>
internal sealed class SeamFreeGroupBox : GroupBox
{
    public SeamFreeGroupBox()
    {
        SetStyle(ControlStyles.UserPaint |
                 ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = Color.FromArgb(62, 66, 74);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        float scale = DeviceDpi / 96f;
        int padX = (int)Math.Round(10 * scale);
        int textPad = (int)Math.Round(5 * scale);

        var textSize = TextRenderer.MeasureText(
            g, Text, Font, new Size(Math.Max(1, Width - (padX * 2)), Height),
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

        int topY = textSize.Height / 2;
        var borderRect = new Rectangle(0, topY, Width - 1, Math.Max(1, Height - topY - 1));

        using var pen = new Pen(BorderColor, 1f);
        int gapLeft = padX - textPad;
        int gapRight = Math.Min(borderRect.Right, padX + textSize.Width + textPad);

        // Top border in two clean segments around the text gap (no line ever cuts through!).
        g.DrawLine(pen, borderRect.Left, borderRect.Top, gapLeft, borderRect.Top);
        g.DrawLine(pen, gapRight, borderRect.Top, borderRect.Right, borderRect.Top);
        // Left, bottom, right borders.
        g.DrawLine(pen, borderRect.Left, borderRect.Top, borderRect.Left, borderRect.Bottom);
        g.DrawLine(pen, borderRect.Left, borderRect.Bottom, borderRect.Right, borderRect.Bottom);
        g.DrawLine(pen, borderRect.Right, borderRect.Top, borderRect.Right, borderRect.Bottom);

        TextRenderer.DrawText(
            g, Text, Font, new Point(padX, 0), ForeColor, Color.Transparent,
            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
    }
}

/// <summary>
/// Full-client atomic bitmap crossfade overlay used ONLY during the 220 ms
/// Light &lt;-&gt; Dark transition. Eliminates every blocky native Win32 control
/// repaint (buttons, GroupBox, ListBox, TrackBar, LinkLabel, labels) by fading
/// two exact snapshots together in a single double-buffered pass, with the
/// Sun &lt;-&gt; Saturn icon morphing smoothly on top.
/// Both bitmaps are disposed immediately when the transition finishes (0 B RAM at rest).
/// </summary>
internal sealed class ThemeCrossfadeOverlay : Control
{
    private Bitmap? _fromFrame;
    private Bitmap? _toFrame;
    private float _progress;
    private double _toggleValue;
    private bool _darkMode;
    private RectangleF _toggleBounds;

    public ThemeCrossfadeOverlay()
    {
        SetStyle(ControlStyles.UserPaint |
                 ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        Visible = false;
        TabStop = false;
        Enabled = false;
    }

    public bool IsActive => Visible && _fromFrame is not null;

    /// <summary>Snapshots the current blended frame WITHOUT the toggle icon (for rapid re-toggle).</summary>
    public Bitmap CaptureCurrentBlendedFrame(int width, int height)
    {
        var bmp = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        RenderComposite(g, width, height, includeToggle: false);
        return bmp;
    }

    /// <summary>Immediately displays the frozen old snapshot while real controls swap underneath.</summary>
    public void BeginHold(
        Bitmap fromFrame,
        Rectangle bounds,
        RectangleF toggleBounds,
        double toggleValue,
        bool darkMode)
    {
        DisposeBitmaps();
        _fromFrame = fromFrame;
        _toFrame = null;
        _progress = 0f;
        _toggleBounds = toggleBounds;
        _toggleValue = toggleValue;
        _darkMode = darkMode;
        Bounds = bounds;
        Visible = true;
        BringToFront();
        Refresh();
    }

    /// <summary>Attaches the freshly rendered target snapshot and begins fading.</summary>
    public void SetTargetFrame(Bitmap toFrame)
    {
        _toFrame?.Dispose();
        _toFrame = toFrame;
        Invalidate();
    }

    public void UpdateFrame(float progress, double toggleValue, bool darkMode)
    {
        _progress = Math.Clamp(progress, 0f, 1f);
        _toggleValue = toggleValue;
        _darkMode = darkMode;
        Invalidate();
        Update();
    }

    public void EndAndDispose()
    {
        Visible = false;
        DisposeBitmaps();
    }

    private void DisposeBitmaps()
    {
        _fromFrame?.Dispose();
        _fromFrame = null;
        _toFrame?.Dispose();
        _toFrame = null;
    }

    protected override void OnPaint(PaintEventArgs e) => RenderComposite(e.Graphics, Width, Height, includeToggle: true);

    private void RenderComposite(Graphics g, int width, int height, bool includeToggle)
    {
        if (_fromFrame is null || width <= 0 || height <= 0)
            return;

        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Default;

        // 1. Base old snapshot (100% opaque), mapped pixel-for-pixel at any monitor DPI.
        //    DrawImageUnscaled would scale a 96-DPI snapshot to the monitor DPI and crop it
        //    on 125-200% displays, so always pass an explicit destination rectangle.
        DrawFrame(g, _fromFrame, width, height);

        // 2. Smoothly blend the exact new snapshot over it in ONE atomic pass!
        if (_toFrame is not null && _progress > 0.002f)
        {
            if (_progress >= 0.998f)
            {
                DrawFrame(g, _toFrame, width, height);
            }
            else
            {
                using var attrs = new System.Drawing.Imaging.ImageAttributes();
                attrs.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                var cm = new System.Drawing.Imaging.ColorMatrix { Matrix33 = _progress };
                attrs.SetColorMatrix(cm, System.Drawing.Imaging.ColorMatrixFlag.Default, System.Drawing.Imaging.ColorAdjustType.Bitmap);
                g.DrawImage(
                    _toFrame,
                    new Rectangle(0, 0, width, height),
                    0, 0, _toFrame.Width, _toFrame.Height,
                    GraphicsUnit.Pixel,
                    attrs);
            }
        }

        // 3. Draw the crisp live morphing Sun <-> Saturn on top.
        //    Because neither snapshot contains the icon, zero patch square is ever needed!
        if (includeToggle && !_toggleBounds.IsEmpty)
        {
            float dpiScale = DeviceDpi / 96f;
            float cx = _toggleBounds.Left + (_toggleBounds.Width * 0.5f);
            float cy = _toggleBounds.Top + (_toggleBounds.Height * 0.5f);
            PlanetToggle.DrawAt(g, cx, cy, dpiScale, _toggleValue, _darkMode);
        }
    }

    private static void DrawFrame(Graphics g, Bitmap frame, int width, int height) =>
        g.DrawImage(
            frame,
            new Rectangle(0, 0, width, height),
            0, 0, frame.Width, frame.Height,
            GraphicsUnit.Pixel);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            DisposeBitmaps();
        base.Dispose(disposing);
    }
}
