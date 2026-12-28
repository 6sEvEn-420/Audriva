namespace Audriva;

/// <summary>
/// Draws the tray menu in the app palette instead of the Windows default
/// light menu, so the menu follows the current light or dark theme.
/// </summary>
internal sealed class TrayMenuRenderer : ToolStripProfessionalRenderer
{
    private readonly TrayMenuColorTable _table;

    public TrayMenuRenderer() : this(new TrayMenuColorTable())
    {
    }

    private TrayMenuRenderer(TrayMenuColorTable table) : base(table)
    {
        _table = table;
        RoundedEdges = false;
    }

    public Color ForegroundColor { get; private set; } = SystemColors.ControlText;

    public Color MutedColor { get; private set; } = SystemColors.GrayText;

    public void SetPalette(
        Color background,
        Color foreground,
        Color muted,
        Color hover,
        Color pressed,
        Color border,
        Color separator)
    {
        _table.Background = background;
        _table.Hover = hover;
        _table.Pressed = pressed;
        _table.Border = border;
        _table.Separator = separator;
        ForegroundColor = foreground;
        MutedColor = muted;
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        if (!e.Item.Enabled)
            e.TextColor = MutedColor;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = e.Item is null || e.Item.Enabled ? ForegroundColor : MutedColor;
        base.OnRenderArrow(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var rect = e.ImageRectangle;
        if (rect.Width <= 0 || rect.Height <= 0)
            return;

        // Paint the check with the palette foreground so it stays visible on dark menus.
        using var brush = new SolidBrush(_table.Hover);
        e.Graphics.FillRectangle(brush, Rectangle.Inflate(rect, 3, 3));
        ControlPaint.DrawMenuGlyph(e.Graphics, rect, MenuGlyph.Checkmark, ForegroundColor, _table.Hover);
    }
}

/// <summary>Palette table used by <see cref="TrayMenuRenderer"/> for one theme.</summary>
internal sealed class TrayMenuColorTable : ProfessionalColorTable
{
    public Color Background { get; set; } = SystemColors.Control;

    public Color Hover { get; set; } = SystemColors.ControlLight;

    public Color Pressed { get; set; } = SystemColors.ControlDark;

    public Color Border { get; set; } = SystemColors.ControlDark;

    public Color Separator { get; set; } = SystemColors.ControlDark;

    public override Color ToolStripDropDownBackground => Background;

    public override Color ImageMarginGradientBegin => Background;

    public override Color ImageMarginGradientMiddle => Background;

    public override Color ImageMarginGradientEnd => Background;

    public override Color MenuBorder => Border;

    public override Color MenuItemBorder => Hover;

    public override Color MenuItemSelected => Hover;

    public override Color MenuItemSelectedGradientBegin => Hover;

    public override Color MenuItemSelectedGradientEnd => Hover;

    public override Color MenuItemPressedGradientBegin => Pressed;

    public override Color MenuItemPressedGradientEnd => Pressed;

    public override Color SeparatorDark => Separator;

    public override Color SeparatorLight => Separator;

    public override Color CheckBackground => Hover;

    public override Color CheckSelectedBackground => Hover;

    public override Color CheckPressedBackground => Pressed;

    public override Color ToolStripBorder => Border;
}
