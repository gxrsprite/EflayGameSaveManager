using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcSkillPatchPairTests
{
    private sealed class FakePatch
    {
        public bool Active;
        public bool FailEnable;
        public bool FailDisable;
        public int Disabled;
        public DmcSkillPatchPair.Patch Wrap() => new(() => Active, () =>
        {
            if (FailEnable) throw new IOException("enable");
            Active = true;
        }, () =>
        {
            Disabled++;
            if (FailDisable) throw new IOException("disable");
            Active = false;
        });
    }

    [Fact]
    public void EnablesAndDisablesBothAndSynchronizesAfterClosing()
    {
        var native = new FakePatch(); var script = new FakePatch(); int prepared = 0, synced = 0;
        DmcSkillPatchPair.Enable(native.Wrap(), script.Wrap(), () => prepared++, () => synced++);
        Assert.True(native.Active && script.Active); Assert.Equal(1, prepared); Assert.Equal(0, synced);
        DmcSkillPatchPair.Disable(native.Wrap(), script.Wrap(), () => synced++);
        Assert.False(native.Active || script.Active); Assert.Equal(1, synced);
    }

    [Fact]
    public void SecondEnableFailureRestoresFirstAndSynchronizes()
    {
        var native = new FakePatch { FailEnable = true }; var script = new FakePatch(); int synced = 0;
        Assert.Throws<IOException>(() => DmcSkillPatchPair.Enable(native.Wrap(), script.Wrap(), () => { }, () => synced++));
        Assert.False(native.Active || script.Active); Assert.Equal(1, script.Disabled); Assert.Equal(1, synced);
    }

    [Fact]
    public void RestoreFailureLeavesRemainingPatchTrackedAndDefersSync()
    {
        var native = new FakePatch { FailEnable = true }; var script = new FakePatch { FailDisable = true }; int synced = 0;
        var error = Assert.Throws<AggregateException>(() => DmcSkillPatchPair.Enable(native.Wrap(), script.Wrap(), () => { }, () => synced++));
        Assert.Equal(2, error.InnerExceptions.Count); Assert.True(script.Active); Assert.Equal(0, synced);
    }

    [Fact]
    public void DisableAttemptsBothEvenIfFirstFails()
    {
        var native = new FakePatch { Active = true, FailDisable = true }; var script = new FakePatch { Active = true }; int synced = 0;
        Assert.Throws<AggregateException>(() => DmcSkillPatchPair.Disable(native.Wrap(), script.Wrap(), () => synced++));
        Assert.True(native.Active); Assert.False(script.Active); Assert.Equal(1, script.Disabled); Assert.Equal(0, synced);
    }

    [Fact]
    public void PreparationFailureDoesNotEnableEitherPatch()
    {
        var native = new FakePatch(); var script = new FakePatch();
        Assert.Throws<IOException>(() => DmcSkillPatchPair.Enable(native.Wrap(), script.Wrap(), () => throw new IOException(), () => { }));
        Assert.False(native.Active || script.Active);
    }
}
