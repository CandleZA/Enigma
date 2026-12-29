using System.Diagnostics;

sealed record LogSource(string FileName, DateTime Modified, long Length, DateTime? Launch)
{
    public static DateTime? GameStart()
    {
        var processes = Process.GetProcessesByName("RelicCoH3");
        try
        {
            foreach (var process in processes)
            {
                try
                {
                    return process.StartTime.ToUniversalTime();
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { }
            }
            return processes.Length == 0 ? null : DateTime.MinValue;
        }
        finally { foreach (var process in processes) process.Dispose(); }
    }

    public static IEnumerable<string> Candidates(string? remembered)
    {
        if (!string.IsNullOrWhiteSpace(remembered))
            yield return remembered;
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var roots = new List<string> { Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Path.Combine(profile, "Documents"), Path.Combine(profile, "OneDrive", "Documents") };
        foreach (var name in new[] { "OneDrive", "OneDriveConsumer", "OneDriveCommercial" })
            if (Environment.GetEnvironmentVariable(name) is { Length: > 0 } cloud)
                roots.Add(Path.Combine(cloud, "Documents"));
        foreach (var root in roots.Where(Path.IsPathFullyQualified))
            yield return Path.Combine(root, "My Games", "Company of Heroes 3", "warnings.log");
    }

    public static LogSource? Find(IEnumerable<string> paths, DateTime? launch, LogSource? previous, DateTime now)
    {
        LogSource? best = null;
        foreach (var path in paths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                if (!Path.IsPathFullyQualified(path) ||
                    !string.Equals(Path.GetFileName(path), "warnings.log", StringComparison.OrdinalIgnoreCase))
                    continue;
                var info = new FileInfo(path);
                if (!info.Exists || info.Length == 0)
                    continue;
                var candidate = new LogSource(path, info.LastWriteTimeUtc, info.Length, launch);
                if (launch is { } start && start - candidate.Modified > TimeSpan.FromSeconds(2))
                    continue;
                if (best != null && candidate.Modified <= best.Modified)
                    continue;
                if (candidate != previous)
                {
                    using var stream = Open(path);
                }
                best = candidate;
                // Keep following a log that is actively receiving writes in this session.
                if (previous?.FileName == path && previous.Launch == launch &&
                    (launch == null || candidate != previous || now - candidate.Modified < TimeSpan.FromSeconds(10)))
                    break;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }
        }
        return best;
    }

    static FileStream Open(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    public Match? Read()
    {
        using var stream = Open(FileName);
        using var reader = new StreamReader(stream);
        return Match.Read(reader.ReadToEnd());
    }
}
