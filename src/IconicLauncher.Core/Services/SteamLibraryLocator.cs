using Gameloop.Vdf;
using Gameloop.Vdf.Linq;
using IconicLauncher.Core.Models;
using IconicLauncher.Core.Utils;
using Microsoft.Win32;
using Serilog;

namespace IconicLauncher.Core.Services;

public sealed class SteamLibraryLocator : ISteamLocator
{
    public SteamEnvironment Locate(LauncherSettings settings)
    {
        var steamRoot = ResolveSteamRoot(settings);
        var dayzOverride = NormalizeFolder(settings.DayZPathOverride);
        var dayzExpOverride = NormalizeFolder(settings.DayZExpPathOverride);
        string? libraryRoot = null;
        string? expLibraryRoot = null;
        string? dayzDir = null;
        string? dayzExpDir = null;
        string? workshopContentDir = null;
        string? acfPath = null;

        if (steamRoot != null)
        {
            var vdfs = ReadLibraryFiles(steamRoot);
            libraryRoot = FindLibrary(steamRoot, vdfs, LauncherConstants.DayZAppId, "DayZ");
            expLibraryRoot = FindLibrary(steamRoot, vdfs, LauncherConstants.DayZExpAppId, "DayZ Exp");
        }
        else
        {
            Log.Warning("Steam installation not found via settings or registry");
        }

        if (libraryRoot == null && dayzOverride != null && Directory.Exists(dayzOverride))
        {
            libraryRoot = LibraryRootFromGameDir(dayzOverride) ?? steamRoot;
            Log.Information("Steam does not list DayZ, using the library of the DayZ path override: {LibraryRoot}", libraryRoot);
        }

        if (libraryRoot != null)
        {
            var steamApps = Path.Combine(libraryRoot, "steamapps");
            dayzDir = Path.Combine(steamApps, "common", "DayZ");
            workshopContentDir = Path.Combine(steamApps, "workshop", "content", LauncherConstants.DayZAppId);
            acfPath = Path.Combine(steamApps, "workshop", "appworkshop_" + LauncherConstants.DayZAppId + ".acf");
            if (!Directory.Exists(dayzDir))
            {
                Log.Warning("DayZ directory missing on disk at {Path}", dayzDir);
                dayzDir = null;
            }
        }

        if (expLibraryRoot != null)
        {
            var candidate = Path.Combine(expLibraryRoot, "steamapps", "common", ReadInstallDir(expLibraryRoot, LauncherConstants.DayZExpAppId) ?? "DayZ Exp");
            if (Directory.Exists(candidate))
                dayzExpDir = candidate;
        }

        if (dayzOverride != null)
        {
            if (Directory.Exists(dayzOverride))
                dayzDir = dayzOverride;
            else
                Log.Warning("DayZ path override does not exist: {Path}", settings.DayZPathOverride);
        }
        if (dayzExpOverride != null)
        {
            if (Directory.Exists(dayzExpOverride))
                dayzExpDir = dayzExpOverride;
            else
                Log.Warning("DayZ Experimental path override does not exist: {Path}", settings.DayZExpPathOverride);
        }

        var dayzVersion = GameVersion.ReadMajorMinor(dayzDir);
        var dayzExpVersion = GameVersion.ReadMajorMinor(dayzExpDir);
        Log.Information("Steam environment: root={SteamRoot} library={LibraryRoot} dayz={DayZDir} ({DayZVersion}) exp={DayZExpDir} ({DayZExpVersion})",
            steamRoot, libraryRoot, dayzDir, dayzVersion, dayzExpDir, dayzExpVersion);
        return new SteamEnvironment
        {
            SteamRoot = steamRoot,
            LibraryRoot = libraryRoot,
            DayZDir = dayzDir,
            DayZExpDir = dayzExpDir,
            DayZVersion = dayzVersion,
            DayZExpVersion = dayzExpVersion,
            WorkshopContentDir = workshopContentDir,
            AcfPath = acfPath
        };
    }

    public static string? FindLibraryPathForApp(string vdfContent, string appId)
    {
        try
        {
            var root = VdfConvert.Deserialize(vdfContent);
            if (root.Value is not VObject folders)
                return null;
            foreach (var prop in folders.Properties())
            {
                if (prop.Value is not VObject lib)
                    continue;
                if (!lib.TryGetValue("apps", out var appsToken) || appsToken is not VObject apps)
                    continue;
                if (!apps.ContainsKey(appId))
                    continue;
                if (!lib.TryGetValue("path", out var pathToken))
                    continue;
                var path = pathToken.ToString();
                if (!string.IsNullOrWhiteSpace(path))
                    return path;
            }
            return null;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to parse libraryfolders.vdf content");
            return null;
        }
    }

    public static string? NormalizeFolder(string? input)
    {
        var path = input?.Trim().Trim('"', '\'').Trim();
        if (string.IsNullOrEmpty(path))
            return null;
        try
        {
            path = Path.GetFullPath(path.Replace('/', '\\'));
            if (File.Exists(path))
                path = Path.GetDirectoryName(path) ?? path;
            return Path.TrimEndingDirectorySeparator(path);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return path;
        }
    }

    public static string? FindSteamRoot(string? folder)
    {
        for (var dir = folder; !string.IsNullOrEmpty(dir); dir = Path.GetDirectoryName(dir))
        {
            if (Directory.Exists(Path.Combine(dir, "steamapps")))
                return dir;
        }
        return null;
    }

    private static string? LibraryRootFromGameDir(string gameDir)
    {
        var common = Path.GetDirectoryName(gameDir);
        var steamApps = Path.GetDirectoryName(common);
        return string.Equals(Path.GetFileName(common), "common", StringComparison.OrdinalIgnoreCase)
            && string.Equals(Path.GetFileName(steamApps), "steamapps", StringComparison.OrdinalIgnoreCase)
            ? Path.GetDirectoryName(steamApps)
            : null;
    }

    private static List<string> ReadLibraryFiles(string steamRoot)
    {
        var contents = new List<string>();
        foreach (var folder in new[] { "steamapps", "config" })
        {
            var path = Path.Combine(steamRoot, folder, "libraryfolders.vdf");
            try
            {
                if (File.Exists(path))
                    contents.Add(File.ReadAllText(path));
                else
                    Log.Warning("libraryfolders.vdf not found at {Path}", path);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to read libraryfolders.vdf at {Path}", path);
            }
        }
        return contents;
    }

    private static string? FindLibrary(string steamRoot, List<string> vdfs, string appId, string defaultDir)
    {
        foreach (var vdf in vdfs)
        {
            var listed = FindLibraryPathForApp(vdf, appId);
            if (listed != null)
                return listed;
        }
        var libraries = vdfs.SelectMany(ReadLibraryPaths).Prepend(steamRoot).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var found = libraries.FirstOrDefault(l => File.Exists(Path.Combine(l, "steamapps", "appmanifest_" + appId + ".acf")))
            ?? libraries.FirstOrDefault(l => File.Exists(Path.Combine(l, "steamapps", "common", defaultDir, "DayZ_x64.exe")));
        if (found != null)
            Log.Information("App {AppId} is not listed in libraryfolders.vdf, found it on disk in {Library}", appId, found);
        else if (appId == LauncherConstants.DayZAppId)
            Log.Warning("DayZ is in none of the Steam libraries: {Libraries}", string.Join(" | ", libraries));
        return found;
    }

    public static IReadOnlyList<string> ReadLibraryPaths(string vdfContent)
    {
        var paths = new List<string>();
        try
        {
            if (VdfConvert.Deserialize(vdfContent).Value is not VObject folders)
                return paths;
            foreach (var prop in folders.Properties())
            {
                var path = prop.Value switch
                {
                    VObject lib when lib.TryGetValue("path", out var token) => token.ToString(),
                    VValue value when int.TryParse(prop.Key, out _) => value.ToString(),
                    _ => null
                };
                if (!string.IsNullOrWhiteSpace(path))
                    paths.Add(path);
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to parse libraryfolders.vdf content");
        }
        return paths;
    }

    private static string? ReadInstallDir(string libraryRoot, string appId)
    {
        var manifest = Path.Combine(libraryRoot, "steamapps", "appmanifest_" + appId + ".acf");
        try
        {
            if (!File.Exists(manifest))
                return null;
            var root = VdfConvert.Deserialize(File.ReadAllText(manifest));
            if (root.Value is VObject state && state.TryGetValue("installdir", out var dir))
            {
                var value = dir.ToString();
                return string.IsNullOrWhiteSpace(value) ? null : value;
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to read {Manifest}", manifest);
        }
        return null;
    }

    private static string? ResolveSteamRoot(LauncherSettings settings)
    {
        var steamOverride = NormalizeFolder(settings.SteamPathOverride);
        if (steamOverride != null)
        {
            var root = FindSteamRoot(steamOverride);
            if (root != null)
                return root;
            Log.Warning("Steam path override is not a Steam folder, detecting it instead: {Path}", settings.SteamPathOverride);
        }
        var hkcu = ReadRegistryString(Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath");
        if (hkcu != null && Directory.Exists(hkcu))
            return Path.GetFullPath(hkcu);
        var hklm = ReadRegistryString(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");
        if (hklm != null && Directory.Exists(hklm))
            return Path.GetFullPath(hklm);
        return null;
    }

    private static string? ReadRegistryString(RegistryKey hive, string subKey, string valueName)
    {
        try
        {
            using var key = hive.OpenSubKey(subKey);
            var value = key?.GetValue(valueName) as string;
            return string.IsNullOrWhiteSpace(value) ? null : value.Replace('/', '\\');
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Registry read failed for {SubKey}\\{Value}", subKey, valueName);
            return null;
        }
    }
}
