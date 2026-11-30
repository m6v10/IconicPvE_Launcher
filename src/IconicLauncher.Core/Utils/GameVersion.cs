using System.Diagnostics;
using System.Text.RegularExpressions;

namespace IconicLauncher.Core.Utils;

public static class GameVersion
{
    private static readonly Regex MajorMinorRegex = new(@"(\d+)\.(\d+)", RegexOptions.Compiled);
    private static readonly Regex BuildRegex = new(@"(\d+)\.(\d+)\.(\d+)(?:\.(\d+))?", RegexOptions.Compiled);
    private static readonly object BuildCacheLock = new();
    private static readonly Dictionary<string, (DateTime Stamp, long Size, Version? Build)> BuildCache = new(StringComparer.OrdinalIgnoreCase);

    public static Version? Build(string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
            return null;
        var match = BuildRegex.Match(version);
        if (!match.Success)
            return null;
        if (!int.TryParse(match.Groups[1].Value, out var major)
            || !int.TryParse(match.Groups[2].Value, out var minor)
            || !int.TryParse(match.Groups[3].Value, out var build))
            return null;
        if (build == 0 && match.Groups[4].Success && int.TryParse(match.Groups[4].Value, out var fourth))
            build = fourth;
        if (build < 1000)
            return null;
        return new Version(major, minor, build);
    }

    public static string Format(Version build)
    {
        return build.Major + "." + build.Minor.ToString("00") + "." + build.Build;
    }

    public static Version? ReadBuild(string? gameDir)
    {
        if (gameDir == null)
            return null;
        try
        {
            var exe = Path.Combine(gameDir, "DayZ_x64.exe");
            var file = new FileInfo(exe);
            if (!file.Exists)
                return null;
            var stamp = file.LastWriteTimeUtc;
            var size = file.Length;
            lock (BuildCacheLock)
            {
                if (BuildCache.TryGetValue(exe, out var cached) && cached.Stamp == stamp && cached.Size == size)
                    return cached.Build;
            }
            var build = Build(FileVersionInfo.GetVersionInfo(exe).ProductVersion);
            lock (BuildCacheLock)
            {
                BuildCache[exe] = (stamp, size, build);
            }
            return build;
        }
        catch
        {
            return null;
        }
    }

    public static string? MajorMinor(string? version)
    {
        if (string.IsNullOrWhiteSpace(version))
            return null;
        var match = MajorMinorRegex.Match(version);
        if (!match.Success)
            return null;
        return int.Parse(match.Groups[1].Value) + "." + int.Parse(match.Groups[2].Value).ToString("00");
    }

    public static string? ReadMajorMinor(string? gameDir)
    {
        if (gameDir == null)
            return null;
        try
        {
            var exe = Path.Combine(gameDir, "DayZ_x64.exe");
            if (!File.Exists(exe))
                return null;
            var info = FileVersionInfo.GetVersionInfo(exe);
            return MajorMinor(info.ProductVersion) ?? MajorMinor(info.FileVersion);
        }
        catch
        {
            return null;
        }
    }
}
