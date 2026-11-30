using IconicLauncher.Core.Services;
using IconicLauncher.Core.Utils;

namespace IconicLauncher.Tests;

public class GameBuildCheckTests
{
    [Theory]
    [InlineData("1.30.164423", "1.30.164423")]
    [InlineData("1.30.164423.89", "1.30.164423")]
    [InlineData("1.29.0.163709", "1.29.163709")]
    [InlineData("v1.28.161464", "1.28.161464")]
    [InlineData("1.30.164.423", null)]
    [InlineData("1.30", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Build_ParsesExeAndA2SFormats(string? input, string? expected)
    {
        var build = GameVersion.Build(input);
        Assert.Equal(expected, build is null ? null : GameVersion.Format(build));
    }

    [Theory]
    [InlineData("1.30.164423.89", "1.30.164423", GameBuildMatch.Same)]
    [InlineData("1.30.164289.12", "1.30.164423", GameBuildMatch.ClientOlder)]
    [InlineData("1.30.164423.89", "1.30.164289", GameBuildMatch.ClientNewer)]
    [InlineData("1.29.0.163709", "1.30.164423", GameBuildMatch.ClientOlder)]
    [InlineData("1.30.164423.89", "1.30", GameBuildMatch.Unknown)]
    [InlineData("1.30.164423.89", null, GameBuildMatch.Unknown)]
    [InlineData(null, "1.30.164423", GameBuildMatch.Unknown)]
    public void Compare_ClassifiesClientAgainstServer(string? exeProductVersion, string? serverVersion, GameBuildMatch expected)
    {
        Assert.Equal(expected, GameBuildCheck.Compare(GameVersion.Build(exeProductVersion), serverVersion));
    }
}
