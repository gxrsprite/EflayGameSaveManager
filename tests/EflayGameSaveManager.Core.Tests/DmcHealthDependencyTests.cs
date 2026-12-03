using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcHealthDependencyTests
{
    [Fact]
    public void HealthProtectionRequiresOneHitDisabledAndOriginalCode()
    {
        byte[] original = [1, 2, 3];
        Assert.True(DmcGameTrainer.CanReleaseHealthProtection(false, [1, 2, 3], original));
        Assert.False(DmcGameTrainer.CanReleaseHealthProtection(true, [1, 2, 3], original));
        Assert.False(DmcGameTrainer.CanReleaseHealthProtection(false, [1, 9, 3], original));
        Assert.False(DmcGameTrainer.CanReleaseHealthProtection(false, [1, 2], original));
        Assert.False(DmcGameTrainer.CanReleaseHealthProtection(true, [1, 9, 3], original));
    }
    [Fact]
    public void FailedOneHitWithRestoredCodeDisablesOnlyAutomaticHealth()
    {
        var calls = new List<string>(); bool auto = false;
        Assert.Throws<IOException>(() => DmcHealthDependency.Enable(
            () => calls.Add("health on"), () => { calls.Add("one hit"); throw new IOException(); },
            () => calls.Add("verify"), () => calls.Add("health off"), value => auto = value));
        Assert.Equal(new[] { "health on", "one hit", "verify", "health off" }, calls);
        Assert.False(auto);
    }

    [Fact]
    public void FailedOneHitWithUnknownCodeKeepsHealthAndReportsBothErrors()
    {
        bool health = false, auto = false; int offCalls = 0;
        var error = Assert.Throws<AggregateException>(() => DmcHealthDependency.Enable(
            () => health = true, () => throw new IOException("patch failed"),
            () => throw new InvalidOperationException("unknown code"),
            () => { offCalls++; health = false; }, value => auto = value));
        Assert.True(health); Assert.True(auto); Assert.Equal(0, offCalls);
        Assert.Equal(2, error.InnerExceptions.Count);
    }

    [Fact]
    public void FailedHealthEnableDoesNotAttemptOneHit()
    {
        bool oneHit = false, auto = false;
        Assert.Throws<IOException>(() => DmcHealthDependency.Enable(
            () => throw new IOException(), () => oneHit = true, () => { }, () => { }, value => auto = value));
        Assert.False(oneHit); Assert.False(auto);
    }
}
