sealed partial class Overlay
{
    [STAThread]
    static void Main()
    {
        foreach (var key in new[] { "american", "british", "dak", "german", "fuel", "munition", "manpower" })
            if (!icons.ContainsKey(key))
                throw new Exception($"Missing embedded icon: {key}");

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        var fixture = @"GAME -- Scenario: data:scenarios\multiplayer\test_2p
GAME -- Human Player: 0 A B 100 0 americans
GAME -- Human Player: 1 C 101 1 germans
";
        var directory = Directory.CreateTempSubdirectory("EnigmaLogs");
        try
        {
            var old = Path.Combine(directory.FullName, "warnings.log");
            var fresh = Path.Combine(directory.CreateSubdirectory("OneDrive").FullName, "warnings.log");
            var launch = DateTime.UtcNow.AddMinutes(-1);
            File.WriteAllText(old, fixture);
            File.SetLastWriteTimeUtc(old, launch.AddHours(-1));
            if (LogSource.Find([old], launch, null, DateTime.UtcNow) != null)
                throw new Exception("Stale log accepted after game launch");
            File.WriteAllText(fresh, fixture);
            var active = LogSource.Find([old, fresh], launch, null, DateTime.UtcNow);
            if (active?.FileName != fresh || active.Read()?.Players.Length != 2)
                throw new Exception("Active log detection");
            var later = DateTime.UtcNow.AddMinutes(1);
            File.SetLastWriteTimeUtc(old, later);
            if (LogSource.Find([fresh, old], launch, active, later)?.FileName != old ||
                LogSource.Find([fresh], launch, active, later)?.FileName != fresh)
                throw new Exception("Stale fallback or manual selection");
            File.Delete(fresh);
            if (LogSource.Find([fresh, old], launch, active, later)?.FileName != old)
                throw new Exception("Missing remembered log");
        }
        finally { directory.Delete(true); }
        if (Environment.GetCommandLineArgs().Contains("--installed"))
        {
            var log = LogSource.Find(LogSource.Candidates(null), LogSource.GameStart(), null, DateTime.UtcNow);
            Console.WriteLine(log == null ? "No local game log" : "Local warnings.log detected");
        }
        if (WinChance([1000], [1000]) != 50 || WinChance([1000, null], [1000, 1200]) != null ||
           Math.Abs(WinChance([1300, 1500], [1000, 1000])!.Value - 90.90909) > .001 ||
           Math.Abs(WinChance([1000], [1400])!.Value - 9.09091) > .001)
            throw new InvalidDataException("Win chance check failed");
        var reversed = fixture.Replace("0 americans", "1 americans").Replace("1 germans", "0 germans");
        if (Match.Read(reversed)?.LeftTeam != 1 || Match.Read(fixture)?.LeftTeam != 0)
            throw new InvalidDataException("Faction orientation check failed");
        var live = fixture + "GAME -- Starting mission: test\n";
        if (Match.Read(fixture)?.Phase != MatchPhase.Loading || Match.Read(live)?.Phase != MatchPhase.Playing ||
           Match.Read(live + "GameWorld::SetGameOver")?.Phase != MatchPhase.Finished ||
           Ratings.Best([new(1, 1, 1800, 10, 5), null, null, new(1, 4, 1000, 4, 6)]) != 0)
            throw new InvalidDataException("Phase or best Elo check failed");
        var aiFixture = fixture.Replace("Human Player: 1 C 101", "AI Player: 1 CPU - Standard -1");
        if (Match.Read(aiFixture)?.Players.Count(p => p.Cpu) != 1 || Match.Read(aiFixture + live)?.Players.Any(p => p.Cpu) != false)
            throw new Exception("Skirmish detection failed");
        var m = Match.Read(fixture.Replace("test_2p", "mountain_ruins_8p_mkii"))!;
        var sample = MapInfo.Parse("status = 0, team = 0, status = 0, team = 1, ebp_name = \"territory_fuel_point_low\" ebp_name = \"territory_munitions_point_medium\" ebp_name = \"territory_strategic_point\"");
        if (sample is not { Fuel: 4, Ammo: 10, Manpower: 8 } || Maps.Income(m, "fuel").value != "-")
            throw new Exception("Resource parsing");
        if (Environment.GetCommandLineArgs().Contains("--installed"))
        {
            string archive = ScenarioArchive.Locate() ?? throw new Exception("COH3 not found");
            Maps.Refresh().GetAwaiter().GetResult();
            var maps = ScenarioArchive.Read(archive);
            Console.WriteLine($"{maps.Count} maps read from {archive}");
            foreach (string key in new[] { "mountain_ruins_8p_mkii", "castello_8p", "red_ball_express_8p", "primosole_6p", "foggia_airfield_winter_6p" })
                Console.WriteLine($"{key}: {maps[key]}");
        }
        var stats = m.Players.ToDictionary(p => p.Id, p => new Profile("za", [new Stat(1, 1, p.Team == 0 ? 1444 : 1367, 10, 5), null, null, null]));
        using var test = new Overlay(testing: true) { game = m, current = stats, preview = true };
        test.timer.Stop();
        test.game = null;
        test.hidden = false;
        test.RefreshView();
        test.AdvanceRoll(test.lastFrame + 500);
        if (test.ClientSize != new Size(645, 104))
            throw new Exception("Waiting layout");
        using (var waiting = new Bitmap(test.Width, test.Height))
        {
            test.DrawToBitmap(waiting, test.ClientRectangle);
            if (Environment.GetCommandLineArgs().Contains("--preview"))
                waiting.Save("Waiting.png");
        }
        test.Dismiss();
        test.ApplyMatch(Match.Read(fixture));
        if (test.hidden)
            throw new Exception("Loading hidden");
        test.ApplyMatch(Match.Read(live));
        if (!test.hidden)
            throw new Exception("Live not hidden");
        test.Toggle();
        test.ApplyMatch(Match.Read(live));
        if (test.hidden)
            throw new Exception("Toggle lost");
        test.ApplyMatch(Match.Read(live + "GameWorld::SetGameOver"));
        if (!test.hidden)
            throw new Exception("Match end visible");
        test.ApplyMatch(Match.Read(fixture));
        if (test.hidden)
            throw new Exception("Next loading hidden");
        test.game = m;
        test.current = stats;
        test.preview = true;
        test.RefreshView();
        test.AdvanceRoll(test.lastFrame + 220);
        if (test.Bounds != test.target || test.revealed <= 0 || test.revealed >= test.Height || test.Region == null)
            throw new Exception("Roll midpoint");
        test.AdvanceRoll(test.lastFrame + 450);
        if (test.Bounds != test.target || test.Region != null || test.roll.Enabled)
            throw new Exception("Roll finish");
        using var bitmap = new Bitmap(test.Width, test.Height);
        test.DrawToBitmap(bitmap, test.ClientRectangle);
        if (Environment.GetCommandLineArgs().Contains("--preview"))
        {
            bitmap.Save("Elo-bar.png");
            string[] callsigns = ["Candle", "Kestrel", "Rook", "Copper", "Atlas", "Raven", "High Voltage", "Falcon"];
            string[] countries = ["za", "gb", "us", "de", "fr", "it", "ca", "pl"];
            int[] elo = [1599, 1481, 1361, 1335, 1363, 1490, 1428, 1187];
            var roster = callsigns.Select((name, i) => new Player(name, i + 1, i / 4,
                new[] { "british_africa", "americans", "germans", "afrika_korps" }[i / 2])).ToArray();
            test.game = m with
            {
                Players = roster
            };
            test.current = roster.ToDictionary(p => p.Id, p => new Profile(countries[p.Id - 1],
                [null, null, new Stat(1, 1, 1400 + p.Id * 8, 50, 42), new Stat(1, 1, elo[p.Id - 1], 106 + p.Id * 3, 98 + p.Id)]));
            test.RefreshView();
            using var full = new Bitmap(test.Width, test.Height);
            test.DrawToBitmap(full, test.ClientRectangle);
            full.Save("Battleworn.png");
            foreach (var player in roster)
                test.current[player.Id].Stats[3] = new Stat(1, 1, player.Team == 0 ? 900 : 1800, 10, 5);
            test.DrawToBitmap(full, test.ClientRectangle);
            full.Save("Gauge-extreme.png");
        }
        test.Animate(false);
        test.AdvanceRoll(test.lastFrame + 450);
        if (test.Visible || test.roll.Enabled)
            throw new Exception("Roll dismissal");
        if (test.tray.Icon?.Width != SystemInformation.SmallIconSize.Width)
            throw new Exception("Tray badge size");
        var temp = Path.GetTempFileName();
        try
        {
            var custom = new Preferences(false, Keys.Control | Keys.Shift | Keys.E, false, @"C:\Custom\warnings.log", @"D:\Backup\warnings.log");
            custom.Save(temp);
            if (Preferences.Load(temp) != custom || !custom.Valid || custom.Modifiers != 0x4006 ||
                new Preferences(Shortcut: Keys.A).Valid || new Preferences(Shortcut: Keys.F12).Valid)
                throw new Exception("Settings validation failed");
            File.WriteAllText(temp, "bad");
            if (Preferences.Load(temp) != new Preferences())
                throw new Exception("Default settings");
            test.preferences = custom;
            test.ApplyMatch(Match.Read(aiFixture));
            if (!test.hidden)
                throw new Exception("Auto-show disabled");
        }
        finally { File.Delete(temp); }
        using var dialog = new SettingsDialog(new Preferences(), _ => null);
        dialog.UpdateDetection(DateTime.UtcNow, new LogSource(@"C:\Games\Company of Heroes 3\warnings.log", DateTime.UtcNow, 100, DateTime.UtcNow), null);
        dialog.Show();
        var switches = dialog.Controls.OfType<CheckBox>().ToArray();
        foreach (var box in switches)
        {
            box.Focus();
            box.Checked = !box.Checked;
            box.Refresh();
            using var row = new Bitmap(box.Width, box.Height);
            using (var graphics = Graphics.FromImage(row))
                graphics.Clear(Color.Magenta);
            box.DrawToBitmap(row, box.ClientRectangle);
            if (row.GetPixel(5, 5).GetBrightness() is < 0.05f or > 0.35f)
                throw new Exception("Switch background not restored");
            box.Checked = !box.Checked;
        }
        dialog.Controls.OfType<Button>().First().Focus();
        dialog.Refresh();
        using var shot = new Bitmap(dialog.Width, dialog.Height);
        dialog.DrawToBitmap(shot, new Rectangle(Point.Empty, dialog.Size));
        dialog.Hide();
        if (Environment.GetCommandLineArgs().Contains("--preview"))
            shot.Save("Settings-preview.png");
        test.tray.Dispose();
        TrayBadge.Value.Dispose();
        Console.WriteLine("Enigma checks passed.");
    }
}






