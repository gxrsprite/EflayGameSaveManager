using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcPositionWriteTests
{
    [Fact]
    public void SuccessfulWriteAllowsGameToMoveImmediately()
    {
        byte[] position = [1];
        DmcPositionWrite.Execute(() => { }, () => position.ToArray(), value => { position = value.ToArray(); position = [3]; }, [2]);
        Assert.Equal(new byte[] { 3 }, position);
    }

    [Fact]
    public void FailedWriteRestoresOnlyUnchangedTarget()
    {
        byte[] position = [1]; int writes = 0;
        Assert.Throws<IOException>(() => DmcPositionWrite.Execute(() => { }, () => position.ToArray(), value =>
        {
            position = value.ToArray();
            if (++writes == 1) throw new IOException();
        }, [2]));
        Assert.Equal(new byte[] { 1 }, position);
    }

    [Fact]
    public void FailedWriteDoesNotOverwriteGameMovement()
    {
        byte[] position = [1]; int writes = 0;
        var error = Assert.Throws<AggregateException>(() => DmcPositionWrite.Execute(() => { }, () => position.ToArray(), _ =>
        {
            writes++; position = [3]; throw new IOException();
        }, [2]));
        Assert.Equal(1, writes); Assert.Equal(new byte[] { 3 }, position);
        Assert.Contains(error.InnerExceptions, e => e.Message.Contains("未覆盖"));
    }

    [Fact]
    public void FailedWriteDoesNotRestoreAfterActorChanges()
    {
        bool currentActor = true; int writes = 0;
        Assert.Throws<AggregateException>(() => DmcPositionWrite.Execute(
            () => { if (!currentActor) throw new InvalidOperationException("actor changed"); },
            () => [1], _ => { writes++; currentActor = false; throw new IOException(); }, [2]));
        Assert.Equal(1, writes);
    }
}
