using System.Drawing.Drawing2D;

namespace Audriva;

/// <summary>
/// Upgraded Sun &lt;-&gt; Saturn morphing theme toggle matching Audriva's layout,
/// with warm glowing solar corona, 8 spinning solar rays, 3D-shaded
/// Saturn sphere, 4 atmospheric cloud bands, dual-band Cassini-division rings,
/// subtle hover lift, and tactile mid-morph scale pulse.
/// Supports transparent backgrounds so Saturn floats cleanly over the dark sky.
/// </summary>
internal sealed class PlanetToggle : Control
{
    private static readonly Color LightSunCore = Color.FromArgb(255, 218, 92);
    private static readonly Color LightSun = Color.FromArgb(255, 178, 12);
    private static readonly Color DarkSun = Color.FromArgb(255, 180, 78);

    private static readonly Color LightBodyTop = Color.FromArgb(245, 206, 122);
    private static readonly Color LightBodyBottom = Color.FromArgb(196, 146, 64);
    private static readonly Color DarkBodyTop = Color.FromArgb(242, 202, 124);
    private static readonly Color DarkBodyBottom = Color.FromArgb(166, 118, 52);

    private static readonly Color LightBand = Color.FromArgb(182, 130, 48);
    private static readonly Color DarkBand = Color.FromArgb(148, 102, 44);
    private static readonly Color LightOuterRing = Color.FromArgb(196, 146, 56);
    private static readonly Color DarkOuterRing = Color.FromArgb(236, 196, 120);
    private static readonly Color DarkInnerRing = Color.FromArgb(204, 162, 92);

    private static readonly (float Centre, float Half, int Alpha)[] Bands =
        [(-0.52f, 0.11f, 120), (-0.12f, 0.14f, 148), (0.34f, 0.10f, 115), (0.60f, 0.06f, 80)];

    private double _value;
    private bool _darkMode;
    private bool _highContrast;
    private bool _hovered;
    private bool _keyHeld;

    public PlanetToggle()
    {
        SetStyle(ControlStyles.UserPaint |
                 ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw |
                 ControlStyles.Selectable |
                 ControlStyles.SupportsTransparentBackColor, true);
        TabStop = true;
        AccessibleRole = AccessibleRole.PushButton;
        Cursor = Cursors.Hand;
        Size = new System.Drawing.Size(42, 34);
        BackColor = Color.Transparent;
    }

    /// <summary>0 shows the sun, 1 shows Saturn. Values between are the morph.</summary>
    public double Value => _value;

    public void SetValue(double value)
    {
        value = Math.Clamp(value, 0d, 1d);
        if (Math.Abs(value - _value) < 0.0001d)
            return;
        _value = value;
        Invalidate();
    }

    public void SetPalette(bool darkMode, bool highContrast = false)
    {
        _darkMode = darkMode;
        _highContrast = highContrast;
        if (BackColor != Color.Transparent)
            BackColor = Color.Transparent;
        Invalidate();
    }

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
        Invalidate();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        _keyHeld = false;
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode != Keys.Enter && e.KeyCode != Keys.Space)
            return;
        e.Handled = true;
        // Ignore keyboard auto-repeat: holding Space or Enter toggles once, like a native button.
        if (_keyHeld)
            return;
        _keyHeld = true;
        OnClick(EventArgs.Empty);
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
        {
            _keyHeld = false;
            e.Handled = true;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        float scale = DeviceDpi / 96f;

        if (Focused && ShowFocusCues)
        {
            using var path = RoundedRect(new RectangleF(1.5f, 1.5f, Width - 3.5f, Height - 3.5f), 4f * scale);
            using var focusPen = new Pen(_highContrast ? SystemColors.ControlText : (_darkMode ? DarkSun : LightSun), 1.4f * scale);
            g.DrawPath(focusPen, path);
        }

        float midPulse = 1f + (0.12f * MathF.Sin((float)(_value * Math.PI)));
        float hoverBoost = _hovered ? 1.06f : 1.0f;

        var state = g.Save();
        g.TranslateTransform(Width / 2f, Height / 2f);
        g.ScaleTransform(scale * midPulse * hoverBoost, scale * midPulse * hoverBoost);
        if (_highContrast)
            DrawHighContrastGlyph(g, _value);
        else
            DrawPlanetGeometry(g, _value, _darkMode);
        g.Restore(state);
    }

    /// <summary>Draws the exact morphing Sun/Saturn icon at arbitrary coordinates (used by crossfade overlay).</summary>
    internal static void DrawAt(Graphics g, float cx, float cy, float dpiScale, double value, bool darkMode, bool highContrast = false)
    {
        double clamped = Math.Clamp(value, 0d, 1d);
        float midPulse = 1f + (0.12f * MathF.Sin((float)(clamped * Math.PI)));
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TranslateTransform(cx, cy);
        g.ScaleTransform(dpiScale * midPulse, dpiScale * midPulse);
        if (highContrast)
            DrawHighContrastGlyph(g, clamped);
        else
            DrawPlanetGeometry(g, clamped, darkMode);
        g.Restore(state);
    }

    private static void DrawHighContrastGlyph(Graphics g, double t)
    {
        float r = 6.0f + (1.7f * (float)t);
        using var brush = new SolidBrush(SystemColors.ControlText);
        using var pen = new Pen(SystemColors.ControlText, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.FillEllipse(brush, -r, -r, r * 2f, r * 2f);
        if (t < 0.5d)
        {
            float inner = r + 2.2f;
            float outer = inner + 2.6f;
            for (int i = 0; i < 8; i++)
            {
                double angle = i * 45.0 * Math.PI / 180.0;
                g.DrawLine(
                    pen,
                    (float)Math.Cos(angle) * inner,
                    (float)Math.Sin(angle) * inner,
                    (float)Math.Cos(angle) * outer,
                    (float)Math.Sin(angle) * outer);
            }
        }
        else
        {
            var state = g.Save();
            g.RotateTransform(-27f);
            g.DrawEllipse(pen, -14.5f, -4.6f, 29f, 9.2f);
            g.Restore(state);
        }
    }

    private static void DrawPlanetGeometry(Graphics g, double t, bool darkMode)
    {
        float r = 6.0f + (1.7f * (float)t);

        Color sunColor = darkMode ? DarkSun : LightSun;
        Color bodyTop = Blend(LightSunCore, darkMode ? DarkBodyTop : LightBodyTop, t);
        Color bodyBottom = Blend(sunColor, darkMode ? DarkBodyBottom : LightBodyBottom, t);
        Color bandColor = darkMode ? DarkBand : LightBand;
        Color outerRingColor = darkMode ? DarkOuterRing : LightOuterRing;
        Color innerRingColor = darkMode ? DarkInnerRing : LightOuterRing;

        // Warm corona glow (fades gently into subtle ambient rim on Saturn).
        float haloR = r + (float)(6.5 - (3.0 * t));
        int haloAlpha = (int)Math.Round(72 - (44 * t));
        using (var haloPath = new GraphicsPath())
        {
            haloPath.AddEllipse(-haloR, -haloR, haloR * 2f, haloR * 2f);
            using var pgb = new PathGradientBrush(haloPath)
            {
                CenterPoint = PointF.Empty,
                CenterColor = Color.FromArgb(haloAlpha, sunColor.R, sunColor.G, sunColor.B),
                SurroundColors = [Color.FromArgb(0, sunColor.R, sunColor.G, sunColor.B)]
            };
            g.FillPath(pgb, haloPath);
        }

        // 8 round-capped solar rays rotating 60 deg as they retract.
        float rayLen = 3.6f * MathF.Pow(1f - (float)t, 1.1f);
        if (rayLen > 0.14f)
        {
            Color rayColor = Color.FromArgb((int)Math.Round(255 * Math.Clamp(1.0 - (t * 1.15), 0d, 1d)),
                Blend(sunColor, bodyTop, 0.25));
            using var pen = new Pen(rayColor, 1.85f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
            for (int i = 0; i < 8; i++)
            {
                double angle = ((i * 45.0) + (60.0 * t)) * Math.PI / 180.0;
                float inner = r + 1.85f;
                float x1 = (float)Math.Cos(angle) * inner;
                float y1 = (float)Math.Sin(angle) * inner;
                float x2 = (float)Math.Cos(angle) * (inner + rayLen);
                float y2 = (float)Math.Sin(angle) * (inner + rayLen);
                g.DrawLine(pen, x1, y1, x2, y2);
            }
        }

        // Saturn ring swing (-42 deg -> -24 deg) with Cassini division.
        float ringAmount = (float)Math.Clamp((t - 0.10) / 0.72, 0d, 1d);
        float ringTilt = -24f - (18f * (1f - ringAmount));
        bool hasRing = ringAmount > 0.01f;
        int outerAlpha = (int)(255 * ringAmount);
        int innerAlpha = (int)(170 * ringAmount);

        const float outerRx = 13.4f, outerRy = 4.3f, outerW = 1.65f;
        const float innerRx = 10.7f, innerRy = 3.35f, innerW = 0.95f;

        var saturnState = g.Save();
        g.RotateTransform(ringTilt);

        if (hasRing)
        {
            using (var outerPen = new Pen(Color.FromArgb(outerAlpha, outerRingColor), outerW))
                g.DrawArc(outerPen, -outerRx, -outerRy, outerRx * 2f, outerRy * 2f, 180f, 180f);
            using (var innerPen = new Pen(Color.FromArgb(innerAlpha, innerRingColor), innerW))
                g.DrawArc(innerPen, -innerRx, -innerRy, innerRx * 2f, innerRy * 2f, 180f, 180f);
        }

        using (var sphereBrush = new LinearGradientBrush(
                   new PointF(-r, -r), new PointF(r, r),
                   bodyTop, bodyBottom))
            g.FillEllipse(sphereBrush, -r, -r, r * 2f, r * 2f);

        if (t > 0.06)
        {
            var clipState = g.Save();
            using (var circle = new GraphicsPath())
            {
                circle.AddEllipse(-r, -r, r * 2f, r * 2f);
                g.SetClip(circle);
                foreach (var (centre, half, baseAlpha) in Bands)
                {
                    using var bandBrush = new SolidBrush(Color.FromArgb((int)(baseAlpha * t), bandColor));
                    g.FillRectangle(bandBrush, -r, (centre - half) * r, r * 2f, half * 2f * r);
                }

                using var specBrush = new SolidBrush(Color.FromArgb((int)(55 * t), 255, 244, 214));
                g.FillEllipse(specBrush, -r * 0.72f, -r * 0.78f, r * 0.95f, r * 0.70f);
            }
            g.Restore(clipState);
        }

        if (hasRing)
        {
            using (var innerPen = new Pen(Color.FromArgb(innerAlpha, innerRingColor), innerW))
                g.DrawArc(innerPen, -innerRx, -innerRy, innerRx * 2f, innerRy * 2f, 0f, 180f);
            using (var outerPen = new Pen(Color.FromArgb(outerAlpha, outerRingColor), outerW))
                g.DrawArc(outerPen, -outerRx, -outerRy, outerRx * 2f, outerRy * 2f, 0f, 180f);
        }

        g.Restore(saturnState);
    }

    private static Color Blend(Color from, Color to, double amount)
    {
        amount = Math.Clamp(amount, 0d, 1d);
        static int Channel(int start, int finish, double t) =>
            (int)Math.Round(start + ((finish - start) * t));
        return Color.FromArgb(
            Channel(from.A, to.A, amount),
            Channel(from.R, to.R, amount),
            Channel(from.G, to.G, amount),
            Channel(from.B, to.B, amount));
    }

    private static GraphicsPath RoundedRect(RectangleF bounds, float radius)
    {
        float d = radius * 2f;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
