sealed partial class Overlay
{
    static readonly Color Gunmetal = Color.FromArgb(36, 36, 36), Panel = Color.FromArgb(49, 49, 49),
        Primary = Color.FromArgb(245, 241, 230), Muted = Color.FromArgb(218, 211, 196),
        Allies = Color.FromArgb(114, 224, 255), Axis = Color.FromArgb(255, 161, 130),
        Gold = Color.FromArgb(255, 211, 114), HighIncome = Color.FromArgb(111, 231, 175);
    // Country images from FlagCDN, packed locally so rendering never needs a network request.
    static readonly System.IO.Compression.ZipArchive flags = new(typeof(Overlay).Assembly.GetManifestResourceStream("flags.zip")!);
    static readonly Dictionary<string, Bitmap> images = new();
    static void DrawFlag(Graphics g, string? code, int x, int y)
    {
        code = code?.ToLowerInvariant();
        if (code == "uk")
            code = "gb";
        if (code is not { Length: 2 } || flags.GetEntry(code + ".png") is not { } entry)
        {
            g.DrawRectangle(Pens.SlateGray, x, y, 21, 12);
            return;
        }
        if (!images.TryGetValue(code, out var flag))
        {
            using var stream = entry.Open();
            using var original = new Bitmap(stream);
            images[code] = flag = new Bitmap(original);
        }
        g.DrawImage(flag, x, y, 22, 13);
    }

    static readonly Dictionary<string, Bitmap> icons = LoadIcons();
    static Dictionary<string, Bitmap> LoadIcons()
    {
        var result = new Dictionary<string, Bitmap>();
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Enigma", "Artwork", "icons.zip");
        if (!File.Exists(path))
            return result;
        try
        {
            using var zip = System.IO.Compression.ZipFile.OpenRead(path);
            foreach (var entry in zip.Entries.Where(e => e.Length is > 0 and < 1000000).Take(10))
            {
                using var stream = entry.Open();
                using var image = new Bitmap(stream);
                result.TryAdd(Path.GetFileNameWithoutExtension(entry.Name), new Bitmap(image));
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException) { }
        return result;
    }

    static void DrawBadge(Graphics g, string key, int x, int y, int size)
    {
        if (icons.TryGetValue(key, out var icon))
        {
            g.DrawImage(icon, x, y, size, size);
            return;
        }
        var (label, color) = key switch
        {
            "american" => ("US", Gold),
            "british" => ("UK", Allies),
            "german" => ("W", Primary),
            "dak" => ("D", Axis),
            "fuel" => ("F", HighIncome),
            "munition" => ("M", Axis),
            _ => ("MP", Gold)
        };
        using var outline = new Pen(color, 1.5f);
        g.DrawEllipse(outline, x + 1, y + 1, size - 2, size - 2);
        using var font = new Font("Segoe UI", size == 22 ? 10 : 15, FontStyle.Bold, GraphicsUnit.Pixel);
        TextRenderer.DrawText(g, label, font, new Rectangle(x, y, size, size), color,
            TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
    static void DrawFaction(Graphics g, string army, int x, int y)
    {
        string icon = army switch
        {
            "americans" => "american",
            "british_africa" => "british",
            "afrika_korps" => "dak",
            _ => "german"
        };
        DrawBadge(g, icon, x, y, 22);
    }

    static double? WinChance(int?[] blue, int?[] orange)
    {
        if (blue.Length == 0 || blue.Length != orange.Length || blue.Any(v => v == null) || orange.Any(v => v == null))
            return null;
        return 100 / (1 + Math.Pow(10, (orange.Average()!.Value - blue.Average()!.Value) / 400));
    }

    void DrawOdds(Graphics g, int y, Font bold, Font small)
    {
        if (game == null)
            return;
        int?[] Team(int t) => game.Players.Where(p => p.Team == t)
            .Select(p => current?.GetValueOrDefault(p.Id)?.Stats[game.Size - 1]?.rating).ToArray();
        var blueRatings = Team(game.LeftTeam);
        var orangeRatings = Team(1 - game.LeftTeam);
        var chance = WinChance(blueRatings, orangeRatings);
        void Center(string label, int x, int top, int width, Font font, Color color) =>
            TextRenderer.DrawText(g, label, font, new Rectangle(x, top, width, 22), color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        const int start = 85;
        int end = Width - start, cy = y + 34;
        void Average(int?[] ratings, int x, Color tint)
        {
            string value = ratings.All(v => v.HasValue) ? ratings.Average()!.Value.ToString("0") : "-";
            Center("AVG ELO", x, y + 2, start, small, tint);
            Center(value, x, cy - 13, start, bold, tint);
        }
        Average(blueRatings, 0, Allies);
        Average(orangeRatings, end, Axis);
        Stencil(g, "ESTIMATED WIN CHANCE", new RectangleF(start, y, end - start, 21), 14, Muted, true);
        if (chance == null)
        {
            Center(game.Players.Any(p => p.Cpu) ? "Not available for AI matches" : current == null ? "Waiting for ratings..." : "Unavailable - incomplete ratings", 0, y + 25, Width, small, Muted);
            return;
        }
        double left = Math.Round(chance.Value, 1);
        int marker = start + (int)Math.Round((end - start) * chance.Value / 100);
        DrawGauge(g, start, end, cy, marker);
        // Keep both labels legible even when one side is narrower than its text.
        void Percent(double value, int x, int width, bool first)
        {
            if (width >= 66)
                Center($"{value:F1}%", x, cy - 11, width, bold, Color.FromArgb(19, 22, 23));
            else
            {
                int labelX = first ? start : end - 66;
                using var badge = new SolidBrush(Gunmetal);
                g.FillRectangle(badge, labelX + 2, cy - 9, 62, 18);
                Center($"{value:F1}%", labelX, cy - 11, 66, small, first ? Allies : Axis);
            }
        }
        Percent(left, start, marker - start, true);
        Percent(100 - left, marker, end - marker, false);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        using var normal = new Font("Segoe UI", 14, FontStyle.Regular, GraphicsUnit.Pixel);
        using var bold = new Font("Segoe UI", 14, FontStyle.Bold, GraphicsUnit.Pixel);
        using var small = new Font("Bahnschrift", 13, FontStyle.Bold, GraphicsUnit.Pixel);
        void T(string text, int x, int y, int w, Color? color = null, Font? font = null) =>
            TextRenderer.DrawText(g, text, font ?? normal, new Rectangle(x, y, w, 21), color ?? Primary,
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        DrawPlate(g);
        TextRenderer.DrawText(g, preferences.Label + "   Show / hide", small, new Rectangle(Width - 260, 9, 232, 21), Muted,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        if (game == null)
        {
            T("Waiting for a match", 12, 45, 290);
            return;
        }
        int n = game.Size;
        Stencil(g, Maps.Name(game), new RectangleF(26, 6, Width - 285, 28), 20, Primary);
        int active = 245;
        T("PLAYER", 12, 34, 120, Muted, small);
        T("ELO", active, 34, 80, Muted, small);
        T("BEST / MODE", 330, 34, 116, Muted, small);
        {
            T("WIN %", 470, 34, 70, Muted, small);
            T("GAMES", 565, 34, 70, Muted, small);
        }
        int y = 57;
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;

        for (int side = 0; side < 2; side++)
        {
            int id = side == 0 ? game.LeftTeam : 1 - game.LeftTeam;
            var players = game.Players.Where(p => p.Team == id).ToArray();
            var tint = side == 0 ? Allies : Axis;
            var ratings = players.Select(p => current?.GetValueOrDefault(p.Id)?.Stats[n - 1]?.rating).ToArray();
            bool complete = ratings.All(v => v.HasValue);
            string total = complete ? ratings.Sum().GetValueOrDefault().ToString() : "-";
            string title = game.StandardSides ? (side == 0 ? "ALLIES" : "AXIS") : $"TEAM {id + 1}";
            var ink = Color.FromArgb(19, 22, 23);
            Stencil(g, title, new RectangleF(15, y, 65, 22), 15, ink);
            Stencil(g, "/    TOTAL ELO", new RectangleF(80, y, 140, 22), 15, ink);
            Stencil(g, total, new RectangleF(191, y, 85, 22), 15, ink);
            y += 22;
            foreach (var p in players)
            {
                var profile = current?.GetValueOrDefault(p.Id);
                var a = profile?.Stats ?? new Stat?[4];
                var s = a[n - 1];
                int b = Ratings.Best(a);
                DrawFaction(g, p.Army, 14, y);
                if (p.Cpu)
                    T("AI", 46, y, 28, Muted, small);
                else if (preferences.ShowFlags)
                    DrawFlag(g, profile?.Country, 46, y + 4);
                int nameX = p.Cpu || preferences.ShowFlags ? 75 : 46;
                T(p.Name, nameX, y, active - nameX - 4);
                T(s?.rating.ToString() ?? "-", active, y, 60, null, bold);
                T(b < 0 ? "-" : $"{a[b]!.rating}  {b + 1}v{b + 1}", 330, y, 116, b >= 0 ? Gold : Muted, bold);
                {
                    T(s == null ? "-" : $"{100.0 * s.wins / s.Games:F0}%", 470, y, 60);
                    T(s?.Games.ToString() ?? "-", 565, y, 65);
                }
                y += 31;
            }
        }
        {
            string[] resources = ["fuel", "munition", "manpower"];
            string[] names = ["Fuel", "Munitions", "Manpower"];
            for (int i = 0; i < 3; i++)
            {
                var (value, level) = Maps.Income(game, resources[i]);
                int x = 14 + 210 * i;
                DrawBadge(g, resources[i], x, y + 6, 43);
                T(names[i], x + 48, y + 5, 90, Primary, bold);
                T(value, x + 126, y + 5, 78, Primary, bold);
                var color = level.Contains("HIGH") ? HighIncome : level.Contains("LOW") ? Axis : Muted;
                T(level, x + 48, y + 25, 145, color, small);
            }
            y += 55;
            DrawOdds(g, y, bold, small);
            y += 61;
        }

        PaintRoll(g);
    }
}







