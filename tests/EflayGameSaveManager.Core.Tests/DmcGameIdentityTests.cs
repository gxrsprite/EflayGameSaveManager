using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcGameIdentityTests
{
    [Theory]
    [InlineData("DmC Devil May Cry", null)]
    [InlineData("DMC Devil May Cry", null)]
    [InlineData("DmC: Devil May Cry", null)]
    [InlineData("Dmc鬼泣", null)]
    [InlineData("Custom title", @"C:\Games\DmC\Binaries\Win32\DMC-DevilMayCry.exe")]
    [InlineData("Custom title", @"J:\游戏\PC\Dmc鬼泣")]
    public void RecognizesExpectedNamesOrConfiguredPaths(string name, string? path) =>
        Assert.True(DmcGameIdentity.IsMatch(name, path));

    [Theory]
    [InlineData("Devil May Cry 5", @"C:\Games\DevilMayCry5.exe")]
    [InlineData("Devil May Cry 4", null)]
    [InlineData("DmC Devil May Cry 2", null)]
    public void DoesNotIdentifyDifferentGames(string name, string? path) =>
        Assert.False(DmcGameIdentity.IsMatch(name, path));
}
