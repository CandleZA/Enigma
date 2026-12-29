using System.Text.RegularExpressions;
enum MatchPhase
{
    Loading, Playing, Finished
}

record Player(string Name, int Id, int Team, string Army, bool Cpu = false);
record Match(string Key, string Map, string MapId, Player[] Players, MatchPhase Phase)
{
    static bool Allied(Player p) => p.Army is "americans" or "british_africa";
    public bool StandardSides => Players.All(p => Allied(p) == (p.Team == 0)) || Players.All(p => Allied(p) == (p.Team == 1));
    public int LeftTeam => StandardSides ? Players.First(Allied).Team : 0;
    public int Size => Players.Length / 2;
    public static Match? Read(string log)
    {
        Match? last = null;
        foreach (var segment in log.Split("GAME -- Scenario: ").Skip(1))
        {
            var path = segment.Split('\n')[0].Trim().Replace('/', '\\').ToLowerInvariant();
            if (!path.Contains(@"\multiplayer\"))
                continue;
            // Never reuse the previous roster or map while a new scenario is loading.
            last = null;
            var rows = Regex.Matches(segment, @"GAME -- (Human|AI) Player: \d+ (.+?) (-?\d+) ([01]) (\w+)");
            var players = rows.Select(r => new Player(r.Groups[2].Value, int.Parse(r.Groups[3].Value),
                int.Parse(r.Groups[4].Value), r.Groups[5].Value, r.Groups[1].Value == "AI")).OrderBy(p => p.Team).ToArray();
            if (players.Length is < 2 or > 8 || players.Count(p => p.Team == 0) * 2 != players.Length ||
                players.Any(p => !Ratings.Boards.ContainsKey(p.Army)))
                continue;
            var map = Regex.Replace(Path.GetFileNameWithoutExtension(path), @"_\dp.*", "").Replace('_', ' ').ToUpperInvariant();
            var phase = segment.Contains("GameWorld::SetGameOver") ? MatchPhase.Finished
                : segment.Contains("GAME -- Starting mission:") ? MatchPhase.Playing : MatchPhase.Loading;
            last = new(log.LastIndexOf(segment, StringComparison.Ordinal) + ":" + path + ":" + string.Join(",", players.Select(p => p.Id)), map, Path.GetFileNameWithoutExtension(path), players, phase);
        }
        return last;
    }
}
