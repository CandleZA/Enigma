global using System;
global using System.Collections.Generic;
global using System.Linq;
global using System.IO;
global using System.Threading.Tasks;
global using System.Net.Http;
global using System.Drawing;
global using System.Windows.Forms;
using System.Runtime.InteropServices;


sealed partial class Overlay : Form
{
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint modifiers, Keys key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RectangleEdges rect);
    struct RectangleEdges
    {
        public int left, top, right, bottom;
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            // No activation, layered rendering, tool window, and click-through.
            p.ExStyle |= 0x08000000 | 0x80000 | 0x80 | 0x20;
            return p;
        }
    }

    static Icon CreateTrayBadge() => new Icon(typeof(Overlay).Assembly.GetManifestResourceStream("Enigma.ico")!, SystemInformation.SmallIconSize);
    static readonly Lazy<Icon> TrayBadge = new(CreateTrayBadge);
    readonly NotifyIcon tray = new() { Icon = TrayBadge.Value, Text = "Enigma | COH3", Visible = false };
    readonly Timer timer = new() { Interval = 750 };
    Match? game;
    Dictionary<int, Profile>? current;
    bool hidden, busy, preview;
    DateTime next;
    LogSource? source;
    bool checking;
    int session;
    string status = "";
    Overlay(bool testing = false)
    {
        this.testing = testing;
        tray.Visible = !testing;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = Gunmetal;
        Opacity = .98;
        StartPosition = FormStartPosition.Manual;
        var menu = tray.ContextMenuStrip = new ContextMenuStrip();
        if (!testing)
            preferences = Preferences.Load(Preferences.Location);
        toggleItem.Text = "Show / hide    " + preferences.Label;
        toggleItem.Click += (_, _) => Toggle();
        menu.Items.Add(toggleItem);
        menu.Items.Add("Settings...", null, (_, _) => OpenSettings());
        menu.Items.Add("Preview last roster", null, (_, _) => { preview = true; hidden = false; if (game != null && source?.Launch == null) _ = Maps.Refresh(); RefreshView(); });
        menu.Items.Add("Return to automatic", null, (_, _) => { preview = false; hidden = !preferences.AutoShow || game?.Phase != MatchPhase.Loading; RefreshView(); });
        menu.Items.Add("Exit", null, (_, _) => Application.Exit());
        tray.DoubleClick += (_, _) => Toggle();
        roll.Tick += (_, _) => AdvanceRoll(Environment.TickCount64);
        timer.Tick += (_, _) => Tick();
        timer.Start();
    }

    void Toggle()
    {
        hidden = !hidden;
        if (hidden)
            preview = false;
        RefreshView();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x312 && m.WParam == 8)
            Toggle();
        base.WndProc(ref m);
    }

    void ApplyMatch(Match? found)
    {
        bool changed = found?.Key != game?.Key;
        if (changed)
        {
            current = null;
            status = "";
            next = default;
        }
        if (changed || found?.Phase != game?.Phase)
        {
            preview = false;
            hidden = !preferences.AutoShow || found?.Phase != MatchPhase.Loading;
        }
        game = found;
    }

    async void Tick()
    {
        if (checking)
            return;
        checking = true;
        var previous = source;
        var config = preferences;
        try
        {
            var result = await Task.Run(() =>
            {
                var start = LogSource.GameStart();
                var paths = config.LogOverride is { } manual ? new[] { manual } :
                    LogSource.Candidates(previous?.FileName ?? config.LastLog);
                var log = LogSource.Find(paths, start, previous, DateTime.UtcNow);
                return (start, log, match: log != previous ? log?.Read() : null);
            });
            if (IsDisposed || config != preferences)
                return;
            settings?.UpdateDetection(result.start, result.log, config.LogOverride);
            if (result.log != previous)
            {
                source = result.log;
                if (previous?.FileName != source?.FileName || previous?.Launch != source?.Launch)
                {
                    session++;
                    ApplyMatch(null);
                    status = "";
                }
                if (source != null && config.LastLog != source.FileName)
                {
                    preferences = config with
                    {
                        LastLog = source.FileName
                    };
                    try
                    {
                        preferences.Save(Preferences.Location);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
                }
                var found = result.match;
                if (result.start != null && found is { Phase: not MatchPhase.Finished } && found.Key != game?.Key)
                    _ = Maps.Refresh();
                ApplyMatch(found);
            }
            if ((result.start != null || preview) && game != null && !busy && DateTime.UtcNow >= next && (preview || game.Phase != MatchPhase.Finished))
                _ = UpdateRatings(game);
        }
        catch (System.ComponentModel.Win32Exception) { status = "Game detection unavailable"; }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { status = "Log inaccessible"; }
        finally { checking = false; }
        tray.Text = source == null ? "Enigma | Waiting for log - see Settings" : status.Length == 0 ? "Enigma | COH3" : "Enigma | " + status;
        RefreshView();
    }

    async Task UpdateRatings(Match snapshot)
    {
        var requestSession = session;
        busy = true;
        status = "Contacting Relic...";
        try
        {
            var result = await Ratings.Fetch(snapshot);
            if (session != requestSession || game?.Key != snapshot.Key)
                return;
            current = result;
            status = "";
            next = DateTime.MaxValue;
        }
        catch (Exception)
        {
            if (session != requestSession || game?.Key != snapshot.Key)
                return;
            status = "Relic unavailable - retrying";
            next = DateTime.UtcNow.AddSeconds(15);
        }
        finally
        {
            busy = false;
        }
    }

    bool bound, warned;
    readonly bool testing;
    void BindShortcut(bool enable)
    {
        if (testing || enable == bound)
            return;
        if (!enable)
        {
            UnregisterHotKey(Handle, 8);
            bound = false;
            return;
        }
        bound = RegisterHotKey(Handle, 8, preferences.Modifiers, preferences.Key);
        if (!bound && !warned)
        {
            warned = true;
            tray.ShowBalloonTip(4000, "Enigma", preferences.Label + " is in use. Use the tray menu.", ToolTipIcon.Warning);
        }
    }

    void RefreshView()
    {
        if (settings != null)
            return;
        var h = GetForegroundWindow();
        var area = Screen.FromHandle(h).WorkingArea;
        if (!preview)
        {
            if (game == null || game.Phase == MatchPhase.Finished)
            {
                BindShortcut(false);
                Dismiss();
                return;
            }
            GetWindowThreadProcessId(h, out var pid);
            try
            {
                using var proc = System.Diagnostics.Process.GetProcessById(pid);
                if (proc.ProcessName != "RelicCoH3" || !GetWindowRect(h, out var r))
                {
                    BindShortcut(false);
                    Dismiss();
                    return;
                }
                area = Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom);
            }
            catch (ArgumentException) { BindShortcut(false); Dismiss(); return; }
            catch (System.ComponentModel.Win32Exception) { BindShortcut(false); Dismiss(); return; }
        }
        BindShortcut(true);
        if (hidden)
        {
            Animate(false);
            return;
        }
        var width = 645;
        var height = game == null ? 104 : 222 + game.Players.Length * 31;

        target = new Rectangle(area.Left + (area.Width - width) / 2, area.Top + 18, width, height);
        Animate(true);
        Invalidate();
    }
}


