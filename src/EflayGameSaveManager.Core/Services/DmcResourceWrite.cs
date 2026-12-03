namespace EflayGameSaveManager.Core.Services;

internal static class DmcResourceWrite
{
    internal static void Execute(Action checkIdentity, Func<byte[]> read, Action<byte[]> write, byte[] desired)
    {
        checkIdentity();
        var original = read();
        checkIdentity();
        if (!read().AsSpan().SequenceEqual(original))
            throw new InvalidOperationException("资源数量正在变化，请重试。");
        if (original.AsSpan().SequenceEqual(desired)) return;
        try
        {
            write(desired);
            checkIdentity();
            if (!read().AsSpan().SequenceEqual(desired))
                throw new InvalidOperationException("资源写入后校验失败；数量可能已发生变化。");
        }
        catch (Exception error)
        {
            try
            {
                checkIdentity();
                var actual = read();
                if (actual.AsSpan().SequenceEqual(desired))
                {
                    write(original);
                    checkIdentity();
                    if (!read().AsSpan().SequenceEqual(original))
                        throw new InvalidOperationException("资源数量恢复后校验失败。");
                }
                else if (!actual.AsSpan().SequenceEqual(original))
                    throw new InvalidOperationException("资源数量已变化，未覆盖未知内容。");
            }
            catch (Exception restoreError)
            {
                throw new AggregateException("资源写入失败且无法确认恢复，请检查游戏数据。", error, restoreError);
            }
            throw;
        }
    }
}
