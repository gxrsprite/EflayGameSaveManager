using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcTrainerPathTests
{
    [Fact]
    public void ResolvesEitherExecutableOrGameRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "dmc-game-path-test");
        var executable = Path.Combine(root, "Binaries", "Win32", "DMC-DevilMayCry.exe");
        Assert.Equal(executable, DmcGameTrainer.ResolveDmcExecutablePath(root, path => path == executable, path => path == root));
        Assert.Equal(executable, DmcGameTrainer.ResolveDmcExecutablePath(executable, path => path == executable, _ => false));
    }

    [Fact]
    public void RejectsMissingAndAmbiguousGameDirectories()
    {
        var root = Path.Combine(Path.GetTempPath(), "dmc-game-path-test");
        Assert.Throws<FileNotFoundException>(() => DmcGameTrainer.ResolveDmcExecutablePath(root, _ => false, path => path == root));
        Assert.Throws<InvalidOperationException>(() => DmcGameTrainer.ResolveDmcExecutablePath(root,
            path => path != root && path.EndsWith("DMC-DevilMayCry.exe", StringComparison.OrdinalIgnoreCase), path => path == root));
        Assert.Throws<InvalidOperationException>(() => DmcGameTrainer.ResolveDmcExecutablePath(" ", _ => false, _ => false));
    }
}
