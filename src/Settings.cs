using System.Text.Json;

record Preferences(bool ShowFlags = true, Keys Shortcut = Keys.F8, bool AutoShow = true)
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
            candidate.Save(Preferences.Location);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "Could not write settings to your local profile.";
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
        readonly CheckBox flagsBox = new(), loadingBox = new();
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
            ClientSize = new Size(438, 358);
            BackColor = Gunmetal;
            ForeColor = Primary;
            Font = new Font("Segoe UI", 10);
            Controls.Add(new Panel { Dock = DockStyle.Top, Height = 3, BackColor = Gold });
            Controls.Add(new Label
            {
                Text = "Overlay settings",
                Font = new Font("Segoe UI", 16, FontStyle.Bold),
                Bounds = new Rectangle(22, 18, 380, 38)
            });
            flagsBox.Text = "Show player country flags";
            flagsBox.SetBounds(26, 68, 380, 28);
            loadingBox.Text = "Show automatically while a match loads";
            loadingBox.SetBounds(26, 102, 395, 28);
            Controls.AddRange([flagsBox, loadingBox]);
            Controls.Add(new Label { Text = "Show / hide shortcut", Bounds = new Rectangle(23, 155, 180, 28) });
            void Style(Button button, string text, int x, int y, int width, bool primary = false)
            {
                button.Text = text;
                button.SetBounds(x, y, width, 36);
                button.FlatStyle = FlatStyle.Flat;
                button.BackColor = primary ? Gold : Panel;
                button.ForeColor = primary ? Gunmetal : Primary;
                button.FlatAppearance.BorderSize = 0;
                Controls.Add(button);
            }
            Style(shortcut, "", 211, 148, 201);
            message.SetBounds(23, 197, 390, 73);
            Controls.Add(message);
            void SetValues(Preferences value)
            {
                flagsBox.Checked = value.ShowFlags;
                loadingBox.Checked = value.AutoShow;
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
            Style(reset, "Defaults", 26, 296, 96);
            Style(cancel, "Cancel", 210, 296, 96);
            Style(apply, "Save", 316, 296, 96, true);
            reset.Click += (_, _) => SetValues(new());
            cancel.DialogResult = DialogResult.Cancel;
            CancelButton = cancel;
            apply.Click += (_, _) =>
            {
                var error = save(new(flagsBox.Checked, selected, loadingBox.Checked));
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
            message.Text = "Click the shortcut to change it. Avoid keys already used by the game.";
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
