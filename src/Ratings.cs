using System.Net.Http.Json;
record Stat(int statgroup_id, int leaderboard_id, int rating, int wins, int losses)
{
    public int Games => wins + losses;
}
record Member(int profile_id, string? country);
record Profile(string? Country, Stat?[] Stats);
record Group(int id, int type, Member[] members);
record Response(Group[] statGroups, Stat[] leaderboardStats);
static class Ratings
{
    // Relic individual PvP ladders, ordered 1v1 through 4v4 (not arranged teams).
    public static readonly Dictionary<string, int[]> Boards = new()
    {
        ["americans"] = [2130255, 2130300, 2130329, 2130353],
        ["british_africa"] = [2130257, 2130302, 2130331, 2130356],
        ["afrika_korps"] = [2130259, 2130304, 2130333, 2130358],
        ["germans"] = [2130261, 2130306, 2130335, 2130360]
    };
    static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(12) };
    public static async Task<Dictionary<int, Profile>> Fetch(Match match)
    {
        var humans = match.Players.Where(p => !p.Cpu && p.Id > 0).DistinctBy(p => p.Id).ToArray();
        if (humans.Length == 0)
            return new();
        var ids = string.Join(",", humans.Select(p => p.Id));
        var data = await Client.GetFromJsonAsync<Response>("https://coh3-api.reliclink.com/community/leaderboard/getpersonalstat?title=coh3&profile_ids=%5B" + ids + "%5D");
        if (data?.statGroups == null || data.leaderboardStats == null)
            throw new InvalidDataException();
        return humans.ToDictionary(p => p.Id, p =>
        {
            var group = data.statGroups.FirstOrDefault(g => g.type == 1 && g.members.Any(m => m.profile_id == p.Id));
            var stats = Boards[p.Army].Select(id => data.leaderboardStats.FirstOrDefault(s =>
                s.statgroup_id == group?.id && s.leaderboard_id == id && s.Games > 0 && s.rating > 0)).ToArray();
            return new Profile(group?.members.First(m => m.profile_id == p.Id).country, stats);
        });
    }

    public static int Best(Stat?[] stats) => Enumerable.Range(0, 4)
        .Where(i => stats[i] != null).OrderByDescending(i => stats[i]!.rating).FirstOrDefault(-1);
}
