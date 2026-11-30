using IconicLauncher.Core.Utils;

namespace IconicLauncher.Core.Services;

public enum GameBuildMatch
{
    Unknown,
    Same,
    ClientOlder,
    ClientNewer
}

public static class GameBuildCheck
{
    public static GameBuildMatch Compare(Version? client, string? serverVersion)
    {
        var server = GameVersion.Build(serverVersion);
        if (client == null || server == null)
            return GameBuildMatch.Unknown;
        var order = client.CompareTo(server);
        if (order == 0)
            return GameBuildMatch.Same;
        return order < 0 ? GameBuildMatch.ClientOlder : GameBuildMatch.ClientNewer;
    }
}
