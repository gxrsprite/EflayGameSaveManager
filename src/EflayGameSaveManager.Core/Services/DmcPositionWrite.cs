namespace EflayGameSaveManager.Core.Services;

internal static class DmcPositionWrite
{
    // A moving character may immediately change coordinates after a successful write.
    internal static void Execute(Action checkActor, Func<byte[]> read, Action<byte[]> write, byte[] target)
    {
        checkActor();
        var original = read();
        checkActor();
        try { write(target); }
        catch (Exception writeError)
        {
            try
            {
                checkActor();
                var actual = read();
                if (actual.AsSpan().SequenceEqual(target)) write(original);
                else if (!actual.AsSpan().SequenceEqual(original))
                    throw new InvalidOperationException("角色坐标已变化，未覆盖新的位置。");
            }
            catch (Exception restoreError)
            {
                throw new AggregateException("位置写入失败，无法确认恢复；请在游戏中检查位置。", writeError, restoreError);
            }
            throw;
        }
    }
}
