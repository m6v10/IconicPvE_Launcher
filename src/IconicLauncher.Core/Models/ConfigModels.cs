namespace IconicLauncher.Core.Models;

public sealed class LauncherConfig
{
    public int SchemaVersion { get; set; } = 1;
    public string? GeneratedUtc { get; set; }
    public string WebsiteUrl { get; set; } = "";
    public LauncherInfo Launcher { get; set; } = new();
    public DiscordInfo Discord { get; set; } = new();
    public List<ServerEntry> Servers { get; set; } = new();
    public List<NewsItem> News { get; set; } = new();
    public WowConfig? Wow { get; set; }
    public string? DayZHeroVideoUrl { get; set; }
    public string? HubBaseUrl { get; set; }
    public string? SeasonalTheme { get; set; }
    public GraphicsAdvisory GraphicsAdvisory { get; set; } = new();
    public GameBuildCheckConfig GameBuildCheck { get; set; } = new();
}

public sealed class GameBuildCheckConfig
{
    public bool Enabled { get; set; } = true;
}

public sealed class GraphicsAdvisory
{
    public bool Enabled { get; set; } = true;
    public string Id { get; set; } = "dayz-130-high-gfx";
    public string Title { get; set; } = "DayZ 1.30 can crash on High or Extreme graphics";
    public string Message { get; set; } = "Many players crash to the desktop with graphics above Medium. Until Bohemia fixes it, play on Medium. On an NVIDIA card, also turn Smooth Motion off in the NVIDIA app.";
}

public sealed class LauncherInfo
{
    public string LatestVersion { get; set; } = "1.0.0";
    public string DownloadUrl { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public string Changelog { get; set; } = "";
}

public sealed class DiscordInfo
{
    public string InviteUrl { get; set; } = "";
    public string ApplicationId { get; set; } = "";
}

public sealed class ServerEntry
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Ip { get; set; } = "";
    public int GamePort { get; set; }
    public int QueryPort { get; set; }
    public bool ModsFromQuery { get; set; }
    public bool Optional { get; set; }
    public bool Experimental { get; set; }
    public int RestartIntervalHours { get; set; }
    public int RestartAnchorHour { get; set; } = 1;
    public string RestartTimeZone { get; set; } = "Europe/Zurich";
    public string? HubKey { get; set; }
    public List<ModEntry> Mods { get; set; } = new();
}

public sealed class ModEntry
{
    public string WorkshopId { get; set; } = "";
    public string Name { get; set; } = "";
}

public sealed class NewsItem
{
    public string Id { get; set; } = "";
    public string Date { get; set; } = "";
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string? Url { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsNew { get; set; }
}
