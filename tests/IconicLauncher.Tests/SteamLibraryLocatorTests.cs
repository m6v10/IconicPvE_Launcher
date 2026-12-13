using IconicLauncher.Core.Models;
using IconicLauncher.Core.Services;

namespace IconicLauncher.Tests;

public sealed class SteamLibraryLocatorTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "iconic-steam-" + Guid.NewGuid().ToString("N"));
    private string Steam => Path.Combine(_dir, "Steam");
    private string DayZ => Path.Combine(Steam, "steamapps", "common", "DayZ");

    public SteamLibraryLocatorTests()
    {
        Directory.CreateDirectory(DayZ);
        Directory.CreateDirectory(Path.Combine(Steam, "steam", "games"));
        File.WriteAllText(Path.Combine(DayZ, "DayZ_x64.exe"), "");
        WriteVdf(Steam, "\"730\" \"1\"");
    }

    public void Dispose() => Directory.Delete(_dir, true);

    private void WriteVdf(string library, string apps)
    {
        File.WriteAllText(Path.Combine(Steam, "steamapps", "libraryfolders.vdf"),
            "\"libraryfolders\"\n{\n\"0\"\n{\n\"path\" \"" + library.Replace("\\", "\\\\") + "\"\n\"apps\"\n{\n" + apps + "\n}\n}\n}\n");
    }

    private void AssertFound(LauncherSettings settings, string? library = null)
    {
        var env = new SteamLibraryLocator().Locate(settings);
        Assert.True(env.DayZFound);
        Assert.Equal(Path.Combine(library ?? Steam, "steamapps", "common", "DayZ"), env.DayZDir);
        Assert.Equal(Path.Combine(library ?? Steam, "steamapps", "workshop", "content", "221100"), env.WorkshopContentDir);
    }

    [Fact]
    public void ListedLibraryStillWins()
    {
        WriteVdf(Steam, "\"221100\" \"1\"");
        AssertFound(new LauncherSettings { SteamPathOverride = Steam });
    }

    [Fact]
    public void DayZMissingFromLibraryFileIsFoundOnDisk()
    {
        AssertFound(new LauncherSettings { SteamPathOverride = Steam });
    }

    [Fact]
    public void MissingLibraryFileStillFindsDayZ()
    {
        File.Delete(Path.Combine(Steam, "steamapps", "libraryfolders.vdf"));
        AssertFound(new LauncherSettings { SteamPathOverride = Steam });
    }

    [Fact]
    public void UnlistedDayZInSecondLibraryIsFoundByManifest()
    {
        var second = Path.Combine(_dir, "Games");
        Directory.Delete(DayZ, true);
        Directory.CreateDirectory(Path.Combine(second, "steamapps", "common", "DayZ"));
        File.WriteAllText(Path.Combine(second, "steamapps", "appmanifest_221100.acf"), "");
        WriteVdf(second, "");
        AssertFound(new LauncherSettings { SteamPathOverride = Steam }, second);
    }

    [Theory]
    [InlineData("{0}\\steam")]
    [InlineData("\"{0}\"")]
    [InlineData(" \"{0}\\steam\" ")]
    [InlineData("{0}\\")]
    [InlineData("{0}\\steamapps\\common\\DayZ")]
    public void SloppySteamPathsResolveToTheSteamFolder(string input)
    {
        AssertFound(new LauncherSettings { SteamPathOverride = string.Format(input, Steam) });
    }

    [Theory]
    [InlineData("{0}")]
    [InlineData("\"{0}\"")]
    [InlineData("{0}\\")]
    [InlineData("{0}\\DayZ_x64.exe")]
    [InlineData("\"{0}\\DayZ_x64.exe\"")]
    public void SloppyDayZPathsResolveToTheDayZFolder(string input)
    {
        AssertFound(new LauncherSettings { SteamPathOverride = Steam, DayZPathOverride = string.Format(input, DayZ) });
    }

    [Fact]
    public void DayZOverrideInAnUnknownLibrarySuppliesTheWorkshopFolder()
    {
        var other = Path.Combine(_dir, "Other");
        Directory.Delete(DayZ, true);
        var game = Path.Combine(other, "steamapps", "common", "DayZ");
        Directory.CreateDirectory(game);
        AssertFound(new LauncherSettings { SteamPathOverride = Steam, DayZPathOverride = game }, other);
    }

    [Fact]
    public void NothingInstalledIsStillReportedAsMissing()
    {
        Directory.Delete(DayZ, true);
        Assert.False(new SteamLibraryLocator().Locate(new LauncherSettings { SteamPathOverride = Steam }).DayZFound);
    }

    [Fact]
    public void LeftoverFoldersWithoutTheGameAreIgnored()
    {
        File.Delete(Path.Combine(DayZ, "DayZ_x64.exe"));
        Directory.CreateDirectory(Path.Combine(Steam, "steamapps", "common", "DayZ Exp", "leftover"));
        var env = new SteamLibraryLocator().Locate(new LauncherSettings { SteamPathOverride = Steam });
        Assert.False(env.DayZFound);
        Assert.Null(env.DayZExpDir);
    }

    [Fact]
    public void OldLibraryFileFormatIsRead()
    {
        var paths = SteamLibraryLocator.ReadLibraryPaths("\"LibraryFolders\"\n{\n\"TimeNextStatsReport\" \"1\"\n\"1\" \"D:\\\\Games\"\n}\n");
        Assert.Equal(new[] { @"D:\Games" }, paths);
    }
}
