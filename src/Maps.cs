static class Maps
{
    static Dictionary<string, MapInfo> maps = new();
    static (string Path, long Length, DateTime Modified)? loaded;
    static bool reading;

    // Called once per detected match. Publish a complete snapshot only after a successful read.
    public static async Task Refresh()
    {
        if (reading)
            return;
        reading = true;
        try
        {
            var path = ScenarioArchive.Locate();
            if (path == null)
                return;
            var file = new FileInfo(path);
            var version = (path, file.Length, file.LastWriteTimeUtc);
            if (loaded == version)
                return;
            var snapshot = await Task.Run(() => ScenarioArchive.Read(path));
            file.Refresh();
            if (file.Exists && version == (path, file.Length, file.LastWriteTimeUtc))
            {
                maps = snapshot;
                loaded = version;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            // Steam may be replacing the archive. Keep the last usable snapshot until the next match.
        }
        finally { reading = false; }
    }

    public static string Name(Match m) => m.MapId switch
    {
        "mountain_ruins_8p_mkii" => "MIGNANO GAP",
        "castello_8p" => "CASTELLO DELLA NEBBIA",
        "primosole_6p" => "ROAD TO PRIMOSOLE",
        "foggia_airfield_winter_6p" => "FOGGIA AIRFIELD",
        "rural_town_4p" => "PACHINO FARMLANDS",
        "rails_and_sand_4p" => "CAMPBELL'S CONVOY",
        _ => m.Map
    };

    public static (string value, string level) Income(Match m, string key)
    {
        if (!maps.TryGetValue(m.MapId, out var map))
            return ("-", "");
        double amount = map.Amount(key);
        string value = $"{amount}/min";
        var peers = maps.Values.Where(p => p.Visible && p.Size == map.Size)
            .Select(p => p.Amount(key)).Order().ToArray();
        if (peers.Length < 2)
            return (value, "");
        double median = (peers[(peers.Length - 1) / 2] + peers[peers.Length / 2]) / 2.0;
        double delta = median > 0 ? amount / median - 1 : 0;
        return (value, delta switch
        {
            >= .25 => "VERY HIGH",
            >= .10 => "HIGH",
            <= -.25 => "VERY LOW",
            <= -.10 => "LOW",
            _ => "MEDIUM"
        });
    }
}
