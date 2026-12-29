using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

// Only the scenario directory and the small text .info entries are read.
// No game files are extracted or modified.
static class ScenarioArchive
{
    public static string? Locate()
    {
        string? steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        if (steam == null)
            return null;
        var libraries = new List<string> { steam };
        string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
        if (File.Exists(vdf))
            foreach (var line in File.ReadLines(vdf))
            {
                var fields = line.Split('"');
                if (fields.Length >= 4 && fields[1] == "path")
                    libraries.Add(fields[3].Replace(@"\\", @"\"));
            }
        foreach (string library in libraries)
        {
            string path = Path.Combine(library, @"steamapps\common\Company of Heroes 3\anvil\archives\ScenariosMP.sga");
            if (File.Exists(path))
                return path;
        }
        return null;
    }

    public static Dictionary<string, MapInfo> Read(string path)
    {
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new BinaryReader(input);
        if (Encoding.ASCII.GetString(reader.ReadBytes(8)) != "_ARCHIVE" || reader.ReadInt32() != 10)
            throw new InvalidDataException("Expected a version 10 scenario archive.");
        input.Position = 140;
        long directory = reader.ReadInt64();
        int length = reader.ReadInt32();
        long data = reader.ReadInt64();
        if (length is < 44 or > 32_000_000 || directory < 0 || directory > input.Length - length || data < 0)
            throw new InvalidDataException("Invalid archive directory.");
        input.Position = directory;
        byte[] index = new byte[length];
        input.ReadExactly(index);
        int Field(int at) => BitConverter.ToInt32(index, at);
        int first = Field(16), count = Field(20), names = Field(24), bytes = Field(28);
        const int stride = 30;
        if (first < 0 || count < 0 || first + (long)count * stride > length ||
            names < 0 || bytes < 0 || names > length - bytes)
            throw new InvalidDataException("Invalid scenario index.");
        var maps = new Dictionary<string, MapInfo>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < count; i++)
        {
            int entry = first + stride * i;
            int start = Field(entry);
            if ((uint)start >= (uint)bytes)
                continue;
            int end = Array.IndexOf(index, (byte)0, names + start, bytes - start);
            if (end < 0)
                continue;
            string file = Encoding.UTF8.GetString(index, names + start, end - names - start);
            if (!file.EndsWith(".info", StringComparison.OrdinalIgnoreCase))
                continue;
            long offset = BitConverter.ToInt64(index, entry + 8);
            int packed = Field(entry + 16), size = Field(entry + 20);
            if (size is <= 0 or > 1048576 || packed is <= 0 or > 1048576 ||
                offset < 0 || offset > input.Length - data - packed)
                continue;
            input.Position = data + offset;
            byte[] buffer = new byte[packed];
            input.ReadExactly(buffer);
            if (index[entry + 25] != 0)
            {
                if (buffer[0] != 0x78)
                    continue;
                using var compressed = new ZLibStream(new MemoryStream(buffer), CompressionMode.Decompress);
                buffer = new byte[size];
                compressed.ReadExactly(buffer);
            }
            string id = Path.GetFileNameWithoutExtension(file);
            if (MapInfo.Parse(Encoding.UTF8.GetString(buffer)) is { } info)
                maps[id] = info;
        }
        if (maps.Count == 0)
            throw new InvalidDataException("No multiplayer maps found.");
        return maps;
    }
}

record MapInfo(int Size, bool Visible, int Fuel, int Ammo, int Manpower)
{
    public int Amount(string key) => key switch { "fuel" => Fuel, "munition" => Ammo, "manpower" => Manpower, _ => 0 };

    public static MapInfo? Parse(string info)
    {
        int slots = Regex.Count(info, @"status\s*=\s*0,\s*team\s*=\s*[01],");
        if (slots is < 2 or > 8 || slots % 2 != 0)
            return null;
        int fuel = 0, ammo = 0, manpower = 0;
        // Nominal point yields per minute. Layouts come from each installed map.
        foreach (System.Text.RegularExpressions.Match point in Regex.Matches(info, @"ebp_name\s*=\s*""territory_(\w+)"))
        {
            string type = point.Groups[1].Value;
            if (type.StartsWith("strategic_point"))
                manpower += 8;
            else if (type.StartsWith("fuel_point_extra_low"))
                fuel += 6;
            else if (type.StartsWith("fuel_point_extra_medium"))
                fuel += 10;
            else if (type.StartsWith("fuel_point_low"))
                fuel += 4;
            else if (type.StartsWith("fuel_point_medium"))
                fuel += 8;
            else if (type.StartsWith("fuel_point_high"))
                fuel += 16;
            else if (type.StartsWith("munitions_point_low"))
                ammo += 5;
            else if (type.StartsWith("munitions_point_medium"))
                ammo += 10;
            else if (type.StartsWith("munitions_point_high"))
                ammo += 16;
        }
        return fuel + ammo + manpower == 0 ? null :
            new(slots / 2, Regex.IsMatch(info, @"visible_in_lobby\s*=\s*true"), fuel, ammo, manpower);
    }
}
