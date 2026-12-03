using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcResourceWriteTests
{
    [Fact]
    public void WritesAndVerifiesResource()
    {
        byte[] memory = [1];
        DmcResourceWrite.Execute(() => { }, () => memory.ToArray(), v => memory = v.ToArray(), [2]);
        Assert.Equal(new byte[] { 2 }, memory);
    }

    [Fact]
    public void RejectsChangedSnapshotWithoutWriting()
    {
        int reads = 0, writes = 0;
        Assert.Throws<InvalidOperationException>(() => DmcResourceWrite.Execute(() => { },
            () => [++reads == 1 ? (byte)1 : (byte)3], _ => writes++, [2]));
        Assert.Equal(0, writes);
    }

    [Fact]
    public void FailureAfterWriteRestoresOriginal()
    {
        byte[] memory = [1]; int writes = 0;
        Assert.Throws<IOException>(() => DmcResourceWrite.Execute(() => { }, () => memory.ToArray(), value =>
        {
            memory = value.ToArray();
            if (++writes == 1) throw new IOException("write reported failure");
        }, [2]));
        Assert.Equal(new byte[] { 1 }, memory);
    }

    [Fact]
    public void DoesNotOverwriteChangedValueAfterFailure()
    {
        byte[] memory = [1]; int writes = 0;
        var error = Assert.Throws<AggregateException>(() => DmcResourceWrite.Execute(() => { }, () => memory.ToArray(), _ =>
        {
            writes++; memory = [3]; throw new IOException();
        }, [2]));
        Assert.Equal(1, writes); Assert.Equal(new byte[] { 3 }, memory);
        Assert.Contains(error.InnerExceptions, e => e.Message.Contains("未覆盖"));
    }

    [Fact]
    public void ReportsRollbackThatDoesNotPersist()
    {
        byte[] memory = [1]; int writes = 0;
        var error = Assert.Throws<AggregateException>(() => DmcResourceWrite.Execute(() => { }, () => memory.ToArray(), value =>
        {
            if (++writes == 1) { memory = value.ToArray(); throw new IOException(); }
        }, [2]));
        Assert.Equal(new byte[] { 2 }, memory);
        Assert.Contains(error.InnerExceptions, e => e.Message.Contains("恢复后校验失败"));
    }

    [Fact]
    public void IdentityChangePreventsRollback()
    {
        byte[] memory = [1]; bool valid = true; int writes = 0;
        Assert.Throws<AggregateException>(() => DmcResourceWrite.Execute(
            () => { if (!valid) throw new InvalidOperationException("identity changed"); },
            () => memory.ToArray(), value => { writes++; memory = value.ToArray(); valid = false; throw new IOException(); }, [2]));
        Assert.Equal(1, writes); Assert.Equal(new byte[] { 2 }, memory);
    }
}
