using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Audriva;

/// <summary>
/// Procedural deep-universe renderer for Audriva's dark-mode header.
///
/// Seam-free architecture (verified across Light &lt;-&gt; Dark transitions):
///   1. The background sky gradient is painted LIVE in shared band coordinates
///      (0, -sliceTop, fullWidth, bandHeight) ending on exact currentBackground,
///      making any horizontal seam at header/body or bandHeight mathematically impossible.
///   2. All stars, constellations, and deep-space wonders are cached ONCE per size/DPI
///      in a pure transparent straight-alpha (Format32bppArgb) bitmap masked to exact
///      alpha 0 before the bottom edge.
///   3. During Light &lt;-&gt; Dark crossfades, ColorMatrix.Matrix33 scales ONLY the straight
///      alpha channel (no premultiplied RGB darkening, no bilinear edge bleed).
///   4. When hidden in the system tray, ReleaseCache() frees the cached bitmap to keep
///      RAM minimal for gamers.
/// </summary>
internal static class ConstellationHeaderRenderer
{
    /// <summary>Exact top color of the dark-mode universe sky (shared with the DWM title bar).</summary>
    public static readonly Color SkyTopColor = Color.FromArgb(0x05, 0x07, 0x0C);

    /// <summary>Fraction of the window client height covered by the fading universe layer.</summary>
    public const float SkyHeightFraction = 0.55f;

    // Dark-mode gradient anchor stops matching exact Audriva dark surface (#1E1E1E) at 1.0f.
    private static readonly float[] SkyPositions = [0.0f, 0.24f, 0.52f, 0.78f, 1.0f];
    private static readonly Color SkyStop1 = Color.FromArgb(0x0A, 0x0D, 0x15);
    private static readonly Color SkyStop2 = Color.FromArgb(0x11, 0x14, 0x1B);
    private static readonly Color SkyStop3 = Color.FromArgb(0x1A, 0x1B, 0x1E);

    // Subtle realistic star-temperature palette (no neon/purple/cartoon tones).
    private static readonly Color PrimaryStarColor = Color.FromArgb(0xE4, 0xEA, 0xF5);    // 0: crisp white
    private static readonly Color MidStarColor = Color.FromArgb(0xCB, 0xD5, 0xE1);        // 1: cool silver
    private static readonly Color SecondaryColor = Color.FromArgb(0x94, 0xA3, 0xB8);      // 2: slate dust
    private static readonly Color IceBlueStarColor = Color.FromArgb(0xB8, 0xD4, 0xF5);    // 3: O/B blue-white
    private static readonly Color WarmIvoryStarColor = Color.FromArgb(0xF2, 0xE6, 0xCE);  // 4: G/K ivory
    private static readonly Color DustyAmberStarColor = Color.FromArgb(0xDF, 0xBC, 0x99); // 5: faint M-type amber

    private readonly record struct Star(float U, float V, float DiameterPx, float Alpha, byte Tone, bool SoftHalo = false);
    private readonly record struct Link(int A, int B, float StrokePx, float Alpha);
    private readonly record struct Constellation(string Name, Star[] Stars, Link[] Links);

    // Three widely-spaced constellations (V scaled to 0.55 band so they sit cleanly in open upper sky).
    private static readonly Constellation[] Constellations =
    [
        // 1. Far-left anchor: tilted W-shape (Cassiopeia-inspired)
        new("Cass",
            [
                new(0.058f, 0.115f, 1.8f, 0.62f, 0),
                new(0.095f, 0.066f, 2.1f, 0.72f, 3, true),
                new(0.132f, 0.128f, 2.2f, 0.76f, 0, true),
                new(0.168f, 0.078f, 1.9f, 0.64f, 4),
                new(0.198f, 0.122f, 1.6f, 0.54f, 1),
            ],
            [
                new(0, 1, 0.72f, 0.21f),
                new(1, 2, 0.74f, 0.23f),
                new(2, 3, 0.72f, 0.21f),
                new(3, 4, 0.68f, 0.18f),
            ]),

        // 2. Upper-center: compact cross (Cygnus-inspired)
        new("Cygnus",
            [
                new(0.452f, 0.059f, 2.2f, 0.74f, 0, true),
                new(0.446f, 0.138f, 2.0f, 0.68f, 4, true),
                new(0.438f, 0.222f, 1.7f, 0.54f, 3),
                new(0.402f, 0.121f, 1.6f, 0.50f, 1),
                new(0.494f, 0.150f, 1.6f, 0.52f, 1),
            ],
            [
                new(0, 1, 0.74f, 0.22f),
                new(1, 2, 0.70f, 0.19f),
                new(3, 1, 0.66f, 0.18f),
                new(1, 4, 0.66f, 0.18f),
            ]),

        // 3. Far-right: slender arrow (Sagitta-inspired)
        new("Sagitta",
            [
                new(0.805f, 0.281f, 1.5f, 0.48f, 1),
                new(0.838f, 0.254f, 1.8f, 0.60f, 0),
                new(0.878f, 0.224f, 2.1f, 0.70f, 4, true),
                new(0.916f, 0.204f, 1.6f, 0.50f, 2),
                new(0.826f, 0.309f, 1.4f, 0.42f, 2),
            ],
            [
                new(0, 1, 0.66f, 0.18f),
                new(1, 2, 0.72f, 0.21f),
                new(2, 3, 0.66f, 0.18f),
                new(1, 4, 0.62f, 0.15f),
            ]),
    ];

    // Tight Pleiades-like ice-blue micro star cluster in open upper-left-center sky.
    private static readonly Star[] MicroCluster =
    [
        new(0.285f, 0.154f, 1.6f, 0.68f, 3, true),
        new(0.293f, 0.142f, 1.3f, 0.54f, 3),
        new(0.299f, 0.162f, 1.4f, 0.58f, 0),
        new(0.277f, 0.167f, 1.2f, 0.46f, 3),
        new(0.290f, 0.175f, 1.0f, 0.38f, 1),
        new(0.306f, 0.150f, 1.0f, 0.40f, 3),
        new(0.273f, 0.146f, 0.9f, 0.32f, 2),
    ];

    // Very faint cosmic-web filament nodes across the 55% sky band.
    private static readonly PointF[] WebNodes =
    [
        new(0.06f, 0.15f), new(0.20f, 0.26f), new(0.34f, 0.10f),
        new(0.47f, 0.31f), new(0.57f, 0.12f), new(0.70f, 0.23f),
        new(0.84f, 0.16f), new(0.93f, 0.34f), new(0.11f, 0.44f),
        new(0.86f, 0.48f), new(0.02f, 0.68f), new(0.98f, 0.66f),
    ];

    private static readonly (int A, int B)[] WebEdges =
    [
        (0, 1), (1, 2), (1, 3), (1, 8), (2, 4), (3, 4),
        (3, 5), (4, 5), (5, 6), (5, 7), (7, 9), (5, 9),
        (8, 10), (9, 11),
    ];

    // Rich deterministic deep-field starfield (420 stars, zero flicker on resize).
    private static readonly Star[] DeepFieldStars = GenerateDeepFieldStars(count: 420, seed: 20261224);

    // Pure transparent straight-alpha cache of celestials only (never contains opaque sky).
    private static Bitmap? _cachedCelestials;
    // Fast pre-composited opaque dark sky+celestials bitmap for steady dark mode (zero gradient/alpha work per frame).
    private static Bitmap? _cachedCompositedDark;
    private static int _cachedW;
    private static int _cachedH;
    private static float _cachedDpi;
    private static RectangleF _cachedToggle;
    private static RectangleF _cachedTitle;

    private static Star[] GenerateDeepFieldStars(int count, int seed)
    {
        var rng = new Random(seed);
        var stars = new Star[count];
        for (int i = 0; i < count; i++)
        {
            float u = (float)(0.004 + (rng.NextDouble() * 0.992));
            float vRaw = (float)rng.NextDouble();
            float v = 0.015f + (MathF.Pow(vRaw, 1.18f) * 0.90f);

            if (i % 4 == 0)
            {
                float bandU = (float)(0.008 + (rng.NextDouble() * 0.984));
                float bandCenterV = 0.36f - (0.22f * bandU);
                float spread = (float)((rng.NextDouble() - 0.5) * 0.25);
                u = bandU;
                v = Math.Clamp(bandCenterV + spread, 0.015f, 0.85f);
            }

            double roll = rng.NextDouble();
            float diameter;
            float alpha;
            byte tone;
            bool halo = false;

            if (roll < 0.72)
            {
                diameter = 0.65f + (float)(rng.NextDouble() * 0.45);
                alpha = 0.14f + (float)(rng.NextDouble() * 0.24);
                double tRoll = rng.NextDouble();
                tone = tRoll < 0.65 ? (byte)2 : (tRoll < 0.90 ? (byte)1 : (byte)5);
            }
            else if (roll < 0.935)
            {
                diameter = 1.08f + (float)(rng.NextDouble() * 0.54);
                alpha = 0.34f + (float)(rng.NextDouble() * 0.28);
                double tRoll = rng.NextDouble();
                tone = tRoll < 0.42 ? (byte)1 : (tRoll < 0.70 ? (byte)3 : (tRoll < 0.88 ? (byte)0 : (byte)4));
            }
            else
            {
                diameter = 1.58f + (float)(rng.NextDouble() * 0.62);
                alpha = 0.58f + (float)(rng.NextDouble() * 0.24);
                double tRoll = rng.NextDouble();
                tone = tRoll < 0.42 ? (byte)0 : (tRoll < 0.72 ? (byte)3 : (tRoll < 0.90 ? (byte)4 : (byte)5));
                halo = true;
            }

            stars[i] = new Star(u, v, diameter, alpha, tone, halo);
        }
        return stars;
    }

    public static void DrawSlice(
        Graphics target,
        int sliceTop,
        Rectangle clipRect,
        int fullWidth,
        int bandHeight,
        float dpiScale,
        Color currentBackground,
        float universeOpacity,
        RectangleF toggleBounds,
        RectangleF titleBounds)
    {
        if (clipRect.Width <= 0 || clipRect.Height <= 0)
            return;

        universeOpacity = Math.Clamp(universeOpacity, 0f, 1f);

        // 1. Always paint the exact solid currentBackground as base (light mode & area below sky).
        using (var bg = new SolidBrush(currentBackground))
            target.FillRectangle(bg, clipRect);

        if (universeOpacity <= 0.002f || fullWidth <= 2 || bandHeight <= 2)
            return;

        int srcY = sliceTop + clipRect.Y;
        if (srcY >= bandHeight)
            return;

        int copyH = Math.Min(bandHeight - srcY, clipRect.Height);
        if (copyH <= 0)
            return;

        var bandClip = new Rectangle(clipRect.X, clipRect.Y, clipRect.Width, copyH);

        // Fast path for steady dark mode: ONE hardware-friendly unscaled blit of the
        // pre-composited opaque sky+celestials bitmap (eliminates live gradient & alpha CPU spikes).
        if (universeOpacity >= 0.998f && currentBackground == Color.FromArgb(30, 30, 30))
        {
            EnsureCache(fullWidth, bandHeight, dpiScale, toggleBounds, titleBounds);
            if (_cachedCompositedDark is not null)
            {
                var prevI = target.InterpolationMode;
                var prevO = target.PixelOffsetMode;
                target.InterpolationMode = InterpolationMode.NearestNeighbor;
                target.PixelOffsetMode = PixelOffsetMode.Default;
                target.DrawImage(
                    _cachedCompositedDark,
                    new Rectangle(clipRect.X, clipRect.Y, clipRect.Width, copyH),
                    clipRect.X, srcY, clipRect.Width, copyH,
                    GraphicsUnit.Pixel);
                target.InterpolationMode = prevI;
                target.PixelOffsetMode = prevO;
                return;
            }
        }

        // 2. Transition path: paint the continuous sky gradient LIVE in shared coordinate space (0..-sliceTop..bandHeight).
        //    Every slice ends smoothly on exact currentBackground, making a seam mathematically impossible.
        var clipState = target.Save();
        target.SetClip(bandClip, CombineMode.Intersect);
        DrawLiveSkyGradient(target, sliceTop, fullWidth, bandHeight, currentBackground, universeOpacity);
        target.Restore(clipState);

        // 3. Composite the cached straight-alpha celestial layer cleanly on top.
        EnsureCache(fullWidth, bandHeight, dpiScale, toggleBounds, titleBounds);
        if (_cachedCelestials is null)
            return;

        var prevInterp = target.InterpolationMode;
        var prevOffset = target.PixelOffsetMode;
        target.InterpolationMode = InterpolationMode.NearestNeighbor;
        target.PixelOffsetMode = PixelOffsetMode.Default;

        var dstRect = new Rectangle(clipRect.X, clipRect.Y, clipRect.Width, copyH);
        using (var attrs = new ImageAttributes())
        {
            attrs.SetWrapMode(WrapMode.TileFlipXY);
            if (universeOpacity < 0.998f)
            {
                // Format32bppArgb is straight alpha, so Matrix33 scales ONLY alpha — no RGB darkening.
                var matrix = new ColorMatrix { Matrix33 = universeOpacity };
                attrs.SetColorMatrix(matrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
            }

            target.DrawImage(
                _cachedCelestials,
                dstRect,
                clipRect.X, srcY, clipRect.Width, copyH,
                GraphicsUnit.Pixel,
                attrs);
        }

        target.InterpolationMode = prevInterp;
        target.PixelOffsetMode = prevOffset;
    }

    private static void DrawLiveSkyGradient(
        Graphics g,
        int sliceTop,
        int fullWidth,
        int bandHeight,
        Color currentBackground,
        float universeOpacity)
    {
        // Interpolate the sky gradient stops from SystemColors.Control (light mode)
        // to the deep-universe stops (dark mode). At every opacity u in [0..1]:
        //   - c4 == Blend(light, darkSurface, u) == currentBackground (zero seam!)
        //   - c3 -> c4 delta shrinks smoothly to zero (zero mid-transition horizontal cliff!)
        Color lightBase = SystemColors.Control;
        Color c0 = BlendColor(lightBase, SkyTopColor, universeOpacity);
        Color c1 = BlendColor(lightBase, SkyStop1, universeOpacity);
        Color c2 = BlendColor(lightBase, SkyStop2, universeOpacity);
        Color c3 = BlendColor(lightBase, SkyStop3, universeOpacity);
        Color c4 = currentBackground;

        float yTop = -sliceTop;
        float yBottom = bandHeight - sliceTop;

        using var skyBrush = new LinearGradientBrush(
            new PointF(0f, yTop),
            new PointF(0f, yBottom),
            c0,
            c4)
        {
            WrapMode = WrapMode.TileFlipXY,
            InterpolationColors = new ColorBlend
            {
                Positions = SkyPositions,
                Colors = [c0, c1, c2, c3, c4]
            }
        };

        g.FillRectangle(skyBrush, 0, Math.Max(0, (int)Math.Floor(yTop)), fullWidth, (int)Math.Ceiling(yBottom));
    }

    private static Color BlendColor(Color from, Color to, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return Color.FromArgb(
            255,
            (int)Math.Round(from.R + ((to.R - from.R) * t)),
            (int)Math.Round(from.G + ((to.G - from.G) * t)),
            (int)Math.Round(from.B + ((to.B - from.B) * t)));
    }

    private static void EnsureCache(
        int width,
        int height,
        float dpiScale,
        RectangleF toggleBounds,
        RectangleF titleBounds)
    {
        if (_cachedCelestials is not null &&
            _cachedW == width &&
            _cachedH == height &&
            Math.Abs(_cachedDpi - dpiScale) < 0.001f &&
            _cachedToggle == toggleBounds &&
            _cachedTitle == titleBounds)
        {
            return;
        }

        _cachedCelestials?.Dispose();
        _cachedCompositedDark?.Dispose();
        _cachedCelestials = BuildCelestialsBitmap(width, height, dpiScale, toggleBounds, titleBounds);
        _cachedCompositedDark = BuildCompositedDarkBitmap(width, height, _cachedCelestials);
        _cachedW = width;
        _cachedH = height;
        _cachedDpi = dpiScale;
        _cachedToggle = toggleBounds;
        _cachedTitle = titleBounds;
    }

    private static Bitmap BuildCompositedDarkBitmap(int width, int height, Bitmap celestials)
    {
        var bmp = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bmp);
        Color darkBase = Color.FromArgb(30, 30, 30);
        DrawLiveSkyGradient(g, sliceTop: 0, width, height, darkBase, universeOpacity: 1f);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.DrawImageUnscaled(celestials, 0, 0);
        return bmp;
    }

    public static void ReleaseCache()
    {
        _cachedCelestials?.Dispose();
        _cachedCelestials = null;
        _cachedCompositedDark?.Dispose();
        _cachedCompositedDark = null;
        _cachedW = 0;
        _cachedH = 0;
    }

    private static Bitmap BuildCelestialsBitmap(
        int width,
        int height,
        float dpiScale,
        RectangleF toggleBounds,
        RectangleF titleBounds)
    {
        // Render on premultiplied canvas for crisp GDI+ antialiasing & PathGradientBrushes.
        using var work = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
        using (var cg = Graphics.FromImage(work))
        {
            cg.Clear(Color.Transparent);
            cg.SmoothingMode = SmoothingMode.AntiAlias;
            cg.PixelOffsetMode = PixelOffsetMode.HighQuality;

            DrawCosmicWeb(cg, width, height, dpiScale);
            DrawNarrowbandDustClouds(cg, width, height);

            DrawGravitationalWaveEcho(cg, width * 0.365f, height * 0.118f, dpiScale);
            DrawBlackHoleShadow(cg, width * 0.365f, height * 0.118f, dpiScale);
            DrawBokGlobuleDarkCloud(cg, width * 0.165f, height * 0.258f, dpiScale);
            DrawHoagRingGalaxy(cg, width * 0.048f, height * 0.300f, dpiScale);
            DrawBinaryPair(cg, width * 0.232f, height * 0.252f, dpiScale);
            DrawClusterDustGlow(cg, width * 0.289f, height * 0.158f, dpiScale);
            DrawSupernovaRemnantArc(cg, width * 0.352f, height * 0.262f, dpiScale);
            DrawDistantGalaxyCluster(cg, width * 0.520f, height * 0.258f, dpiScale);
            DrawEinsteinRing(cg, width * 0.585f, height * 0.134f, dpiScale);
            DrawGlobularCluster(cg, width * 0.655f, height * 0.180f, dpiScale);
            DrawPlanetaryNebulaPuff(cg, width * 0.678f, height * 0.325f, dpiScale);
            DrawSpiralGalaxy(cg, width * 0.728f, height * 0.108f, dpiScale);
            DrawEdgeOnNeedleGalaxy(cg, width * 0.822f, height * 0.096f, dpiScale);
            DrawPulsar(cg, width * 0.918f, height * 0.318f, dpiScale);
            DrawDistantGalaxyCluster(cg, width * 0.955f, height * 0.102f, dpiScale);
            DrawDistantGalaxyCluster(cg, width * 0.017f, height * 0.545f, dpiScale);
            DrawDistantGalaxyCluster(cg, width * 0.983f, height * 0.530f, dpiScale);
            DrawDistantGalaxyCluster(cg, width * 0.020f, height * 0.720f, dpiScale);
            DrawDistantGalaxyCluster(cg, width * 0.980f, height * 0.705f, dpiScale);

            DrawStarSet(cg, DeepFieldStars, width, height, dpiScale);
            DrawStarSet(cg, MicroCluster, width, height, dpiScale);
            DrawConstellations(cg, width, height, dpiScale);
        }

        // Convert masked premultiplied pixels to straight-alpha Format32bppArgb so
        // ColorMatrix.Matrix33 fades ONLY alpha with zero RGB/seam distortion.
        return ApplyMaskToStraightArgb(work, width, height, dpiScale, toggleBounds, titleBounds);
    }

    private static Bitmap ApplyMaskToStraightArgb(
        Bitmap premulSource,
        int width,
        int height,
        float dpiScale,
        RectangleF toggleBounds,
        RectangleF titleBounds)
    {
        var rect = new Rectangle(0, 0, width, height);
        var output = new Bitmap(width, height, PixelFormat.Format32bppArgb);

        var srcData = premulSource.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        var dstData = output.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            int srcStride = srcData.Stride;
            int dstStride = dstData.Stride;
            byte[] src = new byte[Math.Abs(srcStride) * height];
            byte[] dst = new byte[Math.Abs(dstStride) * height];
            Marshal.Copy(srcData.Scan0, src, 0, src.Length);

            float toggleCx = toggleBounds.Left + (toggleBounds.Width * 0.5f);
            float toggleCy = toggleBounds.Top + (toggleBounds.Height * 0.5f);
            float toggleInner = 18f * dpiScale;
            float toggleOuter = 48f * dpiScale;

            float titlePadX = 20f * dpiScale;
            float titlePadY = 10f * dpiScale;
            float titleCx = titleBounds.Left + (titleBounds.Width * 0.5f);
            float titleCy = titleBounds.Top + (titleBounds.Height * 0.5f);
            float titleRx = Math.Max(1f, (titleBounds.Width * 0.5f) + titlePadX);
            float titleRy = Math.Max(1f, (titleBounds.Height * 0.5f) + titlePadY);

            float subLeft = 18f * dpiScale;
            float subRight = Math.Min(width - (20f * dpiScale), 435f * dpiScale);
            float subTop = 76f * dpiScale;
            float subBottom = 104f * dpiScale;
            float subFeather = 10f * dpiScale;

            float invW = width > 1 ? 1f / (width - 1) : 1f;
            float invH = height > 1 ? 1f / (height - 1) : 1f;

            float[] hMask = new float[width];
            for (int x = 0; x < width; x++)
            {
                float u = x * invW;
                float left = SmoothStep(0.0f, 0.06f, u);
                float right = 1f - SmoothStep(0.94f, 1.0f, u);
                hMask[x] = (0.68f + (0.32f * left)) * (0.66f + (0.34f * right));
            }

            float[] vMask = new float[height];
            for (int y = 0; y < height; y++)
            {
                float v = y * invH;
                vMask[y] = 1f - SmoothStep(0.38f, 0.96f, v);
            }

            for (int y = 0; y < height; y++)
            {
                float vy = vMask[y];
                if (vy <= 0.0005f)
                    continue;

                int srcRow = y * srcStride;
                int dstRow = y * dstStride;
                float dyToggle = y - toggleCy;
                float dyTitle = (y - titleCy) / titleRy;

                for (int x = 0; x < width; x++)
                {
                    int sIdx = srcRow + (x * 4);
                    byte a = src[sIdx + 3];
                    if (a == 0)
                        continue;

                    float mask = vy * hMask[x];

                    float dxToggle = x - toggleCx;
                    float distToggle = MathF.Sqrt((dxToggle * dxToggle) + (dyToggle * dyToggle));
                    if (distToggle < toggleOuter)
                    {
                        float t = SmoothStep(toggleInner, toggleOuter, distToggle);
                        mask *= 0.10f + (0.90f * t);
                    }

                    float dxTitle = (x - titleCx) / titleRx;
                    float distTitle = MathF.Sqrt((dxTitle * dxTitle) + (dyTitle * dyTitle));
                    if (distTitle < 1.30f)
                    {
                        float t = SmoothStep(0.50f, 1.30f, distTitle);
                        mask *= 0.36f + (0.64f * t);
                    }

                    if (y >= subTop - subFeather && y <= subBottom + subFeather &&
                        x >= subLeft - subFeather && x <= subRight + subFeather)
                    {
                        float sy = Math.Min(
                            SmoothStep(subTop - subFeather, subTop, y),
                            1f - SmoothStep(subBottom, subBottom + subFeather, y));
                        float sx = Math.Min(
                            SmoothStep(subLeft - subFeather, subLeft, x),
                            1f - SmoothStep(subRight, subRight + subFeather, x));
                        mask *= 1f - (0.62f * sy * sx);
                    }

                    int outA = (int)Math.Round(a * mask);
                    if (outA <= 0)
                        continue;

                    // Un-premultiply source RGB using original alpha a so ColorMatrix scales only alpha.
                    float invA = 255f / a;
                    int dIdx = dstRow + (x * 4);
                    dst[dIdx] = (byte)Math.Clamp((int)Math.Round(src[sIdx] * invA), 0, 255);
                    dst[dIdx + 1] = (byte)Math.Clamp((int)Math.Round(src[sIdx + 1] * invA), 0, 255);
                    dst[dIdx + 2] = (byte)Math.Clamp((int)Math.Round(src[sIdx + 2] * invA), 0, 255);
                    dst[dIdx + 3] = (byte)Math.Clamp(outA, 0, 255);
                }
            }

            Marshal.Copy(dst, 0, dstData.Scan0, dst.Length);
        }
        finally
        {
            premulSource.UnlockBits(srcData);
            output.UnlockBits(dstData);
        }

        return output;
    }

    private static void DrawCosmicWeb(Graphics g, int width, int height, float dpiScale)
    {
        using var widePen = new Pen(Color.FromArgb(4, 0x3B, 0x56, 0x86), Math.Max(2.2f, 7f * dpiScale))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        using var corePen = new Pen(Color.FromArgb(6, 0x62, 0x84, 0xB8), Math.Max(0.8f, 1.4f * dpiScale))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };

        foreach (var (aIdx, bIdx) in WebEdges)
        {
            var a = WebNodes[aIdx];
            var b = WebNodes[bIdx];
            float x1 = a.X * width;
            float y1 = a.Y * height;
            float x2 = b.X * width;
            float y2 = b.Y * height;
            float mx = ((x1 + x2) * 0.5f) + ((y2 - y1) * 0.12f);
            float my = ((y1 + y2) * 0.5f) - ((x2 - x1) * 0.08f);
            g.DrawBezier(widePen, x1, y1, mx, my, mx, my, x2, y2);
            g.DrawBezier(corePen, x1, y1, mx, my, mx, my, x2, y2);
        }
    }

    private static void DrawNarrowbandDustClouds(Graphics g, int width, int height)
    {
        DrawDustCloud(g, width * 0.42f, height * 0.22f, width * 0.36f, height * 0.38f,
            Color.FromArgb(24, 0x1B, 0x43, 0x58));
        DrawDustCloud(g, width * 0.70f, height * 0.16f, width * 0.28f, height * 0.32f,
            Color.FromArgb(20, 0x24, 0x3A, 0x5E));
        DrawDustCloud(g, width * 0.22f, height * 0.28f, width * 0.22f, height * 0.28f,
            Color.FromArgb(14, 0x4A, 0x30, 0x2A));
        DrawDustCloud(g, width * 0.58f, height * 0.40f, width * 0.24f, height * 0.24f,
            Color.FromArgb(14, 0x1C, 0x38, 0x4B));
        DrawDustCloud(g, width * 0.86f, height * 0.34f, width * 0.20f, height * 0.24f,
            Color.FromArgb(13, 0x3E, 0x2F, 0x38));
    }

    private static void DrawGravitationalWaveEcho(Graphics g, float cx, float cy, float dpiScale)
    {
        for (int i = 1; i <= 3; i++)
        {
            float r = (10f + (i * 9.5f)) * dpiScale;
            int a = Math.Max(4, 18 - (i * 5));
            using var pen = new Pen(Color.FromArgb(a, 0x9B, 0xB8, 0xE0), Math.Max(0.5f, 0.65f * dpiScale));
            g.DrawEllipse(pen, cx - (r * 1.15f), cy - (r * 0.72f), r * 2.3f, r * 1.44f);
        }
    }

    private static void DrawBlackHoleShadow(Graphics g, float cx, float cy, float dpiScale)
    {
        var state = g.Save();
        g.TranslateTransform(cx, cy);
        g.RotateTransform(-16f);

        float diskRx = 11.5f * dpiScale;
        float diskRy = 2.6f * dpiScale;
        DrawDustCloud(g, 0, 0, diskRx * 1.2f, 6.2f * dpiScale, Color.FromArgb(26, 0xC8, 0x96, 0x62));

        float phR = 4.6f * dpiScale;
        using (var topArc = new Pen(Color.FromArgb(78, 0xE8, 0xC6, 0x96), Math.Max(0.65f, 1.0f * dpiScale))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        })
            g.DrawArc(topArc, -phR, -phR * 0.96f, phR * 2f, phR * 1.92f, 195f, 150f);

        using (var streakBrush = new LinearGradientBrush(
                   new PointF(-diskRx, 0), new PointF(diskRx, 0),
                   Color.FromArgb(0, 0xDF, 0xB8, 0x86), Color.FromArgb(0, 0xDF, 0xB8, 0x86)))
        {
            streakBrush.InterpolationColors = new ColorBlend
            {
                Positions = [0f, 0.28f, 0.50f, 0.72f, 1f],
                Colors =
                [
                    Color.FromArgb(0, 0xB8, 0x8A, 0x5E),
                    Color.FromArgb(110, 0xF0, 0xD2, 0xA4),
                    Color.FromArgb(85, 0xE4, 0xBC, 0x88),
                    Color.FromArgb(62, 0xC8, 0x98, 0x68),
                    Color.FromArgb(0, 0xB8, 0x8A, 0x5E)
                ]
            };
            using var diskPen = new Pen(streakBrush, Math.Max(0.85f, 1.45f * dpiScale))
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            g.DrawArc(diskPen, -diskRx, -diskRy, diskRx * 2f, diskRy * 2f, 0f, 180f);
        }

        float ehR = 3.7f * dpiScale;
        using (var shadow = new SolidBrush(Color.FromArgb(245, 0x03, 0x04, 0x07)))
            g.FillEllipse(shadow, -ehR, -ehR, ehR * 2f, ehR * 2f);

        using (var rim = new Pen(Color.FromArgb(95, 0xE8, 0xCE, 0xA6), Math.Max(0.55f, 0.65f * dpiScale)))
            g.DrawEllipse(rim, -ehR, -ehR, ehR * 2f, ehR * 2f);

        g.Restore(state);
    }

    private static void DrawBokGlobuleDarkCloud(Graphics g, float cx, float cy, float dpiScale)
    {
        var state = g.Save();
        g.TranslateTransform(cx, cy);
        g.RotateTransform(28f);

        DrawDustCloud(g, 0, 0, 14f * dpiScale, 5.5f * dpiScale, Color.FromArgb(20, 0x4E, 0x38, 0x2F));
        DrawDustCloud(g, -2f * dpiScale, 0, 8.5f * dpiScale, 3.2f * dpiScale, Color.FromArgb(140, 0x06, 0x08, 0x0D));
        DrawDustCloud(g, 4.5f * dpiScale, 1.0f * dpiScale, 5.5f * dpiScale, 2.4f * dpiScale, Color.FromArgb(115, 0x06, 0x08, 0x0D));

        g.Restore(state);
    }

    private static void DrawHoagRingGalaxy(Graphics g, float cx, float cy, float dpiScale)
    {
        var state = g.Save();
        g.TranslateTransform(cx, cy);
        g.RotateTransform(-14f);

        float rx = 8.2f * dpiScale;
        float ry = 5.6f * dpiScale;
        using (var ringPen = new Pen(Color.FromArgb(52, 0x9C, 0xC4, 0xF2), Math.Max(0.8f, 1.3f * dpiScale)))
            g.DrawEllipse(ringPen, -rx, -ry, rx * 2f, ry * 2f);

        DrawDustCloud(g, 0, 0, 3.6f * dpiScale, 2.6f * dpiScale, Color.FromArgb(88, 0xF2, 0xE2, 0xC4));
        float cr = 1.0f * dpiScale;
        using (var core = new SolidBrush(Color.FromArgb(145, 0xFF, 0xF4, 0xDE)))
            g.FillEllipse(core, -cr, -cr, cr * 2f, cr * 2f);

        g.Restore(state);
    }

    private static void DrawDustCloud(Graphics g, float cx, float cy, float rx, float ry, Color centerColor)
    {
        using var path = new GraphicsPath();
        path.AddEllipse(cx - rx, cy - ry, rx * 2f, ry * 2f);
        using var pgb = new PathGradientBrush(path)
        {
            CenterPoint = new PointF(cx, cy),
            CenterColor = centerColor,
            SurroundColors = [Color.FromArgb(0, centerColor.R, centerColor.G, centerColor.B)]
        };
        g.FillPath(pgb, path);
    }

    private static void DrawSpiralGalaxy(Graphics g, float cx, float cy, float dpiScale)
    {
        var state = g.Save();
        g.TranslateTransform(cx, cy);
        g.RotateTransform(-24f);

        float rx = 19f * dpiScale;
        float ry = 6.5f * dpiScale;
        DrawDustCloud(g, 0, 0, rx * 1.15f, ry * 1.3f, Color.FromArgb(30, 0xA8, 0xBE, 0xE2));

        var armRng = new Random(7741);
        for (int arm = 0; arm < 2; arm++)
        {
            double baseAngle = arm * Math.PI;
            for (int i = 0; i < 34; i++)
            {
                double t = i / 33.0;
                double angle = baseAngle + (t * 2.55);
                double rNorm = 0.14 + (t * 0.86);
                float sx = (float)((armRng.NextDouble() - 0.5) * 2.4 * dpiScale);
                float sy = (float)((armRng.NextDouble() - 0.5) * 1.2 * dpiScale);
                float px = (float)(Math.Cos(angle) * rNorm * rx) + sx;
                float py = (float)(Math.Sin(angle) * rNorm * ry) + sy;
                int a = (int)((1.0 - (t * 0.74)) * 72);
                float d = (float)((0.75 + (armRng.NextDouble() * 0.95)) * dpiScale);
                var tone = i % 3 == 0 ? IceBlueStarColor : PrimaryStarColor;
                using var b = new SolidBrush(Color.FromArgb(Math.Clamp(a, 0, 255), tone.R, tone.G, tone.B));
                g.FillEllipse(b, px - (d / 2f), py - (d / 2f), d, d);
            }
        }

        DrawDustCloud(g, 0, 0, 5.2f * dpiScale, 3.2f * dpiScale, Color.FromArgb(95, 0xF2, 0xE6, 0xCE));
        float cr = 1.3f * dpiScale;
        using (var core = new SolidBrush(Color.FromArgb(150, 0xFF, 0xF5, 0xE4)))
            g.FillEllipse(core, -cr, -cr, cr * 2f, cr * 2f);

        g.Restore(state);
    }

    private static void DrawEinsteinRing(Graphics g, float cx, float cy, float dpiScale)
    {
        float r = 7.8f * dpiScale;
        using var arcPen = new Pen(Color.FromArgb(72, 0x9F, 0xC8, 0xF8), Math.Max(0.65f, 0.85f * dpiScale))
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        g.DrawArc(arcPen, cx - r, cy - r, r * 2f, r * 2f, -36f, 102f);
        g.DrawArc(arcPen, cx - r, cy - r, r * 2f, r * 2f, 148f, 90f);

        DrawDustCloud(g, cx, cy, 3.8f * dpiScale, 3.8f * dpiScale, Color.FromArgb(58, 0xE8, 0xD7, 0xBE));
        float cr = 1.0f * dpiScale;
        using var core = new SolidBrush(Color.FromArgb(128, 0xF5, 0xE8, 0xD4));
        g.FillEllipse(core, cx - cr, cy - cr, cr * 2f, cr * 2f);
    }

    private static void DrawPlanetaryNebulaPuff(Graphics g, float cx, float cy, float dpiScale)
    {
        var state = g.Save();
        g.TranslateTransform(cx, cy);
        g.RotateTransform(18f);

        DrawDustCloud(g, 0, 0, 14f * dpiScale, 9.5f * dpiScale, Color.FromArgb(26, 0x4E, 0x8E, 0xA8));
        DrawDustCloud(g, -2.5f * dpiScale, -1.2f * dpiScale, 9.5f * dpiScale, 6.2f * dpiScale,
            Color.FromArgb(18, 0xC9, 0x8A, 0x6B));
        DrawDustCloud(g, 2.8f * dpiScale, 1.5f * dpiScale, 7.2f * dpiScale, 4.8f * dpiScale,
            Color.FromArgb(20, 0x6E, 0xB8, 0xCC));

        float wr = 0.85f * dpiScale;
        using var dwarf = new SolidBrush(Color.FromArgb(125, 0xDA, 0xEB, 0xFF));
        g.FillEllipse(dwarf, -wr, -wr, wr * 2f, wr * 2f);

        g.Restore(state);
    }

    private static void DrawPulsar(Graphics g, float cx, float cy, float dpiScale)
    {
        var state = g.Save();
        g.TranslateTransform(cx, cy);
        g.RotateTransform(-32f);

        float jetLen = 11f * dpiScale;
        foreach (var endY in (ReadOnlySpan<float>)[-jetLen, jetLen])
        {
            using var jetBrush = new LinearGradientBrush(
                new PointF(0, 0), new PointF(0, endY),
                Color.FromArgb(68, 0xA9, 0xD2, 0xFF), Color.FromArgb(0, 0xA9, 0xD2, 0xFF));
            using var jetPen = new Pen(jetBrush, Math.Max(0.55f, 0.78f * dpiScale));
            g.DrawLine(jetPen, 0, 0, 0, endY);
        }

        DrawDustCloud(g, 0, 0, 3.6f * dpiScale, 3.6f * dpiScale, Color.FromArgb(72, 0xB8, 0xDB, 0xFF));
        float cr = 0.9f * dpiScale;
        using (var core = new SolidBrush(Color.FromArgb(150, 0xEC, 0xF5, 0xFF)))
            g.FillEllipse(core, -cr, -cr, cr * 2f, cr * 2f);

        g.Restore(state);
    }

    private static void DrawEdgeOnNeedleGalaxy(Graphics g, float cx, float cy, float dpiScale)
    {
        var state = g.Save();
        g.TranslateTransform(cx, cy);
        g.RotateTransform(-19f);

        float len = 18f * dpiScale;
        using (var diskBrush = new LinearGradientBrush(
                   new PointF(-len, 0), new PointF(len, 0),
                   Color.FromArgb(0, 0xA8, 0xBE, 0xE2), Color.FromArgb(0, 0xA8, 0xBE, 0xE2)))
        {
            diskBrush.InterpolationColors = new ColorBlend
            {
                Positions = [0f, 0.35f, 0.5f, 0.65f, 1f],
                Colors =
                [
                    Color.FromArgb(0, 0x94, 0xA3, 0xB8),
                    Color.FromArgb(46, 0xC8, 0xD6, 0xEE),
                    Color.FromArgb(95, 0xF2, 0xE6, 0xCE),
                    Color.FromArgb(46, 0xC8, 0xD6, 0xEE),
                    Color.FromArgb(0, 0x94, 0xA3, 0xB8)
                ]
            };
            using var pen = new Pen(diskBrush, Math.Max(1.0f, 1.8f * dpiScale))
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round
            };
            g.DrawLine(pen, -len, 0, len, 0);
        }

        DrawDustCloud(g, 0, 0, 4.2f * dpiScale, 2.4f * dpiScale, Color.FromArgb(62, 0xF2, 0xE6, 0xCE));
        g.Restore(state);
    }

    private static void DrawBinaryPair(Graphics g, float cx, float cy, float dpiScale)
    {
        float sep = 3.2f * dpiScale;
        DrawDustCloud(g, cx - sep, cy, 4.5f * dpiScale, 4.5f * dpiScale, Color.FromArgb(42, 0xB8, 0xD4, 0xF5));
        DrawDustCloud(g, cx + sep, cy + (1.2f * dpiScale), 4.0f * dpiScale, 4.0f * dpiScale, Color.FromArgb(38, 0xE8, 0xBF, 0x90));

        float d1 = 2.0f * dpiScale;
        float d2 = 1.6f * dpiScale;
        using (var b1 = new SolidBrush(Color.FromArgb(195, IceBlueStarColor)))
            g.FillEllipse(b1, cx - sep - (d1 * 0.5f), cy - (d1 * 0.5f), d1, d1);
        using (var b2 = new SolidBrush(Color.FromArgb(180, DustyAmberStarColor)))
            g.FillEllipse(b2, cx + sep - (d2 * 0.5f), cy + (1.2f * dpiScale) - (d2 * 0.5f), d2, d2);
    }

    private static void DrawSupernovaRemnantArc(Graphics g, float cx, float cy, float dpiScale)
    {
        var state = g.Save();
        g.TranslateTransform(cx, cy);
        g.RotateTransform(24f);

        DrawDustCloud(g, 0, -6f * dpiScale, 18f * dpiScale, 6.5f * dpiScale, Color.FromArgb(18, 0x4E, 0x8E, 0xA8));

        var rng = new Random(9021);
        float rx = 20f * dpiScale;
        float ry = 11f * dpiScale;
        for (int i = 0; i < 46; i++)
        {
            double t = i / 45.0;
            float env = MathF.Sin((float)(t * Math.PI));
            double angle = (205.0 + (t * 112.0)) * Math.PI / 180.0;
            float jitterR = (float)((rng.NextDouble() - 0.5) * 2.2 * dpiScale);
            float px = (float)(Math.Cos(angle) * (rx + jitterR));
            float py = (float)(Math.Sin(angle) * (ry + jitterR));

            int tealA = Math.Clamp((int)(env * (26 + rng.Next(26))), 0, 255);
            float d = (float)((0.85 + (rng.NextDouble() * 1.15)) * dpiScale);
            using (var tb = new SolidBrush(Color.FromArgb(tealA, 0x62, 0xB0, 0xC6)))
                g.FillEllipse(tb, px - (d * 0.5f), py - (d * 0.5f), d, d);

            if (i % 2 == 0)
            {
                int rustA = Math.Clamp((int)(env * (18 + rng.Next(22))), 0, 255);
                float ox = (float)(Math.Cos(angle) * (rx + (2.4f * dpiScale) + jitterR));
                float oy = (float)(Math.Sin(angle) * (ry + (1.8f * dpiScale) + jitterR));
                float od = (float)((0.7 + (rng.NextDouble() * 0.85)) * dpiScale);
                using var rb = new SolidBrush(Color.FromArgb(rustA, 0xCC, 0x8E, 0x70));
                g.FillEllipse(rb, ox - (od * 0.5f), oy - (od * 0.5f), od, od);
            }
        }

        g.Restore(state);
    }

    private static void DrawGlobularCluster(Graphics g, float cx, float cy, float dpiScale)
    {
        DrawDustCloud(g, cx, cy, 8.5f * dpiScale, 8.5f * dpiScale, Color.FromArgb(34, 0xE6, 0xDE, 0xCF));
        DrawDustCloud(g, cx, cy, 3.8f * dpiScale, 3.8f * dpiScale, Color.FromArgb(62, 0xF5, 0xEC, 0xDC));

        var rng = new Random(4417);
        for (int i = 0; i < 38; i++)
        {
            double angle = rng.NextDouble() * Math.PI * 2.0;
            double r = Math.Pow(rng.NextDouble(), 1.9) * 8.2 * dpiScale;
            float px = cx + (float)(Math.Cos(angle) * r);
            float py = cy + (float)(Math.Sin(angle) * r);
            float falloff = Math.Clamp(1f - (float)(r / (9.0 * dpiScale)), 0.15f, 1f);
            int a = Math.Clamp((int)(falloff * (75 + rng.Next(85))), 0, 255);
            float d = (float)((0.65 + (rng.NextDouble() * 0.55)) * dpiScale);
            var tone = rng.NextDouble() < 0.55 ? WarmIvoryStarColor : PrimaryStarColor;
            using var b = new SolidBrush(Color.FromArgb(a, tone.R, tone.G, tone.B));
            g.FillEllipse(b, px - (d * 0.5f), py - (d * 0.5f), d, d);
        }
    }

    private static void DrawDistantGalaxyCluster(Graphics g, float cx, float cy, float dpiScale)
    {
        (float dx, float dy, float rx, float ry, float deg, int a)[] members =
        [
            (0f, 0f, 4.2f, 2.0f, -18f, 52),
            (6.8f, -3.4f, 3.0f, 1.5f, 32f, 38),
            (-5.4f, 4.0f, 2.6f, 1.3f, 10f, 34),
            (3.2f, 5.2f, 2.0f, 1.1f, -42f, 28),
        ];

        foreach (var (dx, dy, rx, ry, deg, a) in members)
        {
            var state = g.Save();
            g.TranslateTransform(cx + (dx * dpiScale), cy + (dy * dpiScale));
            g.RotateTransform(deg);
            DrawDustCloud(g, 0, 0, rx * dpiScale, ry * dpiScale, Color.FromArgb(a, 0xDC, 0xD2, 0xC4));
            g.Restore(state);
        }
    }

    private static void DrawClusterDustGlow(Graphics g, float cx, float cy, float dpiScale)
    {
        DrawDustCloud(g, cx, cy, 17f * dpiScale, 17f * dpiScale, Color.FromArgb(24, 0x9F, 0xC1, 0xF0));
    }

    private static void DrawConstellations(Graphics g, int width, int height, float dpiScale)
    {
        foreach (var c in Constellations)
        {
            foreach (var link in c.Links)
            {
                var a = c.Stars[link.A];
                var b = c.Stars[link.B];
                int alpha = Math.Clamp((int)Math.Round(link.Alpha * 255f), 0, 255);
                if (alpha < 2)
                    continue;

                using var pen = new Pen(Color.FromArgb(alpha, PrimaryStarColor.R, PrimaryStarColor.G, PrimaryStarColor.B),
                    Math.Max(0.55f, link.StrokePx * dpiScale))
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round
                };
                g.DrawLine(pen, a.U * width, a.V * height, b.U * width, b.V * height);
            }

            DrawStarSet(g, c.Stars, width, height, dpiScale);
        }
    }

    private static void DrawStarSet(Graphics g, Star[] stars, int width, int height, float dpiScale)
    {
        foreach (var star in stars)
        {
            var tone = ToneToColor(star.Tone);
            int alpha = Math.Clamp((int)Math.Round(star.Alpha * 255f), 0, 255);
            if (alpha < 2)
                continue;

            float diameter = Math.Max(0.8f, star.DiameterPx * dpiScale);
            float radius = diameter / 2f;
            float cx = star.U * width;
            float cy = star.V * height;

            if (star.SoftHalo)
            {
                float hr = radius * 3.0f;
                using var path = new GraphicsPath();
                path.AddEllipse(cx - hr, cy - hr, hr * 2f, hr * 2f);
                using var pgb = new PathGradientBrush(path)
                {
                    CenterPoint = new PointF(cx, cy),
                    CenterColor = Color.FromArgb(Math.Clamp((int)(alpha * 0.26f), 0, 255), tone.R, tone.G, tone.B),
                    SurroundColors = [Color.FromArgb(0, tone.R, tone.G, tone.B)]
                };
                g.FillPath(pgb, path);
            }

            using var brush = new SolidBrush(Color.FromArgb(alpha, tone.R, tone.G, tone.B));
            g.FillEllipse(brush, cx - radius, cy - radius, diameter, diameter);
        }
    }

    private static Color ToneToColor(byte tone) => tone switch
    {
        0 => PrimaryStarColor,
        1 => MidStarColor,
        3 => IceBlueStarColor,
        4 => WarmIvoryStarColor,
        5 => DustyAmberStarColor,
        _ => SecondaryColor
    };

    internal static float SmoothStep(float edge0, float edge1, float x)
    {
        if (edge1 <= edge0)
            return x >= edge1 ? 1f : 0f;
        float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - (2f * t));
    }
}
