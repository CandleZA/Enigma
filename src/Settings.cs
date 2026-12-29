using System.Text.Json;

record Preferences(bool ShowFlags = true, Keys Shortcut = Keys.F8, bool AutoShow = true, string? LogOverride = null, string? LastLog = null)
{
    public static readonly string Location = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Enigma", "settings.json");
    public Keys Key => Shortcut & Keys.KeyCode;
    public uint Modifiers => 0x4000u | (Shortcut.HasFlag(Keys.Control) ? 2u : 0) |
        (Shortcut.HasFlag(Keys.Alt) ? 1u : 0) | (Shortcut.HasFlag(Keys.Shift) ? 4u : 0);
    public string Label => new KeysConverter().ConvertToInvariantString(Shortcut) ?? Key.ToString();
    public bool Valid => (Shortcut & ~(Keys.KeyCode | Keys.Control | Keys.Alt | Keys.Shift)) == 0 &&
        (Key is >= Keys.F1 and <= Keys.F24 and not Keys.F12 ||
        (Shortcut & (Keys.Control | Keys.Alt)) != 0 && Key is >= Keys.A and <= Keys.Z or >= Keys.D0 and <= Keys.D9);

    public static Preferences Load(string path)
    {
        try
        {
            var result = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path));
            if (result is { Valid: true })
                return result;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { }
        return new();
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { IgnoreReadOnlyProperties = true }));
        File.Move(temp, path, true);
    }
}

sealed partial class Overlay
{
    Preferences preferences = new();
    readonly ToolStripMenuItem toggleItem = new();
    SettingsDialog? settings;

    void OpenSettings()
    {
        if (settings != null)
        {
            settings.Activate();
            return;
        }
        BindShortcut(false);
        Dismiss();
        settings = new SettingsDialog(preferences, SaveSettings);
        settings.FormClosed += (_, _) => { settings = null; RefreshView(); };
        settings.Show();
        settings.Activate();
    }

    string? SaveSettings(Preferences candidate)
    {
        if (!candidate.Valid)
            return "Choose a function key or a modified letter or number.";
        if (!RegisterHotKey(Handle, 9, candidate.Modifiers, candidate.Key))
            return "Shortcut unavailable. Please choose another.";
        UnregisterHotKey(Handle, 9);
        try
        {
            candidate = candidate with
            {
                LastLog = preferences.LastLog
            };
            candidate.Save(Preferences.Location);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "Could not write settings to your local profile.";
        }
        if (candidate.LogOverride != preferences.LogOverride)
        {
            session++;
            source = null;
            ApplyMatch(null);
        }
        preferences = candidate;
        toggleItem.Text = "Show / hide    " + preferences.Label;
        warned = false;
        return null;
    }

    sealed class SettingsDialog : Form
    {
        readonly Button shortcut = new();
        readonly Label message = new();
        readonly SettingSwitch flagsBox = new(), loadingBox = new();
        sealed class SettingSwitch : CheckBox
        {
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                // A flat checkbox can reuse a buffer without clearing it on focus or hover.
                // Restore this row from the same scaled plate as the dialog before drawing.
                g.Clear(Gunmetal);
                if (Parent is { BackgroundImage: { } plate } dialog)
                    g.DrawImage(plate, new Rectangle(-Left, -Top, dialog.ClientSize.Width, dialog.ClientSize.Height));
                int unit = Height / 4;
                var track = new Rectangle(Width - 5 * unit - 2, unit, 5 * unit, 2 * unit);
                using var fill = new SolidBrush(Checked ? Allies : Muted);
                g.FillRectangle(Brushes.Black, track);
                g.DrawRectangle(Checked ? Pens.LightSkyBlue : Pens.Gray, track);
                g.FillRectangle(fill, track.X + (Checked ? 3 * unit : 0) + 2, track.Y + 2, 2 * unit - 3, track.Height - 3);
                TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, track.Left - unit, Height), Primary,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                if (Focused && ShowFocusCues)
                    ControlPaint.DrawFocusRectangle(g, ClientRectangle, Primary, Gunmetal);
            }
        }

        readonly Label detection = new() { BackColor = Color.Transparent, ForeColor = Muted };
        readonly TextBox logPath = new() { ReadOnly = true, BackColor = Gunmetal, ForeColor = Primary, BorderStyle = BorderStyle.FixedSingle };
        string? manualPath;
        DateTime? launch;
        LogSource? detected;
        string? savedOverride;

        public void UpdateDetection(DateTime? start, LogSource? log, string? saved)
        {
            launch = start;
            detected = log;
            savedOverride = saved;
            DisplayDetection();
        }

        void DisplayDetection()
        {
            var pending = savedOverride != manualPath;
            var state = pending ? "Save to apply" : detected == null ? "Waiting for readable log" :
                launch == null ? "Log found" : "Log connected";
            detection.Text = (launch == null ? "Game not running" : "Game detected") + "  |  " +
                (manualPath == null ? "Auto" : "Manual") + "  |  " + state;
            var path = manualPath ?? (pending ? null : detected?.FileName) ?? "";
            if (logPath.Text != path)
                logPath.Text = path;
            logPath.PlaceholderText = pending ? "Will search on save" : "No current warnings.log found";
        }

        Keys selected;
        bool recording;

        public SettingsDialog(Preferences initial, Func<Preferences, string?> save)
        {
            Text = "Enigma settings";
            Icon = TrayBadge.Value;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(460, 568);
            DoubleBuffered = true;
            var finish = MakePlate(460, 568, settingsPanel: true);
            using (var g = Graphics.FromImage(finish))
            {
                Stencil(g, "ENIGMA", new RectangleF(23, 10, 155, 43), 28, Gold);
                Stencil(g, "OVERLAY SETTINGS", new RectangleF(274, 14, 172, 36), 16, Primary);
                Stencil(g, "DISPLAY", new RectangleF(23, 57, 200, 22), 15, Gunmetal);
                Stencil(g, "HOTKEY", new RectangleF(23, 176, 200, 22), 15, Gunmetal);
                using var stripe = new SolidBrush(Color.FromArgb(190, Gold));
                g.FillRectangle(stripe, 6, 310, 448, 22);
                Stencil(g, "GAME DETECTION", new RectangleF(23, 310, 260, 22), 15, Gunmetal);
                using var rule = new Pen(Color.FromArgb(85, Color.Wheat));
                foreach (int y in new[] { 127, 485 })
                    g.DrawLine(rule, 26, y, 433, y);
            }
            BackgroundImage = finish;
            BackgroundImageLayout = ImageLayout.Stretch;
            Disposed += (_, _) => finish.Dispose();
            BackColor = Gunmetal;
            ForeColor = Primary;
            Font = new Font("Segoe UI", 10);
            flagsBox.Text = "Show player country flags";
            flagsBox.SetBounds(26, 83, 408, 40);
            loadingBox.Text = "Show overlay during match loading";
            loadingBox.SetBounds(26, 132, 408, 40);
            foreach (var box in new[] { flagsBox, loadingBox })
            {
                box.BackColor = Gunmetal;
                box.Cursor = Cursors.Hand;
                box.CheckAlign = ContentAlignment.MiddleRight;
                box.FlatStyle = FlatStyle.Flat;
                box.UseVisualStyleBackColor = false;
                Controls.Add(box);
            }
            Controls.Add(new Label
            {
                Text = "Show / hide overlay",
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleLeft,
                Bounds = new Rectangle(23, 214, 191, 36)
            });
            void Style(Button button, string text, int x, int y, int width, bool primary = false)
            {
                button.Text = text;
                button.SetBounds(x, y, width, 36);
                button.FlatStyle = FlatStyle.Flat;
                button.BackColor = primary ? Gold : Panel;
                button.ForeColor = primary ? Gunmetal : Primary;
                button.FlatAppearance.BorderSize = 1;
                button.FlatAppearance.BorderColor = primary ? Gold : Color.FromArgb(126, 115, 95);
                button.Cursor = Cursors.Hand;
                Controls.Add(button);
            }
            Style(shortcut, "", 233, 214, 201);
            shortcut.ForeColor = Gold;
            shortcut.FlatAppearance.BorderColor = Gold;
            message.BackColor = Color.Transparent;
            message.SetBounds(23, 256, 414, 52);
            var notices = new LinkLabel
            {
                Text = "Unofficial overlay  |  Licence and artwork notices",
                Bounds = new Rectangle(23, 460, 414, 23),
                BackColor = Color.Transparent,
                LinkColor = Gold,
                ActiveLinkColor = Primary
            };
            notices.LinkClicked += (_, _) => MessageBox.Show(this,
                "Original Enigma code: MIT licence, copyright (c) 2026 CandleZA.\n\n" +
                "Game icons belong to their respective rights holders and are not MIT licensed. " +
                "Enigma is unofficial and provided without warranty.\n\n" +
                "See the notices folder in the download for full terms and privacy information.",
                "Enigma notices", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Controls.Add(notices);
            Controls.Add(message);
            savedOverride = initial.LogOverride;
            detection.SetBounds(23, 338, 420, 26);
            logPath.SetBounds(26, 366, 408, 26);
            logPath.AccessibleName = "Warnings log location";
            Controls.AddRange([detection, logPath]);
            var auto = new Button();
            var browse = new Button();
            Style(auto, "Auto-detect", 26, 406, 198);
            Style(browse, "Browse...", 234, 406, 200);
            auto.Click += (_, _) => { manualPath = null; DisplayDetection(); };
            browse.Click += (_, _) =>
            {
                using var picker = new OpenFileDialog
                {
                    Title = "Select the Company of Heroes 3 warnings.log",
                    Filter = "Company of Heroes 3 log|warnings.log",
                    CheckFileExists = true
                };
                if (picker.ShowDialog(this) != DialogResult.OK)
                    return;
                if (LogSource.Find([picker.FileName], null, null, DateTime.UtcNow) == null)
                {
                    detection.Text = "Choose a readable, non-empty warnings.log file.";
                    return;
                }
                manualPath = picker.FileName;
                DisplayDetection();
            };
            void SetValues(Preferences value)
            {
                flagsBox.Checked = value.ShowFlags;
                loadingBox.Checked = value.AutoShow;
                manualPath = value.LogOverride;
                DisplayDetection();
                selected = value.Shortcut;
                EndCapture();
            }
            SetValues(initial);
            shortcut.Click += (_, _) =>
            {
                recording = true;
                shortcut.Text = "Press a shortcut...";
                message.Text = "Use a function key (except F12), or Ctrl / Alt with a letter or number. Esc cancels.";
            };
            shortcut.LostFocus += (_, _) => { if (recording) EndCapture(); };
            var reset = new Button();
            var cancel = new Button();
            var apply = new Button();
            Style(reset, "Defaults", 26, 505, 100);
            Style(cancel, "Cancel", 222, 505, 100);
            Style(apply, "Save", 334, 505, 100, true);
            reset.Click += (_, _) => SetValues(new());
            cancel.DialogResult = DialogResult.Cancel;
            CancelButton = cancel;
            apply.Click += (_, _) =>
            {
                var error = save(new(flagsBox.Checked, selected, loadingBox.Checked, manualPath, initial.LastLog));
                if (error == null)
                    Close();
                else
                {
                    message.Text = error;
                    message.ForeColor = Axis;
                }
            };
        }

        void EndCapture()
        {
            recording = false;
            shortcut.Text = new Preferences(Shortcut: selected).Label;
            message.ForeColor = Muted;
            message.Text = "Click the key above to change it.\nAvoid shortcuts already used by the game.";
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (!recording)
                return base.ProcessCmdKey(ref msg, keyData);
            if (keyData == Keys.Escape)
            {
                EndCapture();
                return true;
            }
            if ((keyData & Keys.KeyCode) is Keys.ControlKey or Keys.ShiftKey or Keys.Menu)
                return true;
            if (new Preferences(Shortcut: keyData).Valid)
            {
                selected = keyData;
                EndCapture();
            }
            else
                message.Text = "Try F8, F9 or Ctrl+Shift+E. F12 is reserved by Windows.";
            return true;
        }
    }
}
