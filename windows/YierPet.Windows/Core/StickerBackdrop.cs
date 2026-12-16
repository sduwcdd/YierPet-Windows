using System.Buffers;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace YierPet.Windows.Core;

internal static class StickerBackdrop
{
    // Palette rules apply only to reviewed built-ins. Work on one coalesced frame,
    // never on a whole atlas: adjacent cells can share an opaque edge.
    private delegate bool Matte(int r, int g, int b);
    private static Matte? Palette(string id, int frame) => id switch
    {
        "tn-0001" or "tn-0002" or "tn-0003" or "tn-0004" or "tn-0005" or "tn-0006"
            or "tn-0007" or "tn-0008" or "tn-0009" => (r,g,b) => r > 175 && g > 160 && b > 154,
        "tn-0010" => (r,g,b) => r > 200 && g > 182 && b > 125,
        "tn-0011" => (r,g,b) => r > 200 && g > 182 && b > 125 && g - b > 30,
        "wx-0009" => (r,g,b) => r > 124 && r - b is >= -10 and < 46 && Math.Abs(g-b) < 18,
        "wx-0012" or "wx-0351" => (r,g,b) => b > r + 10 && b > g + 12 && b < 160,
        "wx-0020" => (r,g,b) => b > r && b > g + 8 && g > 120,
        "wx-0023" or "wx-0113" or "wx-0142" or "wx-0296" or "wx-0317" or "wx-0447"
            => (r,g,b) => g > r + 6 || (g > 220 && b > 220 && r > 210),
        "wx-0031" => (r,g,b) => g > 63 && r - g < 45 && (b > r - 44 || g > b + 26),
        "wx-0034" => (r,g,b) => g > 82 || (r > 128 && g > 54),
        "wx-0077" => (r,g,b) => r > 68 && Math.Abs(g-r) < 16 && b - r is > -12 and < 40,
        "wx-0086" => (r,g,b) => g > 117 && (b > r + 5 || g > r || Math.Abs(r-b) < 26),
        "wx-0117" => (r,g,b) => (b > r + 15 && b > g + 12 && r < 120) || (r < 175 && Math.Abs(r-g) < 20 && b >= r),
        "wx-0141" when frame < 14 => (r,g,b) => r > 238 && b > 238 && g > 238,
        "wx-0141" when frame <= 18 => (r,g,b) => r is >= 96 and <= 152 && Math.Abs(r-g) < 6 && Math.Abs(g-b) < 5,
        "wx-0141" => (r,g,b) => r is >= 76 and <= 133 && Math.Abs(r-g) <= 17 && Math.Abs(g-b) <= 15,
        "wx-0170" => (r,g,b) => r > 158 && r - g > 67 && Math.Abs(g-b) < 26,
        "wx-0176" or "wx-0243" or "wx-0312" or "wx-0425" => (r,g,b) => r > 201 && g > 192 && b > 190,
        "wx-0216" => (r,g,b) => (r >= 128 && g > 120 && b > 96 && b <= r + 10) || r + g + b == 0,
        "wx-0244" or "wx-0433" => (r,g,b) => g > r + 12 && b > r + 8 && g > 175,
        "wx-0247" or "wx-0324" => (r,g,b) => g > r + 4 || (r > 140 && g > 124 && r - g < 41 && r > b + 15),
        "wx-0353" or "wx-0476" => (r,g,b) => r > 148 && g > 118 && r - g < 61 && g > b,
        "wx-0356" => (r,g,b) => (g > r && g > 162) || (r > 170 && g >= r - 12 && b < g - 2),
        "wx-0415" => (r,g,b) => b > r + 18 || (g > 167 && r > 195 && g > b + 38),
        "wx-0418" => (r,g,b) => (r > 186 && b > g + 4 && g > 155) || (g > 167 && r > 195 && g > b + 38),
        "wx-0419" or "wx-0428" => (r,g,b) => r > 158 && g > r + 12 && b > r + 16,
        "wx-0421" or "wx-0435" => (r,g,b) => r > 144 && g > r && g > b + 13 && b > 110,
        "wx-0423" => (r,g,b) => g > r + 25 && g > b + 10,
        _ => null
    };

    internal static bool AppliesTo(string id) => Palette(id, 0) != null;

    public static BitmapSource ForDisplay(string id, int frame, BitmapSource source)
    {
        var matte = Palette(id, frame);
        if (matte == null) return source;
        int w = source.PixelWidth, h = source.PixelHeight, count = w * h;
        var pool = ArrayPool<int>.Shared;
        int[] pixels = pool.Rent(count), queue = pool.Rent(count);
        try
        {
            new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0).CopyPixels(pixels, w * 4, 0);
            int end = 0;
            bool ship = id == "wx-0034", snow = id == "wx-0170", lion = id is "wx-0247" or "wx-0324";
            // The three-row border is white like the fur. Keep it out of the colour key.
            int borderStart = id == "tn-0011" ? count - 3 * w : count;
            void Visit(int i)
            {
                int p = pixels[i];
                if (p == 1) return;
                int r = p >> 16 & 255, g = p >> 8 & 255, b = p & 255;
                if ((p >>> 24) != 0 && i < borderStart && !matte(r,g,b) && !(snow && (i < w || i >= count - w))
                    && !(lion && i < count * 3 / 5 && r > 230 && g > 230 && b > 230)
                    && !(ship && i < count / 3)) return;
                if (ship && i > count * 4 / 5 && b > r + 24) return; // blue uniforms
                pixels[i] = 1; // transparent visited marker, including pre-existing transparent margins
                queue[end++] = i;
            }
            // Only remove pixels reachable from outside. In particular, white fur
            // behind an outline must survive even when the canvas is white too.
            bool openBottom = id is "wx-0243" or "wx-0425" or "wx-0034"
                or "tn-0002" or "tn-0004" or "tn-0005" or "tn-0006" or "tn-0008";
            if (ship) Visit(count - w / 2); // deck between the two uniforms
            for (int x = 0; x < w; x++)
            {
                Visit(x);
                if (!openBottom) Visit(count - w + x);
            }
            for (int y = 0; y < count; y += w) { Visit(y); Visit(y + w - 1); }
            for (int j = 0; j < end; j++)
            {
                int i = queue[j], x = i % w;
                if (x > 0) Visit(i - 1);
                if (x < w - 1) Visit(i + 1);
                if (i >= w) Visit(i - w);
                if (i < count - w) Visit(i + w);
            }
            if (end == 0 || end == count) return source;
            for (int j = 0; j < end; j++) pixels[queue[j]] = 0;
            var result = BitmapSource.Create(w, h, source.DpiX, source.DpiY, PixelFormats.Bgra32, null, pixels, w * 4);
            result.Freeze();
            return result;
        }
        finally { pool.Return(queue); pool.Return(pixels); }
    }
}
