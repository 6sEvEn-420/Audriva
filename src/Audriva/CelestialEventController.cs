using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Audriva;

internal enum CelestialEventKind
{
    ShootingStar,
    MeteorShower,
    UfoFlyby,
    AlienPeek
}

internal enum PeekEdge
{
    Left,
    Right,
    Top
}

/// <summary>
/// Manages rare, understated celestial events drawn on a lightweight transient
/// layer OVER the cached deep-universe sky (and BEHIND Audriva text / Saturn).
///
/// Rarity ranking (total weight = 100):
///   - Common     (60%): Single Shooting Star — crisp tapered diagonal streak (0.76-1.12s)
///   - Uncommon   (28%): Meteor Shower        — 4-7 staggered faint parallel streaks (2.2-3.4s)
///   - Rare        (9%): UFO Flyby            — tiny subtle dark-slate craft gliding smoothly (3.4-4.6s)
///   - Ultra-Rare  (3%): Alien Peek (Mascot!) — Audriva's headphone-wearing icy-aqua alien mascot
///                                              with full body, arms & 4-fingered hands:
///                                              1. Grips window edge with both 4-fingered hands
///                                              2. Pulls body up/out bobbing to his headphones
///                                              3. Releases one hand & flips a crisp middle finger
///                                              4. Drops smoothly back behind the edge (4.1s)
///
/// Lifecycle & performance:
///   - Dirty-rectangle damage tracking: invalidates ONLY the small bounding box moved
///     each frame (cuts pixels painted by ~80-95% during shooting stars, UFO &amp; peeks).
///   - Pre-baked straight-alpha sprites (meteor plasma flare, metallic UFO saucer,
///     mascot ambient halo) + reused ImageAttributes eliminate per-frame PathGradientBrush
///     &amp; GraphicsPath allocations (released immediately when hidden in the tray).
///   - Frame timer (16 ms / ~60 FPS) runs ONLY while an event is actively visible (0% CPU when idle).
///   - Cooldown pauses in place (freezing remaining time) whenever minimized, hidden in tray,
///     closed, in light mode, or when Windows UI effects/animations are disabled.
///   - Rarity rolls NEVER happen while minimized or hidden in the tray.
/// </summary>
internal sealed class CelestialEventController : IDisposable
{
    private const int CommonShootingStarWeight = 60;
    private const int UncommonMeteorShowerWeight = 28;
    private const int RareUfoWeight = 9;
    // Remaining 3% = Ultra-Rare AlienPeek.

    private const int FirstEventMinMs = 10_000;
    private const int FirstEventMaxMs = 18_000;
    private const int CooldownMinMs = 25_000;
    private const int CooldownMaxMs = 55_000;
    private const int MinResumeCooldownMs = 2_000;

    private readonly Random _rng = new();
    private readonly System.Windows.Forms.Timer _cooldownTimer = new();
    private readonly System.Windows.Forms.Timer _frameTimer = new() { Interval = 16 };
    private readonly Stopwatch _eventClock = new();
    private readonly Stopwatch _cooldownClock = new();
    private readonly Func<bool> _canRunPredicate;
    private readonly Func<bool> _canRunForcedPredicate;
    private readonly Action<Rectangle?> _invalidateRectCallback;
    private readonly ImageAttributes _alphaAttrs = new();
    private readonly ColorMatrix _alphaMatrix = new();

    private Bitmap? _streakSprite;
    private Bitmap? _ufoSprite;
    private Bitmap? _mascotHaloSprite;
    private Rectangle _lastDirtyRect;
    private int _lastFullWidth;
    private int _lastBandHeight;
    private int _lastHeaderHeight;
    private float _lastDpiScale = 1f;

    private ActiveEvent? _active;
    private double _remainingCooldownMs = -1;
    private bool _disposed;

    public CelestialEventController(
        Func<bool> canRunPredicate,
        Action<Rectangle?> invalidateRectCallback,
        Func<bool>? canRunForcedPredicate = null)
    {
        _canRunPredicate = canRunPredicate;
        _canRunForcedPredicate = canRunForcedPredicate ?? canRunPredicate;
        _invalidateRectCallback = invalidateRectCallback;
        _alphaAttrs.SetWrapMode(WrapMode.TileFlipXY);

        _cooldownTimer.Tick += (_, _) => OnCooldownTick();
        _frameTimer.Tick += (_, _) => OnFrameTick();
    }

    public bool HasActiveEvent => _active is not null;

    /// <summary>Frees pre-baked sprite bitmaps when hidden in the tray (rebuilt lazily on next event).</summary>
    public void ReleaseSprites()
    {
        _streakSprite?.Dispose();
        _streakSprite = null;
        _ufoSprite?.Dispose();
        _ufoSprite = null;
        _mascotHaloSprite?.Dispose();
        _mascotHaloSprite = null;
    }

    private void EnsureSprites()
    {
        if (_streakSprite is null)
            _streakSprite = BuildMeteorStreakSprite(width: 128, height: 10);
        if (_ufoSprite is null)
            _ufoSprite = BuildUfoSprite(width: 96, height: 48);
        if (_mascotHaloSprite is null)
            _mascotHaloSprite = BuildMascotHaloSprite(size: 96);
    }

    /// <summary>
    /// Pre-bakes the exact original premium razor-sharp shooting star trail
    /// (true multi-stop LinearGradientBrush + ColorBlend + tiny pinpoint head glow,
    /// zero chunky starburst cross) into a 5 KB reusable sprite.
    /// Runtime drawing is ONE rotated sprite blit per streak — zero Pen/Brush allocations!
    /// </summary>
    private static Bitmap BuildMeteorStreakSprite(int width, int height)
    {
        var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        float cy = height * 0.5f;
        float tailX = 2f;
        float headX = width - 4.5f;

        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        // Crisp continuous gradient trail (tail -> mid -> glowing head).
        using (var trailBrush = new LinearGradientBrush(
                   new PointF(tailX, cy),
                   new PointF(headX, cy),
                   Color.FromArgb(0, 0x94, 0xA3, 0xB8),
                   Color.FromArgb(255, 0xF0, 0xF5, 0xFF)))
        {
            trailBrush.InterpolationColors = new ColorBlend
            {
                Positions = [0f, 0.35f, 0.72f, 0.92f, 1f],
                Colors =
                [
                    Color.FromArgb(0, 0x94, 0xA3, 0xB8),
                    Color.FromArgb(46, 0xAD, 0xC4, 0xE2),
                    Color.FromArgb(132, 0xC8, 0xDC, 0xF6),
                    Color.FromArgb(228, 0xEC, 0xF3, 0xFF),
                    Color.FromArgb(255, 0xF8, 0xFA, 0xFF)
                ]
            };

            // Hairline crisp tapered tail using 1 smooth thin core line.
            using var pen = new Pen(trailBrush, 1.55f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            g.DrawLine(pen, tailX, cy, headX, cy);
        }

        // Ultra-subtle tight pinpoint halo around the head (never chunky or cross-spiked).
        float haloR = 3.8f;
        using (var haloPath = new GraphicsPath())
        {
            haloPath.AddEllipse(headX - haloR, cy - haloR, haloR * 2f, haloR * 2f);
            using var pgb = new PathGradientBrush(haloPath)
            {
                CenterPoint = new PointF(headX, cy),
                CenterColor = Color.FromArgb(145, 0xE8, 0xF2, 0xFF),
                SurroundColors = [Color.FromArgb(0, 0xB8, 0xD2, 0xF5)]
            };
            g.FillPath(pgb, haloPath);
        }

        // Tiny crisp white-hot meteor head dot.
        float coreD = 2.4f;
        using (var coreBrush = new SolidBrush(Color.FromArgb(255, 0xF6, 0xFA, 0xFF)))
            g.FillEllipse(coreBrush, headX - (coreD * 0.5f), cy - (coreD * 0.5f), coreD, coreD);

        return bmp;
    }

    private static Bitmap BuildUfoSprite(int width, int height)
    {
        var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        float cx = width * 0.5f;
        float cy = height * 0.54f;
        float w = width * 0.58f;
        float h = w * 0.29f;

        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        // Soft ambient atmospheric glow + faint downward ion cone.
        using (var aura = new GraphicsPath())
        {
            aura.AddEllipse(cx - (w * 0.78f), cy - (h * 1.45f), w * 1.56f, h * 2.9f);
            using var pgb = new PathGradientBrush(aura)
            {
                CenterPoint = new PointF(cx, cy),
                CenterColor = Color.FromArgb(62, 0xB8, 0xD2, 0xEE),
                SurroundColors = [Color.FromArgb(0, 0xB8, 0xD2, 0xEE)]
            };
            g.FillPath(pgb, aura);
        }

        // Translucent underside ion shimmer cone.
        PointF[] beam =
        [
            new(cx - (w * 0.18f), cy + (h * 0.22f)),
            new(cx + (w * 0.18f), cy + (h * 0.22f)),
            new(cx + (w * 0.40f), cy + (h * 1.15f)),
            new(cx - (w * 0.40f), cy + (h * 1.15f))
        ];
        using (var beamBrush = new LinearGradientBrush(
                   new PointF(cx, cy + (h * 0.2f)),
                   new PointF(cx, cy + (h * 1.2f)),
                   Color.FromArgb(44, 0xB8, 0xDC, 0xF8),
                   Color.FromArgb(0, 0xB8, 0xDC, 0xF8)))
            g.FillPolygon(beamBrush, beam);

        // Brushed metallic hull.
        using (var hullBrush = new LinearGradientBrush(
                   new PointF(cx, cy - (h * 0.5f)),
                   new PointF(cx, cy + (h * 0.5f)),
                   Color.FromArgb(242, 0x32, 0x3D, 0x4F),
                   Color.FromArgb(248, 0x13, 0x18, 0x22)))
            g.FillEllipse(hullBrush, cx - (w * 0.5f), cy - (h * 0.5f), w, h);

        using (var rimPen = new Pen(Color.FromArgb(185, 0xD2, 0xE0, 0xF2), 1.4f))
            g.DrawEllipse(rimPen, cx - (w * 0.5f), cy - (h * 0.5f), w, h);

        // Glassy top dome + subtle specular glint.
        using (var domeBrush = new LinearGradientBrush(
                   new PointF(cx - (w * 0.16f), cy - (h * 0.9f)),
                   new PointF(cx + (w * 0.16f), cy - (h * 0.1f)),
                   Color.FromArgb(225, 0x62, 0x7A, 0x98),
                   Color.FromArgb(215, 0x1C, 0x25, 0x34)))
            g.FillEllipse(domeBrush, cx - (w * 0.24f), cy - (h * 0.90f), w * 0.48f, h * 0.78f);

        using (var specBrush = new SolidBrush(Color.FromArgb(140, 0xE8, 0xF4, 0xFF)))
            g.FillEllipse(specBrush, cx - (w * 0.13f), cy - (h * 0.78f), w * 0.18f, h * 0.22f);

        return bmp;
    }

    private static Bitmap BuildMascotHaloSprite(int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        float c = size * 0.5f;
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = new GraphicsPath();
        path.AddEllipse(0, 0, size, size);
        using var pgb = new PathGradientBrush(path)
        {
            CenterPoint = new PointF(c, c),
            CenterColor = Color.FromArgb(56, 0x8C, 0xEF, 0xF5),
            SurroundColors = [Color.FromArgb(0, 0x8C, 0xEF, 0xF5)]
        };
        g.FillPath(pgb, path);
        return bmp;
    }

    private void BlitSprite(Graphics g, Bitmap sprite, float x, float y, float w, float h, float alpha)
    {
        alpha = Math.Clamp(alpha, 0f, 1f);
        if (alpha <= 0.01f || w <= 0.5f || h <= 0.5f)
            return;
        var dest = new Rectangle(
            (int)Math.Floor(x),
            (int)Math.Floor(y),
            Math.Max(1, (int)Math.Ceiling(w)),
            Math.Max(1, (int)Math.Ceiling(h)));
        if (alpha >= 0.99f)
        {
            g.DrawImage(sprite, dest, 0, 0, sprite.Width, sprite.Height, GraphicsUnit.Pixel);
            return;
        }
        _alphaMatrix.Matrix33 = alpha;
        _alphaAttrs.SetColorMatrix(_alphaMatrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
        g.DrawImage(sprite, dest, 0, 0, sprite.Width, sprite.Height, GraphicsUnit.Pixel, _alphaAttrs);
    }

    public void SyncLifecycle()
    {
        if (_disposed)
            return;

        if (!_canRunPredicate())
        {
            SuspendImmediately();
            return;
        }

        if (_active is null && !_cooldownTimer.Enabled)
        {
            if (_remainingCooldownMs > 0)
                ResumeCooldown();
            else
                ScheduleNextEvent(FirstEventMinMs, FirstEventMaxMs);
        }
    }

    /// <summary>
    /// Stops both animation and cooldown timers instantly (when minimized, hidden
    /// in tray, or in light mode) while preserving remaining cooldown progress so
    /// rarity rolls never advance off-screen and resuming never resets or bursts.
    /// </summary>
    public void SuspendImmediately()
    {
        if (_cooldownTimer.Enabled)
        {
            double elapsed = _cooldownClock.Elapsed.TotalMilliseconds;
            _remainingCooldownMs = Math.Max(MinResumeCooldownMs, _remainingCooldownMs - elapsed);
            _cooldownTimer.Stop();
            _cooldownClock.Stop();
        }
        CancelActiveEvent();
    }

    /// <summary>Triggers a specific event immediately (used by hidden Dev Mode hotkeys 1-4).</summary>
    public void TriggerPreview(CelestialEventKind kind, PeekEdge? forceEdge = null, bool forceVisible = false)
    {
        if (_disposed)
            return;

        if (forceVisible ? !_canRunForcedPredicate() : !_canRunPredicate())
            return;

        _cooldownTimer.Stop();
        _cooldownClock.Stop();
        _remainingCooldownMs = -1;
        StartEvent(kind, forceEdge, forceVisible);
    }

    public void CancelActiveEvent()
    {
        bool hadActive = _active is not null;
        var prevRect = _lastDirtyRect;
        _active = null;
        _lastDirtyRect = Rectangle.Empty;
        _frameTimer.Stop();
        _eventClock.Reset();
        if (hadActive)
            _invalidateRectCallback(prevRect.IsEmpty ? null : prevRect);
    }

    private void ScheduleNextEvent(int minMs, int maxMs)
    {
        if (_disposed || !_canRunPredicate())
            return;

        _cooldownTimer.Stop();
        int delayMs = _rng.Next(minMs, maxMs + 1);
        _remainingCooldownMs = delayMs;
        _cooldownTimer.Interval = delayMs;
        _cooldownClock.Restart();
        _cooldownTimer.Start();
    }

    private void ResumeCooldown()
    {
        if (_disposed || !_canRunPredicate())
            return;

        int delayMs = Math.Max(MinResumeCooldownMs, (int)Math.Ceiling(_remainingCooldownMs));
        _remainingCooldownMs = delayMs;
        _cooldownTimer.Interval = delayMs;
        _cooldownClock.Restart();
        _cooldownTimer.Start();
    }

    private void OnCooldownTick()
    {
        _cooldownTimer.Stop();
        _cooldownClock.Stop();
        _remainingCooldownMs = -1;
        if (_disposed || !_canRunPredicate() || _active is not null)
            return;

        StartEvent(PickWeightedEvent());
    }

    private CelestialEventKind PickWeightedEvent()
    {
        int roll = _rng.Next(0, 100);
        if (roll < CommonShootingStarWeight)
            return CelestialEventKind.ShootingStar;
        if (roll < CommonShootingStarWeight + UncommonMeteorShowerWeight)
            return CelestialEventKind.MeteorShower;
        if (roll < CommonShootingStarWeight + UncommonMeteorShowerWeight + RareUfoWeight)
            return CelestialEventKind.UfoFlyby;
        return CelestialEventKind.AlienPeek;
    }

    private void StartEvent(CelestialEventKind kind, PeekEdge? forceEdge = null, bool forceVisible = false)
    {
        var created = kind switch
        {
            CelestialEventKind.ShootingStar => CreateShootingStar(),
            CelestialEventKind.MeteorShower => CreateMeteorShower(),
            CelestialEventKind.UfoFlyby => CreateUfoFlyby(),
            CelestialEventKind.AlienPeek => CreateAlienPeek(forceEdge),
            _ => CreateShootingStar()
        };
        _active = created with { ForceVisible = forceVisible };

        _eventClock.Restart();
        _lastDirtyRect = Rectangle.Empty;
        _frameTimer.Start();
        _invalidateRectCallback(null);
    }

    private Rectangle ComputeDirtyRect(ActiveEvent active, double elapsedMs)
    {
        if (_lastFullWidth <= 10 || _lastBandHeight <= 10)
            return Rectangle.Empty;

        int fw = _lastFullWidth;
        int bh = _lastBandHeight;
        int hh = _lastHeaderHeight;
        float s = _lastDpiScale;

        switch (active.Kind)
        {
            case CelestialEventKind.ShootingStar:
            case CelestialEventKind.MeteorShower:
            {
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                foreach (var st in active.Streaks!)
                {
                    double local = elapsedMs - st.DelayMs;
                    if (local <= 0 || local >= st.DurationMs)
                        continue;
                    float t = (float)(local / st.DurationMs);
                    float hx = (st.StartU + (st.DxU * t)) * fw;
                    float hy = (st.StartV + (st.DyV * t)) * bh;
                    float vx = st.DxU * fw;
                    float vy = st.DyV * bh;
                    float len = MathF.Sqrt((vx * vx) + (vy * vy));
                    float tail = st.TailPx * s;
                    float tx = len > 1f ? hx - ((vx / len) * tail) : hx;
                    float ty = len > 1f ? hy - ((vy / len) * tail) : hy;
                    float pad = 16f * s;
                    minX = Math.Min(minX, Math.Min(hx, tx) - pad);
                    minY = Math.Min(minY, Math.Min(hy, ty) - pad);
                    maxX = Math.Max(maxX, Math.Max(hx, tx) + pad);
                    maxY = Math.Max(maxY, Math.Max(hy, ty) + pad);
                }
                if (minX > maxX)
                    return Rectangle.Empty;
                return Rectangle.FromLTRB(
                    (int)Math.Floor(minX), (int)Math.Floor(minY),
                    (int)Math.Ceiling(maxX), (int)Math.Ceiling(maxY));
            }
            case CelestialEventKind.UfoFlyby:
            {
                var p = active.Ufo!.Value;
                float t = Math.Clamp((float)(elapsedMs / active.TotalDurationMs), 0f, 1f);
                float cx = Lerp(p.StartU, p.EndU, t) * fw;
                float wobble = MathF.Sin((t * MathF.PI * 3.0f) + p.Phase) * p.DriftAmp;
                float cy = (p.BaseV + wobble) * bh;
                float halfW = (p.CraftWidthPx * 1.15f) * s;
                float halfH = (p.CraftWidthPx * 0.65f) * s;
                return new Rectangle(
                    (int)Math.Floor(cx - halfW), (int)Math.Floor(cy - halfH),
                    (int)Math.Ceiling(halfW * 2f), (int)Math.Ceiling(halfH * 2f));
            }
            case CelestialEventKind.AlienPeek:
            {
                var peek = active.Alien!.Value;
                float pad = 76f * s;
                if (peek.Edge == PeekEdge.Top)
                {
                    float ax = peek.PositionFrac * fw;
                    return new Rectangle((int)Math.Floor(ax - pad), 0, (int)Math.Ceiling(pad * 2f), (int)Math.Ceiling(112f * s));
                }
                float ay = peek.PositionFrac * hh;
                int x = peek.Edge == PeekEdge.Left ? 0 : (int)Math.Floor(fw - pad);
                return new Rectangle(x, (int)Math.Floor(ay - pad), (int)Math.Ceiling(pad), (int)Math.Ceiling(pad * 1.6f));
            }
            default:
                return Rectangle.Empty;
        }
    }

    private void OnFrameTick()
    {
        if (_disposed || _active is null ||
            !(_active.ForceVisible ? _canRunForcedPredicate() : _canRunPredicate()))
        {
            CancelActiveEvent();
            if (!_disposed && _canRunPredicate())
                ScheduleNextEvent(CooldownMinMs, CooldownMaxMs);
            return;
        }

        double elapsedMs = _eventClock.Elapsed.TotalMilliseconds;
        if (elapsedMs >= _active.TotalDurationMs)
        {
            var cleanupRect = _lastDirtyRect;
            _active = null;
            _lastDirtyRect = Rectangle.Empty;
            _frameTimer.Stop();
            _eventClock.Reset();
            _invalidateRectCallback(cleanupRect.IsEmpty ? null : cleanupRect);
            if (_canRunPredicate())
                ScheduleNextEvent(CooldownMinMs, CooldownMaxMs);
            return;
        }

        var currentRect = ComputeDirtyRect(_active, elapsedMs);
        if (_active.Kind == CelestialEventKind.MeteorShower && currentRect.IsEmpty && _lastDirtyRect.IsEmpty)
            return;

        Rectangle? damage = null;
        if (!_lastDirtyRect.IsEmpty && !currentRect.IsEmpty)
            damage = Rectangle.Union(_lastDirtyRect, currentRect);
        else if (!currentRect.IsEmpty)
            damage = currentRect;
        else if (!_lastDirtyRect.IsEmpty)
            damage = _lastDirtyRect;

        _lastDirtyRect = currentRect;
        _invalidateRectCallback(damage);
    }

    public void Draw(Graphics g, int fullWidth, int bandHeight, int headerHeight, float dpiScale, float universeOpacity)
    {
        _lastFullWidth = fullWidth;
        _lastBandHeight = bandHeight;
        _lastHeaderHeight = headerHeight;
        _lastDpiScale = dpiScale;

        var active = _active;
        if (active is null || fullWidth <= 10 || bandHeight <= 10)
            return;

        float effectiveOpacity = active.ForceVisible ? 1f : universeOpacity;
        if (effectiveOpacity <= 0.05f)
            return;

        EnsureSprites();

        double elapsedMs = _eventClock.Elapsed.TotalMilliseconds;
        var savedState = g.Save();
        float clipHeight = active.Kind == CelestialEventKind.AlienPeek
            ? headerHeight
            : Math.Min(headerHeight, bandHeight * 0.46f);
        g.SetClip(new RectangleF(0, 0, fullWidth, clipHeight));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        switch (active.Kind)
        {
            case CelestialEventKind.ShootingStar:
            case CelestialEventKind.MeteorShower:
                DrawStreaks(g, active.Streaks!, elapsedMs, fullWidth, bandHeight, dpiScale, effectiveOpacity);
                break;

            case CelestialEventKind.UfoFlyby:
                DrawUfo(g, active.Ufo!.Value, elapsedMs, active.TotalDurationMs, fullWidth, bandHeight, dpiScale, effectiveOpacity);
                break;

            case CelestialEventKind.AlienPeek:
                DrawAlienMascotPeek(g, active.Alien!.Value, elapsedMs, active.TotalDurationMs, fullWidth, headerHeight, dpiScale, effectiveOpacity);
                break;
        }

        g.Restore(savedState);
    }

    private ActiveEvent CreateShootingStar()
    {
        bool leftToRight = _rng.NextDouble() < 0.72;
        float startU = leftToRight ? Lerp(0.16f, 0.50f, (float)_rng.NextDouble()) : Lerp(0.56f, 0.86f, (float)_rng.NextDouble());
        float startV = Lerp(0.04f, 0.15f, (float)_rng.NextDouble());
        float dxU = (leftToRight ? 1f : -1f) * Lerp(0.24f, 0.36f, (float)_rng.NextDouble());
        float dyV = Lerp(0.14f, 0.22f, (float)_rng.NextDouble());
        double durationMs = Lerp(760f, 1120f, (float)_rng.NextDouble());
        float tailPx = Lerp(64f, 94f, (float)_rng.NextDouble());
        float widthPx = Lerp(0.85f, 1.25f, (float)_rng.NextDouble());

        var streak = new MeteorStreak(startU, startV, dxU, dyV, DelayMs: 0, durationMs, tailPx, widthPx, PeakAlpha: 0.86f);
        return new ActiveEvent(CelestialEventKind.ShootingStar, durationMs, [streak], null, null);
    }

    private ActiveEvent CreateMeteorShower()
    {
        int count = _rng.Next(4, 8);
        bool leftToRight = _rng.NextDouble() < 0.75;
        float dirSign = leftToRight ? 1f : -1f;
        float baseDxU = dirSign * Lerp(0.19f, 0.28f, (float)_rng.NextDouble());
        float baseDyV = Lerp(0.13f, 0.20f, (float)_rng.NextDouble());

        var streaks = new MeteorStreak[count];
        double maxEnd = 0;
        for (int i = 0; i < count; i++)
        {
            float startU = leftToRight
                ? Lerp(0.10f, 0.68f, (float)_rng.NextDouble())
                : Lerp(0.32f, 0.90f, (float)_rng.NextDouble());
            float startV = Lerp(0.02f, 0.16f, (float)_rng.NextDouble());
            float jitterScale = Lerp(0.82f, 1.18f, (float)_rng.NextDouble());
            double delayMs = (i * Lerp(280f, 440f, (float)_rng.NextDouble())) + Lerp(0f, 160f, (float)_rng.NextDouble());
            double durationMs = Lerp(680f, 1080f, (float)_rng.NextDouble());
            float tailPx = Lerp(40f, 74f, (float)_rng.NextDouble());
            float widthPx = Lerp(0.68f, 1.05f, (float)_rng.NextDouble());
            float peakAlpha = Lerp(0.46f, 0.78f, (float)_rng.NextDouble());

            streaks[i] = new MeteorStreak(startU, startV, baseDxU * jitterScale, baseDyV * jitterScale,
                delayMs, durationMs, tailPx, widthPx, peakAlpha);
            maxEnd = Math.Max(maxEnd, delayMs + durationMs);
        }

        return new ActiveEvent(CelestialEventKind.MeteorShower, maxEnd + 80, streaks, null, null);
    }

    private ActiveEvent CreateUfoFlyby()
    {
        bool leftToRight = _rng.NextDouble() < 0.6;
        float startU = leftToRight ? -0.04f : 1.04f;
        float endU = leftToRight ? 1.04f : -0.04f;
        float baseV = Lerp(0.09f, 0.18f, (float)_rng.NextDouble());
        double durationMs = Lerp(3400f, 4600f, (float)_rng.NextDouble());
        float driftAmp = Lerp(0.008f, 0.014f, (float)_rng.NextDouble());
        float craftWidthPx = Lerp(14f, 18f, (float)_rng.NextDouble());

        var ufo = new UfoPath(startU, endU, baseV, driftAmp, (float)(_rng.NextDouble() * Math.PI * 2.0), craftWidthPx);
        return new ActiveEvent(CelestialEventKind.UfoFlyby, durationMs, null, ufo, null);
    }

    private ActiveEvent CreateAlienPeek(PeekEdge? forceEdge)
    {
        PeekEdge edge = forceEdge ?? (PeekEdge)_rng.Next(0, 3);
        float positionFrac = edge switch
        {
            PeekEdge.Top => Lerp(0.32f, 0.72f, (float)_rng.NextDouble()),
            PeekEdge.Right => Lerp(0.70f, 0.78f, (float)_rng.NextDouble()),
            _ => Lerp(0.56f, 0.72f, (float)_rng.NextDouble())
        };
        const double totalDurationMs = 4100d;
        return new ActiveEvent(CelestialEventKind.AlienPeek, totalDurationMs, null, null,
            new AlienPeekState(edge, positionFrac));
    }

    private void DrawStreaks(
        Graphics g,
        MeteorStreak[] streaks,
        double elapsedMs,
        int fullWidth,
        int bandHeight,
        float dpiScale,
        float universeOpacity)
    {
        var sprite = _streakSprite;
        if (sprite is null)
            return;

        // Exact crisp original look via ONE rotated pre-baked gradient sprite blit per streak
        // (zero Pen/Brush/LinearGradientBrush allocations per frame!).
        var prevInterp = g.InterpolationMode;
        g.InterpolationMode = InterpolationMode.Bilinear;

        foreach (var s in streaks)
        {
            double local = elapsedMs - s.DelayMs;
            if (local <= 0 || local >= s.DurationMs)
                continue;

            float t = (float)(local / s.DurationMs);
            float env = MathF.Sin(Math.Clamp(t, 0f, 1f) * MathF.PI);
            float alpha = s.PeakAlpha * MathF.Pow(env, 0.65f) * universeOpacity;
            if (alpha <= 0.01f)
                continue;

            float headX = (s.StartU + (s.DxU * t)) * fullWidth;
            float headY = (s.StartV + (s.DyV * t)) * bandHeight;

            float vx = s.DxU * fullWidth;
            float vy = s.DyV * bandHeight;
            float angleDeg = MathF.Atan2(vy, vx) * (180f / MathF.PI);
            float tailLen = s.TailPx * dpiScale * (0.55f + (0.45f * env));
            float spriteW = Math.Max(12f, tailLen + (6f * dpiScale));
            float spriteH = Math.Max(6f, 6.2f * (s.WidthPx / 1.05f) * dpiScale);

            var state = g.Save();
            g.TranslateTransform(headX, headY);
            g.RotateTransform(angleDeg);
            // Head sits at ~96.5% across sprite width (width - 4.5 / width).
            BlitSprite(g, sprite, -spriteW * 0.965f, -spriteH * 0.5f, spriteW, spriteH, alpha);
            g.Restore(state);
        }

        g.InterpolationMode = prevInterp;
    }

    private void DrawUfo(
        Graphics g,
        UfoPath path,
        double elapsedMs,
        double totalDurationMs,
        int fullWidth,
        int bandHeight,
        float dpiScale,
        float universeOpacity)
    {
        float t = Math.Clamp((float)(elapsedMs / totalDurationMs), 0f, 1f);
        float edgeFade = SmoothStep(0f, 0.14f, t) * (1f - SmoothStep(0.86f, 1f, t));
        float alpha = 0.92f * edgeFade * universeOpacity;
        if (alpha <= 0.01f)
            return;

        float cx = Lerp(path.StartU, path.EndU, t) * fullWidth;
        float wobble = MathF.Sin((t * MathF.PI * 3.0f) + path.Phase) * path.DriftAmp;
        float cy = (path.BaseV + wobble) * bandHeight;

        float w = path.CraftWidthPx * dpiScale;
        float h = w * 0.29f;

        float direction = path.EndU >= path.StartU ? 1f : -1f;
        float tilt = direction * MathF.Cos((t * MathF.PI * 3.0f) + path.Phase) * 2.5f;

        var state = g.Save();
        g.TranslateTransform(cx, cy);
        g.RotateTransform(tilt);

        // Single pre-baked metallic saucer sprite blit (replaces PathGradientBrush + dome + beam).
        if (_ufoSprite is not null)
        {
            float sprW = w * 1.72f;
            float sprH = sprW * 0.5f;
            BlitSprite(g, _ufoSprite, -sprW * 0.5f, -sprH * 0.54f, sprW, sprH, alpha);
        }

        // Smooth sequential sweeping underbelly running lights.
        float dotD = Math.Max(0.95f, 1.25f * dpiScale);
        float phase = (float)(elapsedMs * 0.009);
        ReadOnlySpan<float> lightX = [-0.28f, 0f, 0.28f];
        ReadOnlySpan<float> lightY = [0.14f, 0.22f, 0.14f];
        for (int i = 0; i < 3; i++)
        {
            float wave = 0.40f + (0.60f * (0.5f + (0.5f * MathF.Sin(phase - (i * 1.15f)))));
            int dotA = Math.Clamp((int)(alpha * wave * 235f), 0, 255);
            using var dotBrush = new SolidBrush(Color.FromArgb(dotA, 0xDC, 0xEE, 0xFF));
            g.FillEllipse(dotBrush, (w * lightX[i]) - (dotD * 0.5f), (h * lightY[i]) - (dotD * 0.5f), dotD, dotD);
        }

        g.Restore(state);
    }

    /// <summary>
    /// Audriva mascot Easter egg: iconic icy-aqua alien wearing over-ear headphones,
    /// full torso + articulated arms + 4-fingered hands.
    /// Timeline (4.1s):
    ///   0.00-0.16: Both 4-fingered hands grab the window edge first!
    ///   0.16-0.36: Pulls body/head out with slight spring settle.
    ///   0.36-0.50: One hand stays gripping; other releases & raises middle finger.
    ///   0.50-0.78: Deadpan stare + subtle head-bob to headphones while holding finger.
    ///   0.78-0.88: Lowers hand back to grip edge.
    ///   0.88-1.00: Retreats cleanly behind edge (hands last).
    /// </summary>
    private void DrawAlienMascotPeek(
        Graphics g,
        AlienPeekState peek,
        double elapsedMs,
        double totalDurationMs,
        int fullWidth,
        int headerHeight,
        float dpiScale,
        float universeOpacity)
    {
        float t = Math.Clamp((float)(elapsedMs / totalDurationMs), 0f, 1f);

        // 1. Edge-grip hands appear first and leave last.
        float gripIn;
        if (t < 0.12f)
            gripIn = SmoothStep(0f, 0.12f, t);
        else if (t < 0.90f)
            gripIn = 1f;
        else
            gripIn = 1f - SmoothStep(0.90f, 1.0f, t);

        // 2. Body/head pulls out AFTER hands grab the edge.
        float bodyOut;
        if (t < 0.14f)
            bodyOut = 0f;
        else if (t < 0.36f)
            bodyOut = EaseOutBack(Math.Clamp((t - 0.14f) / 0.22f, 0f, 1f), overshoot: 0.9f);
        else if (t < 0.86f)
            bodyOut = 1f;
        else
            bodyOut = 1f - SmoothStep(0.86f, 0.97f, t);

        // 3. One hand lets go and raises the middle finger!
        float flipPhase;
        if (t < 0.38f)
            flipPhase = 0f;
        else if (t < 0.50f)
            flipPhase = SmoothStep(0.38f, 0.50f, t);
        else if (t < 0.78f)
            flipPhase = 1f;
        else if (t < 0.87f)
            flipPhase = 1f - SmoothStep(0.78f, 0.87f, t);
        else
            flipPhase = 0f;

        if (gripIn <= 0.01f && bodyOut <= 0.01f)
            return;

        // Subtle headphone-beat bob during the hold phase.
        float beatPhase = (float)(elapsedMs * 0.0085);
        float headBob = bodyOut > 0.5f && t < 0.85f ? MathF.Sin(beatPhase) * 1.4f : 0f;
        float headTilt = bodyOut > 0.5f && t < 0.85f ? MathF.Sin(beatPhase * 0.5f) * 3.2f : 0f;
        float soundPulse = 0.45f + (0.55f * MathF.Abs(MathF.Sin(beatPhase)));

        int alpha = Math.Clamp((int)Math.Round(250f * universeOpacity), 0, 255);

        // Audriva.ico-inspired icy-aqua alien mascot & EVA spacesuit palette.
        var palette = new MascotPalette(
            Alpha: alpha,
            SkinLight: Color.FromArgb(alpha, 0xB8, 0xFA, 0xFB),
            SkinMid: Color.FromArgb(alpha, 0x7E, 0xDF, 0xE6),
            SkinDark: Color.FromArgb(alpha, 0x45, 0x8F, 0x9B),
            Outline: Color.FromArgb(alpha, 0xD2, 0xFC, 0xFE),
            SuitHi: Color.FromArgb(alpha, 0x35, 0x47, 0x5A),
            SuitArmor: Color.FromArgb(alpha, 0x22, 0x2E, 0x3C),
            SuitDeep: Color.FromArgb(alpha, 0x10, 0x16, 0x1F),
            SuitTrim: Color.FromArgb(alpha, 0x62, 0xBA, 0xC6),
            CuffMetal: Color.FromArgb(alpha, 0x56, 0x70, 0x84),
            AccentGlow: Color.FromArgb(Math.Clamp((int)(alpha * (0.55f + (0.45f * soundPulse))), 0, 255), 0x88, 0xF2, 0xF8),
            EyeVoid: Color.FromArgb(alpha, 0x05, 0x09, 0x10),
            EyeGlint: Color.FromArgb(Math.Clamp((int)(alpha * 0.85f), 0, 255), 0xDC, 0xFF, 0xFF),
            PhoneLight: Color.FromArgb(alpha, 0xAE, 0xF5, 0xF8),
            PhoneDark: Color.FromArgb(alpha, 0x4C, 0x9B, 0xA8));

        if (peek.Edge == PeekEdge.Top)
        {
            DrawTopEdgeMascot(g, peek, fullWidth, dpiScale, universeOpacity,
                gripIn, bodyOut, flipPhase, headBob, headTilt, soundPulse, palette);
        }
        else
        {
            DrawSideEdgeMascot(g, peek, fullWidth, headerHeight, dpiScale, universeOpacity,
                gripIn, bodyOut, flipPhase, headBob, headTilt, soundPulse, palette);
        }
    }

    private void DrawSideEdgeMascot(
        Graphics g,
        AlienPeekState peek,
        int fullWidth,
        int headerHeight,
        float dpiScale,
        float universeOpacity,
        float gripIn,
        float bodyOut,
        float flipPhase,
        float headBob,
        float headTilt,
        float soundPulse,
        MascotPalette p)
    {
        // Upright peeking alien mascot in a sculpted sci-fi EVA spacesuit!
        float dir = peek.Edge == PeekEdge.Left ? 1f : -1f;
        float edgeX = peek.Edge == PeekEdge.Left ? 0f : fullWidth;
        float baseY = peek.PositionFrac * headerHeight;

        var rootState = g.Save();
        g.TranslateTransform(edgeX, baseY);
        g.ScaleTransform(dpiScale, dpiScale);

        float bodyX = dir * (-32f + (53f * bodyOut));
        float leanDeg = dir * (10.5f * bodyOut);

        // Pre-baked ambient icy-aqua rim halo sprite (zero PathGradientBrush per frame).
        if (bodyOut > 0.08f && _mascotHaloSprite is not null)
        {
            BlitSprite(g, _mascotHaloSprite, bodyX - 34f, -40f, 68f, 76f, bodyOut * universeOpacity);
        }

        if (bodyOut > 0.05f)
        {
            var bodyState = g.Save();
            g.TranslateTransform(bodyX, 12f);
            g.RotateTransform(leanDeg);

            // 1. Back (edge-gripping) sculpted curved arm reaching seamlessly to the window border
            float gShoulderX = -dir * 13f;
            float gShoulderY = -10f;
            float gHandX = -dir * (19.5f * bodyOut + 1.5f);
            float gHandY = -11f;
            float gElbowX = -dir * 19.5f;
            float gElbowY = -3f;
            DrawSculptedArmSegment(g, gShoulderX, gShoulderY, gElbowX, gElbowY, gHandX, gHandY,
                shoulderW: 6.4f, elbowW: 4.8f, wristW: 3.8f, p);

            // 2. Sculpted organic EVA spacesuit torso (curved shoulders, natural chest, tapered waist)
            DrawSpaceSuitTorso(g, isHangingTop: false, p);

            // 3. Head + Audriva.ico over-ear headphones (overlapping collar naturally)
            DrawMascotHead(g, 0f, -35f + headBob, headTilt * 0.7f, bodyOut, soundPulse, universeOpacity, p);

            // 4. Front (flipping) sculpted curved arm with seamless deltoid pauldron & wrist cuff
            float fShoulderX = dir * 13.5f;
            float fShoulderY = -10f;
            float fHandX = Lerp(dir * (-bodyX + 3f), dir * 24.5f, flipPhase);
            float fHandY = Lerp(-1f, -29f, flipPhase);
            float fElbowX = ((fShoulderX + fHandX) * 0.5f) + (dir * (7.5f - (1.5f * flipPhase)));
            float fElbowY = ((fShoulderY + fHandY) * 0.5f) + (8.5f * flipPhase + 4f * (1f - flipPhase));

            if (flipPhase > 0.02f)
            {
                DrawSculptedArmSegment(g, fShoulderX, fShoulderY, fElbowX, fElbowY, fHandX, fHandY,
                    shoulderW: 6.8f, elbowW: 5.0f, wristW: 3.9f, p);

                if (flipPhase >= 0.28f)
                {
                    float upAmount = SmoothStep(0.28f, 1.0f, flipPhase);
                    var hState = g.Save();
                    g.TranslateTransform(fHandX, fHandY);
                    g.RotateTransform(-leanDeg * 0.65f);
                    g.ScaleTransform(0.86f + (0.20f * upAmount), 0.86f + (0.20f * upAmount));
                    DrawMiddleFingerHand4Fingers(g, -dir, p);
                    g.Restore(hState);
                }
            }

            // Soft shoulder pauldron cap overlapping the flipping arm root for zero seam!
            DrawShoulderPauldron(g, dir, p);

            g.Restore(bodyState);
        }

        // Edge-gripping 4-fingered hands (ALWAYS drawn ON the vertical window border!).
        if (gripIn > 0.01f)
        {
            float upperGripY = -3f;
            float lowerGripY = 17f;
            float upperReach = dir * (1.8f + (3.2f * gripIn));
            DrawSideEdgeGripHand4Fingers(g, upperReach, upperGripY, dir, p);

            if (flipPhase < 0.22f)
            {
                float lowerAlpha = 1f - SmoothStep(0.08f, 0.22f, flipPhase);
                if (lowerAlpha > 0.05f)
                    DrawSideEdgeGripHand4Fingers(g, upperReach, lowerGripY, dir, p);
            }
        }

        g.Restore(rootState);
    }

    private void DrawTopEdgeMascot(
        Graphics g,
        AlienPeekState peek,
        int fullWidth,
        float dpiScale,
        float universeOpacity,
        float gripIn,
        float bodyOut,
        float flipPhase,
        float headBob,
        float headTilt,
        float soundPulse,
        MascotPalette p)
    {
        // Peeks down playfully from the top edge wearing a sculpted sci-fi EVA spacesuit!
        float anchorX = peek.PositionFrac * fullWidth;
        var rootState = g.Save();
        g.TranslateTransform(anchorX, 0f);
        g.ScaleTransform(dpiScale, dpiScale);

        float headY = -28f + (60f * bodyOut) + headBob;
        float torsoY = headY - 29f;

        if (bodyOut > 0.08f && _mascotHaloSprite is not null)
        {
            BlitSprite(g, _mascotHaloSprite, -34f, headY - 24f, 68f, 58f, bodyOut * universeOpacity);
        }

        if (bodyOut > 0.05f)
        {
            // Sculpted hanging EVA torso
            var tState = g.Save();
            g.TranslateTransform(0f, torsoY);
            DrawSpaceSuitTorso(g, isHangingTop: true, p);
            g.Restore(tState);

            // Left gripping sculpted arm reaching cleanly up to y = 0
            DrawSculptedArmSegment(g, -14.5f, torsoY + 12f, -23.5f, torsoY + 8f, -20f, 3.2f,
                shoulderW: 6.2f, elbowW: 4.8f, wristW: 3.8f, p);

            // Flipping right sculpted arm curving smoothly down to show upright middle finger!
            if (flipPhase > 0.02f)
            {
                float sX = 14.5f;
                float sY = torsoY + 12f;
                float hX = Lerp(20f, 26f, flipPhase);
                float hY = Lerp(4f, headY + 9f, flipPhase);
                float eX = ((sX + hX) * 0.5f) + 9f;
                float eY = ((sY + hY) * 0.5f) + 2f;

                DrawSculptedArmSegment(g, sX, sY, eX, eY, hX, hY,
                    shoulderW: 6.4f, elbowW: 4.9f, wristW: 3.9f, p);

                if (flipPhase >= 0.28f)
                {
                    float upAmount = SmoothStep(0.28f, 1.0f, flipPhase);
                    var hState = g.Save();
                    g.TranslateTransform(hX, hY);
                    g.ScaleTransform(0.86f + (0.20f * upAmount), 0.86f + (0.20f * upAmount));
                    DrawMiddleFingerHand4Fingers(g, 1f, p);
                    g.Restore(hState);
                }
            }
            else
            {
                // Both hands gripping before releasing the right hand!
                DrawSculptedArmSegment(g, 14.5f, torsoY + 12f, 23.5f, torsoY + 8f, 20f, 3.2f,
                    shoulderW: 6.2f, elbowW: 4.8f, wristW: 3.8f, p);
            }

            // Head + Audriva.ico over-ear headphones
            DrawMascotHead(g, 0f, headY, headTilt, bodyOut, soundPulse, universeOpacity, p);
        }

        // Gripping 4-fingered hands right on the top border (y = 0)!
        if (gripIn > 0.01f)
        {
            float gripY = 1.0f + (2.8f * gripIn);
            DrawEdgeGripHand4Fingers(g, -20f, gripY, p);
            if (flipPhase < 0.22f)
                DrawEdgeGripHand4Fingers(g, 20f, gripY, p);
        }

        g.Restore(rootState);
    }

    /// <summary>
    /// Draws a sculpted, curved, average-athletic alien EVA spacesuit torso:
    /// contoured shoulders, chest armor plating, tapered waist, metallic neck
    /// pressure-seal ring, and subtle glowing aqua telemetry seams.
    /// </summary>
    private static void DrawSpaceSuitTorso(Graphics g, bool isHangingTop, MascotPalette p)
    {
        var s = g.Save();
        if (isHangingTop)
            g.ScaleTransform(1f, -1f);

        // Slim alien neck emerging from metallic pressure collar
        using (var neckBrush = new SolidBrush(p.SkinDark))
            g.FillRectangle(neckBrush, -4.2f, -26f, 8.4f, 12f);

        // Main sculpted EVA body silhouette (cubic Bezier curves: broad curved shoulders -> tapered waist)
        using (var body = new GraphicsPath())
        {
            // Left trapezius/shoulder curve -> rounded deltoid
            body.AddBezier(
                new PointF(-8.5f, -16.5f),
                new PointF(-15.5f, -15.5f),
                new PointF(-20.5f, -11.0f),
                new PointF(-19.5f, -3.5f));
            // Left chest rib contour curving organically inward to tapered waist
            body.AddBezier(
                new PointF(-19.5f, -3.5f),
                new PointF(-18.2f, 4.5f),
                new PointF(-13.8f, 12.5f),
                new PointF(-12.2f, 22.0f));
            // Slightly flared hip/belt base
            body.AddBezier(
                new PointF(-12.2f, 22.0f),
                new PointF(-4.5f, 25.0f),
                new PointF(4.5f, 25.0f),
                new PointF(12.2f, 22.0f));
            // Right tapered waist -> athletic chest contour
            body.AddBezier(
                new PointF(12.2f, 22.0f),
                new PointF(13.8f, 12.5f),
                new PointF(18.2f, 4.5f),
                new PointF(19.5f, -3.5f));
            // Right deltoid -> shoulder/trapezius
            body.AddBezier(
                new PointF(19.5f, -3.5f),
                new PointF(20.5f, -11.0f),
                new PointF(15.5f, -15.5f),
                new PointF(8.5f, -16.5f));
            // Neck collar saddle
            body.AddBezier(
                new PointF(8.5f, -16.5f),
                new PointF(4.0f, -13.2f),
                new PointF(-4.0f, -13.2f),
                new PointF(-8.5f, -16.5f));
            body.CloseFigure();

            using (var baseBrush = new LinearGradientBrush(
                       new PointF(-20f, -16f), new PointF(20f, 24f), p.SuitHi, p.SuitDeep))
                g.FillPath(baseBrush, body);

            // Clipped curved armor plates & subtle glowing EVA suit seams
            var clipState = g.Save();
            g.SetClip(body);

            // Sculpted central chestplate contour (gives real athletic depth!)
            using (var chest = new GraphicsPath())
            {
                chest.AddBezier(new PointF(-13f, -11f), new PointF(-10f, -4f), new PointF(-8.5f, 5f), new PointF(-6.5f, 12f));
                chest.AddLine(-6.5f, 12f, 6.5f, 12f);
                chest.AddBezier(new PointF(6.5f, 12f), new PointF(8.5f, 5f), new PointF(10f, -4f), new PointF(13f, -11f));
                chest.AddBezier(new PointF(13f, -11f), new PointF(5f, -8f), new PointF(-5f, -8f), new PointF(-13f, -11f));
                chest.CloseFigure();

                using var plateBrush = new LinearGradientBrush(
                    new PointF(0f, -11f), new PointF(0f, 12f), p.SuitHi, p.SuitArmor);
                g.FillPath(plateBrush, chest);
                using var seamPen = new Pen(Color.FromArgb(Math.Clamp((int)(p.Alpha * 0.55f), 0, 255), p.SuitTrim), 0.75f);
                g.DrawPath(seamPen, chest);
            }

            // Two subtle contoured diagonal glowing aqua rib/chest light strips
            using (var stripPen = new Pen(p.AccentGlow, 1.05f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(stripPen, -11.5f, -6.5f, -7.2f, 2.5f);
                g.DrawLine(stripPen, 11.5f, -6.5f, 7.2f, 2.5f);
            }

            // Waist armor band & center buckle hint
            using (var beltPen = new Pen(p.CuffMetal, 2.6f))
                g.DrawArc(beltPen, -15f, 14f, 30f, 9f, 12f, 156f);

            // Subtle pulsing triangular/diamond Audriva chest core emblem
            PointF[] corePts = [new(0f, -5.2f), new(3.1f, -1.6f), new(0f, 2.2f), new(-3.1f, -1.6f)];
            using (var coreBrush = new SolidBrush(p.AccentGlow))
                g.FillPolygon(coreBrush, corePts);

            g.Restore(clipState);

            using var outerPen = new Pen(p.SuitTrim, 0.9f);
            g.DrawPath(outerPen, body);
        }

        // Sleek sculpted metallic EVA collar pressure-seal ring
        using (var collarPath = new GraphicsPath())
        {
            collarPath.AddEllipse(-9.6f, -19.2f, 19.2f, 7.2f);
            using var collarBrush = new LinearGradientBrush(
                new PointF(-9.6f, -19f), new PointF(9.6f, -12f), p.CuffMetal, p.SuitDeep);
            g.FillPath(collarBrush, collarPath);
            using var collarRim = new Pen(p.SuitTrim, 0.8f);
            g.DrawPath(collarRim, collarPath);
        }

        // Inner collar shadow so neck sits realistically inside the spacesuit!
        using (var holeBrush = new SolidBrush(Color.FromArgb(p.Alpha, 0x0A, 0x0E, 0x15)))
            g.FillEllipse(holeBrush, -6.8f, -17.6f, 13.6f, 4.2f);

        g.Restore(s);
    }

    private static void DrawShoulderPauldron(Graphics g, float dir, MascotPalette p)
    {
        // Layered rounded spacesuit shoulder cap smoothing arm-to-torso joint organically.
        var state = g.Save();
        g.TranslateTransform(dir * 14.2f, -10.5f);
        g.RotateTransform(dir * 22f);

        using var pad = new GraphicsPath();
        pad.AddEllipse(-6.6f, -4.6f, 13.2f, 9.2f);
        using var padBrush = new LinearGradientBrush(
            new PointF(-6f, -4.5f), new PointF(6f, 4.5f), p.SuitHi, p.SuitArmor);
        g.FillPath(padBrush, pad);
        using var padRim = new Pen(p.SuitTrim, 0.8f);
        g.DrawPath(padRim, pad);
        using var lightPip = new Pen(p.AccentGlow, 0.9f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawArc(lightPip, -4.5f, -3.2f, 9.0f, 6.0f, dir > 0 ? -50f : 130f, 80f);

        g.Restore(state);
    }

    /// <summary>
    /// Draws a continuous, tapered, organically-curved spacesuit arm sleeve
    /// from shoulder -> elbow -> wrist + metallic wrist cuff ring (zero Lego tubes!).
    /// </summary>
    private static void DrawSculptedArmSegment(
        Graphics g,
        float sX, float sY,
        float eX, float eY,
        float wX, float wY,
        float shoulderW, float elbowW, float wristW,
        MascotPalette p)
    {
        static (float nx, float ny) Perp(float dx, float dy)
        {
            float len = MathF.Sqrt((dx * dx) + (dy * dy));
            if (len < 0.001f)
                return (0f, -1f);
            return (-dy / len, dx / len);
        }

        var (n1x, n1y) = Perp(eX - sX, eY - sY);
        var (n2x, n2y) = Perp(wX - sX, wY - sY);
        var (n3x, n3y) = Perp(wX - eX, wY - eY);

        var p0A = new PointF(sX + (n1x * shoulderW), sY + (n1y * shoulderW));
        var p1A = new PointF(eX + (n2x * elbowW), eY + (n2y * elbowW));
        var p2A = new PointF(wX + (n3x * wristW), wY + (n3y * wristW));

        var p2B = new PointF(wX - (n3x * wristW), wY - (n3y * wristW));
        var p1B = new PointF(eX - (n2x * elbowW), eY - (n2y * elbowW));
        var p0B = new PointF(sX - (n1x * shoulderW), sY - (n1y * shoulderW));

        using (var arm = new GraphicsPath())
        {
            arm.AddBezier(p0A,
                new PointF((p0A.X + p1A.X) * 0.5f, (p0A.Y + p1A.Y) * 0.5f),
                new PointF((p1A.X + p2A.X) * 0.5f, (p1A.Y + p2A.Y) * 0.5f),
                p2A);
            arm.AddLine(p2A, p2B);
            arm.AddBezier(p2B,
                new PointF((p1B.X + p2B.X) * 0.5f, (p1B.Y + p2B.Y) * 0.5f),
                new PointF((p0B.X + p1B.X) * 0.5f, (p0B.Y + p1B.Y) * 0.5f),
                p0B);
            arm.CloseFigure();

            using (var fill = new LinearGradientBrush(
                       new PointF(sX, sY - shoulderW), new PointF(wX, wY + wristW), p.SuitHi, p.SuitDeep))
                g.FillPath(fill, arm);

            // Subtle curved bicep/forearm armor ridge
            using (var ridge = new Pen(Color.FromArgb(115, p.SuitArmor), 1.1f))
                g.DrawLine(ridge, eX - (n2x * (elbowW * 0.4f)), eY - (n2y * (elbowW * 0.4f)),
                                  eX + (n2x * (elbowW * 0.55f)), eY + (n2y * (elbowW * 0.55f)));

            using (var edge = new Pen(p.SuitTrim, 0.85f) { LineJoin = LineJoin.Round })
                g.DrawPath(edge, arm);
        }

        // Sleek metallic wrist pressure-cuff + faint aqua seal ring
        using (var cuffPen = new Pen(p.CuffMetal, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(cuffPen, p2A, p2B);
        using (var glowPen = new Pen(p.AccentGlow, 0.85f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawLine(glowPen,
                wX + (n3x * (wristW * 0.8f)), wY + (n3y * (wristW * 0.8f)),
                wX - (n3x * (wristW * 0.8f)), wY - (n3y * (wristW * 0.8f)));
    }

    private static void DrawMascotHead(
        Graphics g,
        float cx,
        float cy,
        float tiltDeg,
        float bodyOut,
        float soundPulse,
        float universeOpacity,
        MascotPalette p)
    {
        var headState = g.Save();
        g.TranslateTransform(cx, cy);
        g.RotateTransform(tiltDeg);

        // Faint pulsing soundwave arcs beside the earcups while vibing!
        if (bodyOut > 0.65f)
        {
            int waveA = Math.Clamp((int)(soundPulse * 105f * universeOpacity), 0, 255);
            using var wavePen = new Pen(Color.FromArgb(waveA, 0x9C, 0xF4, 0xFA), 0.9f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            float r1 = 17.5f + (soundPulse * 2.2f);
            g.DrawArc(wavePen, -r1 - 1f, -6f, 6f, 12f, 125f, 110f);
            g.DrawArc(wavePen, r1 - 5f, -6f, 6f, 12f, -55f, 110f);
        }

        // Thick curved headband arch (matches Audriva.ico!)
        using (var bandPen = new Pen(p.PhoneLight, 3.0f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            g.DrawArc(bandPen, -14.2f, -18.5f, 28.4f, 25.0f, 188f, 164f);
        using (var bandShade = new Pen(p.PhoneDark, 1.0f))
            g.DrawArc(bandShade, -14.2f, -18.5f, 28.4f, 25.0f, 195f, 150f);

        // Iconic inverted-teardrop alien cranium (matches Audriva.ico!)
        using (var headPath = new GraphicsPath())
        {
            headPath.AddBezier(
                new PointF(0f, -13.5f),
                new PointF(12.2f, -13.5f),
                new PointF(12.4f, 0.2f),
                new PointF(6.2f, 8.2f));
            headPath.AddBezier(
                new PointF(6.2f, 8.2f),
                new PointF(2.8f, 12.2f),
                new PointF(-2.8f, 12.2f),
                new PointF(-6.2f, 8.2f));
            headPath.AddBezier(
                new PointF(-6.2f, 8.2f),
                new PointF(-12.4f, 0.2f),
                new PointF(-12.2f, -13.5f),
                new PointF(0f, -13.5f));
            headPath.CloseFigure();

            using var skinBrush = new LinearGradientBrush(
                new PointF(-10f, -13.5f), new PointF(10f, 12f), p.SkinLight, p.SkinMid);
            g.FillPath(skinBrush, headPath);

            using (var hiBrush = new SolidBrush(Color.FromArgb(Math.Clamp((int)(p.Alpha * 0.42f), 0, 255), 0xE8, 0xFF, 0xFF)))
                g.FillEllipse(hiBrush, -6.5f, -11.2f, 10f, 5.2f);

            using var headPen = new Pen(p.Outline, 0.85f);
            g.DrawPath(headPen, headPath);
        }

        DrawEarCup(g, side: -1f, p.PhoneLight, p.PhoneDark, p.EyeVoid);
        DrawEarCup(g, side: 1f, p.PhoneLight, p.PhoneDark, p.EyeVoid);
        DrawIconEye(g, side: -1f, p.EyeVoid, p.EyeGlint);
        DrawIconEye(g, side: 1f, p.EyeVoid, p.EyeGlint);

        // Subtle deadpan smirk
        using (var mouthPen = new Pen(Color.FromArgb(p.Alpha, 0x1A, 0x36, 0x3E), 0.9f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        })
            g.DrawBezier(mouthPen, -2.4f, 7.6f, -0.5f, 8.2f, 1.2f, 7.8f, 2.6f, 7.1f);

        g.Restore(headState);
    }

    private static void DrawSideEdgeGripHand4Fingers(Graphics g, float edgeX, float cy, float dir, MascotPalette p)
    {
        // Four icy-aqua fingers curling tightly inward over the left/right vertical border!
        var state = g.Save();
        g.TranslateTransform(edgeX, cy);
        g.RotateTransform(dir > 0 ? -90f : 90f);
        DrawEdgeGripHand4Fingers(g, 0f, 0f, p);
        g.Restore(state);
    }

    private static void DrawEarCup(Graphics g, float side, Color lightCol, Color darkCol, Color gapCol)
    {
        // Inner vertical cushion bar
        float innerX = side < 0 ? -13.6f : 10.6f;
        using (var padPath = RoundedRect(new RectangleF(innerX, -6.5f, 3.0f, 13.0f), 1.3f))
        {
            using var padBrush = new SolidBrush(lightCol);
            g.FillPath(padBrush, padPath);
            using var padPen = new Pen(gapCol, 0.7f);
            g.DrawPath(padPen, padPath);
        }

        // Outer rounded shell with dark dividing seam (matches Audriva.ico!)
        float shellX = side < 0 ? -17.0f : 13.6f;
        using (var shellPath = RoundedRect(new RectangleF(shellX, -5.2f, 3.4f, 10.4f), 1.6f))
        {
            using var shellBrush = new LinearGradientBrush(
                new PointF(shellX, -5.2f), new PointF(shellX + 3.4f, 5.2f), lightCol, darkCol);
            g.FillPath(shellBrush, shellPath);
            using var shellPen = new Pen(gapCol, 0.65f);
            g.DrawPath(shellPen, shellPath);
        }
    }

    private static void DrawIconEye(Graphics g, float side, Color eyeVoid, Color eyeGlint)
    {
        // Sleek slanted almond eye matching Audriva.ico's unmistakable expression.
        using (var eye = new GraphicsPath())
        {
            float sx = side;
            eye.AddBezier(
                new PointF(sx * 1.4f, 2.2f),
                new PointF(sx * 2.2f, -2.8f),
                new PointF(sx * 7.8f, -3.5f),
                new PointF(sx * 9.2f, -0.6f));
            eye.AddBezier(
                new PointF(sx * 9.2f, -0.6f),
                new PointF(sx * 8.4f, 3.6f),
                new PointF(sx * 3.4f, 4.4f),
                new PointF(sx * 1.4f, 2.2f));
            eye.CloseFigure();

            using var eyeBrush = new SolidBrush(eyeVoid);
            g.FillPath(eyeBrush, eye);
        }

        // Tiny crisp aqua glint giving him life & character
        using var glint = new SolidBrush(eyeGlint);
        g.FillEllipse(glint, (side * 5.6f) - 0.85f, -1.6f, 1.7f, 1.25f);
    }

    private static void DrawEdgeGripHand4Fingers(Graphics g, float cx, float edgeY, MascotPalette p)
    {
        // Palm base tucked slightly onto edge + FOUR distinct gripping fingers curled over the border.
        using (var palm = RoundedRect(new RectangleF(cx - 5.2f, edgeY - 3.6f, 10.4f, 5.2f), 2.2f))
        {
            using var pb = new SolidBrush(p.SkinDark);
            g.FillPath(pb, palm);
        }

        float[] offsets = [-3.6f, -1.2f, 1.2f, 3.6f];
        float[] heights = [6.0f, 6.9f, 6.7f, 5.6f];
        using var fBrush = new SolidBrush(p.SkinLight);
        using var fPen = new Pen(p.Outline, 0.55f);

        for (int i = 0; i < 4; i++)
        {
            float fx = cx + offsets[i] - 1.05f;
            float fh = heights[i];
            using var finger = RoundedRect(new RectangleF(fx, edgeY - 1.4f, 2.1f, fh), 1.0f);
            g.FillPath(fBrush, finger);
            g.DrawPath(fPen, finger);
        }
    }

    private static void DrawMiddleFingerHand4Fingers(Graphics g, float side, MascotPalette p)
    {
        using var outline = new Pen(p.Outline, 0.65f);
        using var lightBrush = new LinearGradientBrush(
            new PointF(-5f, -12f), new PointF(5f, 6f), p.SkinLight, p.SkinMid);
        using var curledBrush = new SolidBrush(p.SkinDark);

        // Palm (compact rounded fist base)
        using (var palm = RoundedRect(new RectangleF(-5.2f, -1.6f, 10.4f, 7.6f), 2.6f))
        {
            g.FillPath(lightBrush, palm);
            g.DrawPath(outline, palm);
        }

        // Total = EXACTLY 4 fingers:
        //   1. Curled index knuckle (left)
        //   2. TALL EXTENDED MIDDLE FINGER (center-left)
        //   3. Curled pinky/ring knuckle (right)
        //   4. Curled thumb crossing front lower side!
        using (var indexF = RoundedRect(new RectangleF(-4.8f, -2.9f, 2.7f, 3.6f), 1.2f))
        {
            g.FillPath(curledBrush, indexF);
            g.DrawPath(outline, indexF);
        }

        using (var middleF = RoundedRect(new RectangleF(-1.5f, -12.0f, 3.1f, 11.4f), 1.45f))
        {
            g.FillPath(lightBrush, middleF);
            g.DrawPath(outline, middleF);
        }

        using (var outerF = RoundedRect(new RectangleF(2.1f, -2.7f, 2.7f, 3.4f), 1.2f))
        {
            g.FillPath(curledBrush, outerF);
            g.DrawPath(outline, outerF);
        }

        // Tucked thumb curving across the front of the palm (4th digit!)
        float thumbX = side < 0 ? 1.6f : -4.4f;
        using (var thumb = RoundedRect(new RectangleF(thumbX, 0.8f, 4.6f, 2.6f), 1.2f))
        {
            g.FillPath(lightBrush, thumb);
            g.DrawPath(outline, thumb);
        }
    }

    private static GraphicsPath RoundedRect(RectangleF bounds, float radius)
    {
        float d = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static float Lerp(float a, float b, float t) => a + ((b - a) * t);

    private static float EaseOutBack(float t, float overshoot = 1.1f)
    {
        float c1 = overshoot;
        float c3 = c1 + 1f;
        float x = t - 1f;
        return 1f + (c3 * x * x * x) + (c1 * x * x);
    }

    private static float SmoothStep(float edge0, float edge1, float x) =>
        ConstellationHeaderRenderer.SmoothStep(edge0, edge1, x);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _cooldownTimer.Stop();
        _cooldownTimer.Dispose();
        _cooldownClock.Stop();
        _frameTimer.Stop();
        _frameTimer.Dispose();
        _eventClock.Stop();
        _alphaAttrs.Dispose();
        ReleaseSprites();
        _active = null;
    }

    private sealed record ActiveEvent(
        CelestialEventKind Kind,
        double TotalDurationMs,
        MeteorStreak[]? Streaks,
        UfoPath? Ufo,
        AlienPeekState? Alien,
        bool ForceVisible = false);

    private readonly record struct MeteorStreak(
        float StartU,
        float StartV,
        float DxU,
        float DyV,
        double DelayMs,
        double DurationMs,
        float TailPx,
        float WidthPx,
        float PeakAlpha);

    private readonly record struct UfoPath(
        float StartU,
        float EndU,
        float BaseV,
        float DriftAmp,
        float Phase,
        float CraftWidthPx);

    private readonly record struct AlienPeekState(
        PeekEdge Edge,
        float PositionFrac);

    private readonly record struct MascotPalette(
        int Alpha,
        Color SkinLight,
        Color SkinMid,
        Color SkinDark,
        Color Outline,
        Color SuitHi,
        Color SuitArmor,
        Color SuitDeep,
        Color SuitTrim,
        Color CuffMetal,
        Color AccentGlow,
        Color EyeVoid,
        Color EyeGlint,
        Color PhoneLight,
        Color PhoneDark);
}

