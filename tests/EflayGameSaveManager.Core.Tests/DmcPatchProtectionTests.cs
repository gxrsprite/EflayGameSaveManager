using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcPatchProtectionTests
{
    [Fact]
    public void RestoresProtectionAfterSuccessfulPatch()
    {
        var calls = new List<string>();
        DmcPatchProtection.Execute(() => calls.Add("patch"), () => calls.Add("restore"));
        Assert.Equal(new[] { "patch", "restore" }, calls);
    }

    [Fact]
    public void RestoresProtectionAfterFailedPatch()
    {
        bool restored = false;
        Assert.Throws<IOException>(() => DmcPatchProtection.Execute(() => throw new IOException("patch"), () => restored = true));
        Assert.True(restored);
    }

    [Fact]
    public void ReportsProtectionFailureAfterSuccessfulPatch()
    {
        bool patched = false;
        Assert.Throws<InvalidOperationException>(() => DmcPatchProtection.Execute(() => patched = true, () => throw new InvalidOperationException("protection")));
        Assert.True(patched);
    }

    [Fact]
    public void PreservesBothFailures()
    {
        var error = Assert.Throws<AggregateException>(() => DmcPatchProtection.Execute(
            () => throw new IOException("patch"), () => throw new InvalidOperationException("protection")));
        Assert.Equal(2, error.InnerExceptions.Count);
        Assert.IsType<IOException>(error.InnerExceptions[0]);
        Assert.IsType<InvalidOperationException>(error.InnerExceptions[1]);
    }
}
