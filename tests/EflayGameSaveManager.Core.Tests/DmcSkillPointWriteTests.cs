using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcSkillPointWriteTests
{
    private sealed class Memory
    {
        public byte[] Profile = [1];
        public byte[] Counter = [2];
        public Action<Memory, byte[]>? OnProfileWrite;
        public Action<Memory, byte[]>? OnCounterWrite;
        public int ProfileWrites;
        public int CounterWrites;
        public void Run() => DmcSkillPointWrite.Execute(
            () => { }, () => { }, () => Profile.ToArray(), () => Counter.ToArray(),
            value => { ProfileWrites++; if (OnProfileWrite is null) Profile = value.ToArray(); else OnProfileWrite(this, value); },
            value => { CounterWrites++; if (OnCounterWrite is null) Counter = value.ToArray(); else OnCounterWrite(this, value); },
            [1], [3], [2], [4]);
    }

    [Fact]
    public void SuccessfulWriteUpdatesBothObjects()
    {
        var memory = new Memory();
        memory.Run();
        Assert.Equal(new byte[] { 3 }, memory.Profile);
        Assert.Equal(new byte[] { 4 }, memory.Counter);
    }

    [Fact]
    public void ChangedSnapshotIsRejectedBeforeWriting()
    {
        var memory = new Memory { Profile = [7] };
        Assert.Throws<InvalidOperationException>(memory.Run);
        Assert.Equal(0, memory.CounterWrites);
        Assert.Equal(0, memory.ProfileWrites);
    }

    [Fact]
    public void FailedProfileWriteRestoresBothObjectsWhenStillOwned()
    {
        var memory = new Memory();
        memory.OnProfileWrite = (m, value) =>
        {
            m.Profile = value.ToArray();
            if (m.ProfileWrites == 1) throw new IOException("failed after write");
        };
        Assert.Throws<IOException>(memory.Run);
        Assert.Equal(new byte[] { 1 }, memory.Profile);
        Assert.Equal(new byte[] { 2 }, memory.Counter);
    }

    [Fact]
    public void ConcurrentProfileChangeIsNotOverwrittenDuringRollback()
    {
        var memory = new Memory();
        memory.OnProfileWrite = (m, _) => { m.Profile = [8]; throw new IOException("concurrent change"); };
        var error = Assert.Throws<AggregateException>(memory.Run);
        Assert.Contains(error.InnerExceptions, e => e.Message.Contains("未覆盖"));
        Assert.Equal(new byte[] { 8 }, memory.Profile);
        Assert.Equal(new byte[] { 2 }, memory.Counter);
    }

    [Fact]
    public void RollbackVerificationFailureIsReported()
    {
        var memory = new Memory();
        memory.OnProfileWrite = (_, _) => throw new IOException("write failed");
        memory.OnCounterWrite = (m, value) =>
        {
            if (m.CounterWrites == 1) m.Counter = value.ToArray();
            // Simulate an apparently successful rollback that did not persist.
        };
        var error = Assert.Throws<AggregateException>(memory.Run);
        Assert.Contains(error.InnerExceptions, e => e.Message.Contains("回滚后校验失败"));
        Assert.Equal(new byte[] { 4 }, memory.Counter);
    }

    [Fact]
    public void ConcurrentCounterChangeIsNotOverwrittenDuringRollback()
    {
        var memory = new Memory();
        memory.OnProfileWrite = (m, _) => { m.Counter = [9]; throw new IOException("write failed"); };
        var error = Assert.Throws<AggregateException>(memory.Run);
        Assert.Contains(error.InnerExceptions, e => e.Message.Contains("未覆盖"));
        Assert.Equal(new byte[] { 9 }, memory.Counter);
    }
}
