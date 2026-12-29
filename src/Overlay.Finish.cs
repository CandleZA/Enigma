using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

sealed partial class Overlay
{
    // Cache the finish separately from the live roster so animation never regenerates grain.
    Bitmap? plate;
    static readonly PrivateFontCollection lettering = LoadStencil();

    static PrivateFontCollection LoadStencil()
    {
        var fonts = new PrivateFontCollection();
        using var stream = typeof(Overlay).Assembly.GetManifestResourceStream("SairaStencilOne-Regular.ttf")!;
        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        var memory = Marshal.AllocCoTaskMem(bytes.Length);
        Marshal.Copy(bytes, 0, memory, bytes.Length);
        // GDI+ needs this single embedded font buffer for the process lifetime.
        fonts.AddMemoryFont(memory, bytes.Length);
        return fonts;
    }

    static void Stencil(Graphics g, string text, RectangleF bounds, float size, Color color, bool centered = false)
    {
        using var font = new Font(lettering.Families[0], size, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(color);
        using var format = new StringFormat
        {
            Alignment = centered ? StringAlignment.Center : StringAlignment.Near,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter
        };
        var state = g.Save();
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.DrawString(text, font, brush, bounds, format);
        g.Restore(state);
    }

    // A fixed grain pattern keeps the paint still while the odds change.
    static readonly Lazy<Bitmap> gaugeWear = new(() =>
    {
        var film = new Bitmap(475, 22);
        var rng = new Random(73);
        for (int x = 0; x < film.Width; x++)
            for (int y = 0; y < film.Height; y++)
            {
                int edge = Math.Min(y, film.Height - 1 - y);
                int alpha = rng.Next(42);
                if (edge < 3 && rng.Next(4) == 0)
                    alpha += rng.Next(40, 135);
                film.SetPixel(x, y, Color.FromArgb(alpha, rng.Next(3) == 0 ? Color.Bisque : Color.Black));
            }
        using var g = Graphics.FromImage(film);
        using var score = new Pen(Color.FromArgb(93, 44, 37, 29));
        using var glint = new Pen(Color.FromArgb(85, 255, 244, 206));
        for (int i = 0; i < 100; i++)
        {
            int x = rng.Next(film.Width), y = rng.Next(22);
            g.DrawLine(i % 3 == 0 ? glint : score, x, y, x + rng.Next(1, 6), y - rng.Next(3));
        }
        return film;
    });

    static void DrawGauge(Graphics g, int start, int end, int cy, int marker)
    {
        int top = cy - 11, width = end - start;
        using var rim = new LinearGradientBrush(new Rectangle(start, top - 3, width, 28),
            Color.FromArgb(72, 63, 53), Color.FromArgb(152, 135, 108), 90f);
        g.FillRectangle(rim, start - 3, top - 3, width + 6, 28);
        g.FillRectangle(Brushes.Black, start - 2, top - 2, width + 4, 26);
        using var blue = new SolidBrush(Color.FromArgb(104, 190, 207));
        using var red = new SolidBrush(Color.FromArgb(223, 143, 113));
        g.FillRectangle(blue, start, top, marker - start, 22);
        g.FillRectangle(red, marker, top, end - marker, 22);
        g.DrawImageUnscaled(gaugeWear.Value, start, top);
        using var ticks = new Pen(Color.FromArgb(145, 32, 28, 24));
        for (int i = 1; i < 20; i++)
        {
            int x = start + (int)Math.Round(width * i / 20.0);
            int length = i % 5 == 0 ? 4 : 2;
            g.DrawLine(ticks, x, top, x, top + length - 1);
            g.DrawLine(ticks, x, top + 21, x, top + 22 - length);
        }
        if (marker > start && marker < end)
        {
            g.FillRectangle(Brushes.Black, marker - 1, top, 3, 22);
            using var brass = new SolidBrush(Gold);
            g.FillPolygon(brass, new Point[] { new(marker - 4, top - 2), new(marker + 4, top - 2), new(marker, top + 3) });
        }
    }
    void DrawPlate(Graphics g)
    {
        if (plate?.Size != ClientSize)
        {
            plate?.Dispose();
            plate = MakePlate(Width, Height, waiting: game == null);
        }
        g.DrawImageUnscaled(plate, 0, 0);
    }

    static Bitmap MakePlate(int w, int h, bool settingsPanel = false, bool waiting = false)
    {
        var surface = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var rand = new Random(327);
        var pixels = new int[w * h];
        int second = settingsPanel ? 176 : 79 + (h - 222) / 2;
        int resource = settingsPanel || waiting ? h : h - 121;
        static int Channel(double n) => Math.Clamp((int)n, 0, 255);
        for (int y = 0; y < h; y++)
        {
            bool blue = y >= 57 && y < 79;
            bool paint = !waiting && (blue || y >= second && y < second + 22);
            int chip = 0;
            for (int x = 0; x < w; x++)
            {
                int edge = Math.Min(Math.Min(x, w - 1 - x), Math.Min(y, h - 1 - y));
                double grain = (rand.NextDouble() + rand.NextDouble() - 1) * 12;
                double patina = Math.Sin(.051 * x + .038 * y) * 2 + Math.Cos(.024 * x - .07 * y) * 2;
                double tone = grain + patina;
                double r = 36, green = 35, b = 33;
                if (y >= resource && y < resource + 55)
                    tone += 5;
                if (y == resource || y == resource + 54)
                    tone += 43;
                if (paint)
                {
                    double k = .88 - .56 * x / w + grain * .005;
                    var c = blue ? Allies : Axis;
                    r += (c.R - r) * k;
                    green += (c.G - green) * k;
                    b += (c.B - b) * k;
                    if (rand.Next(40) == 0)
                        tone -= rand.Next(8, 38);
                }
                if (edge < 6)
                {
                    tone = grain * 2 + patina * 4;
                    int metal = edge switch
                    {
                        0 => 18,
                        1 => 118,
                        2 => 79,
                        3 => 63,
                        4 => 43,
                        _ => 12
                    };
                    r = metal + 10;
                    green = metal;
                    b = metal - 11;
                    if (rand.Next(32) == 0)
                        chip = rand.Next(2, 14);
                    if (y < 5 && edge > 0 && chip <= 0 && rand.Next(6) != 0)
                    {
                        r = 222;
                        green = 166;
                        b = 63;
                    }
                    chip--;
                }
                else if (edge < 13)
                    tone -= (13 - edge) * 1.4;
                pixels[y * w + x] = unchecked((int)0xff000000) | Channel(r + tone) << 16 | Channel(green + tone) << 8 | Channel(b + tone);
            }
        }
        var data = surface.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
        surface.UnlockBits(data);
        using var g = Graphics.FromImage(surface);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.SetClip(new Rectangle(6, 6, w - 12, h - 12));
        using var contour = new Pen(Color.FromArgb(22, 206, 189, 148), .7f);
        foreach (int origin in new[] { -90, 246, 540 })
            for (int i = 0; i < 9; i++)
            {
                var points = new List<PointF>();
                for (int y = -12; y < h + 20; y += 6)
                {
                    double t = y * .035 + origin;
                    points.Add(new PointF((float)(origin + 9 * i + 63 * Math.Sin(t * .41) + 12 * Math.Cos(t + i * .07) + 5 * Math.Sin(t * 2.3)), y));
                }
                g.DrawCurve(contour, points.ToArray());
            }
        using var scratch = new Pen(Color.FromArgb(46, 223, 204, 171), .7f);
        for (int i = 0; i < 320; i++)
        {
            int x = rand.Next(w), y = rand.Next(h);
            if (i < 240)
                y = rand.Next(2) == 0 ? rand.Next(18) : h - rand.Next(18);
            g.DrawLine(scratch, x, y, x + rand.Next(1, 9), y - rand.Next(5));
        }
        g.ResetClip();
        foreach (int x in new[] { 13, w - 14 })
            foreach (int y in new[] { 14, h - 14 })
            {
                g.FillEllipse(Brushes.Black, x - 6, y - 5, 12, 12);
                using var steel = new LinearGradientBrush(new Rectangle(x - 5, y - 5, 10, 10), Color.Wheat, Color.FromArgb(52, 49, 43), 65f);
                g.FillEllipse(steel, x - 5, y - 5, 10, 10);
                using var slot = new Pen(Color.FromArgb(32, 29, 24), 2);
                g.DrawLine(slot, x - 3, y - 2, x + 3, y + 2);
            }
        return surface;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            plate?.Dispose();
        base.Dispose(disposing);
    }
}


