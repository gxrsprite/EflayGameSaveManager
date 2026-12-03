using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcPatchWriteTests
{
    [Fact]
    public void OriginalCodeIsRequiredBeforeSynchronizingSkills()
    {
        DmcPatchWrite.RequireOriginal([1, 1], [1, 1]);
        Assert.Throws<InvalidOperationException>(() => DmcPatchWrite.RequireOriginal([2, 1], [1, 1]));
        Assert.Throws<InvalidOperationException>(() => DmcPatchWrite.RequireOriginal([2, 2], [1, 1]));
    }

    [Fact]
    public void SuccessfulWriteIsVerifiedAndStateUpdated()
    {
        byte[] memory = [1]; bool active = false;
        DmcPatchWrite.Execute(() => memory.ToArray(), v => memory = v.ToArray(), [1], [2], v => active = v);
        Assert.True(active);
        Assert.Equal(new byte[] { 2 }, memory);
    }

    [Fact]
    public void FailureAfterWritingReplacementRestoresOriginal()
    {
        byte[] memory = [1]; bool active = false; int writes = 0;
        Assert.Throws<IOException>(() => DmcPatchWrite.Execute(() => memory.ToArray(), v =>
        {
            memory = v.ToArray();
            if (++writes == 1) throw new IOException();
        }, [1], [2], v => active = v));
        Assert.False(active);
        Assert.Equal(new byte[] { 1 }, memory);
    }

    [Fact]
    public void FailedRecoveryRetainsActiveStateAndReportsBothErrors()
    {
        byte[] memory = [1]; bool active = false; int writes = 0;
        var error = Assert.Throws<AggregateException>(() => DmcPatchWrite.Execute(() => memory.ToArray(), v =>
        {
            if (++writes == 1) { memory = v.ToArray(); throw new IOException("write"); }
            throw new IOException("restore");
        }, [1], [2], v => active = v));
        Assert.True(active);
        Assert.Equal(2, error.InnerExceptions.Count);
        Assert.Equal(new byte[] { 2 }, memory);
    }

    [Fact]
    public void UnknownBytesAreNotOverwritten()
    {
        byte[] memory = [1, 1]; int writes = 0;
        var error = Assert.Throws<AggregateException>(() => DmcPatchWrite.Execute(() => memory.ToArray(), _ =>
        {
            writes++; memory = [2, 1]; throw new IOException();
        }, [1, 1], [2, 2], _ => { }));
        Assert.Equal(1, writes);
        Assert.Contains(error.InnerExceptions, e => e.Message.Contains("未覆盖"));
        Assert.Equal(new byte[] { 2, 1 }, memory);
    }
}
