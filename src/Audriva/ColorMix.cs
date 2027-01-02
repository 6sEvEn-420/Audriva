using System.Drawing;

namespace Audriva;

internal static class ColorMix
{
    internal static Color Blend(Color from, Color to, double amount)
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
}
