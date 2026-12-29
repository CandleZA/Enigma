sealed partial class Overlay
{
    [STAThread]
    static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        using var mutex = new System.Threading.Mutex(true, "EnigmaCOH3", out var first);
        if (!first)
            return;
        using var overlay = new Overlay();

        Application.Run();
        overlay.tray.Dispose();
        TrayBadge.Value.Dispose();
        UnregisterHotKey(overlay.Handle, 8);
    }
}
