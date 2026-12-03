namespace EflayGameSaveManager.Core.Services;

internal static class DmcPatchWrite
{
    internal static void RequireOriginal(ReadOnlySpan<byte> current, ReadOnlySpan<byte> original)
    {
        if (!current.SequenceEqual(original))
            throw new InvalidOperationException("技能点代码状态不明，未修改统计；请退出游戏以清除内存修改。");
    }

    // A failed write may still have changed memory (including a cache flush failure).
    internal static void Execute(Func<byte[]> read, Action<byte[]> write, byte[] expected,
        byte[] replacement, Action<bool> setReplacementPresent)
    {
        try
        {
            write(replacement);
            setReplacementPresent(true);
            if (!read().AsSpan().SequenceEqual(replacement))
                throw new InvalidOperationException("游戏代码写入后校验失败。");
        }
        catch (Exception error)
        {
            try
            {
                var actual = read();
                if (actual.AsSpan().SequenceEqual(expected))
                {
                    setReplacementPresent(false);
                }
                else if (actual.AsSpan().SequenceEqual(replacement))
                {
                    setReplacementPresent(true);
                    try { write(expected); }
                    finally
                    {
                        actual = read();
                        if (actual.AsSpan().SequenceEqual(expected)) setReplacementPresent(false);
                        else if (actual.AsSpan().SequenceEqual(replacement)) setReplacementPresent(true);
                    }
                    if (!actual.AsSpan().SequenceEqual(expected))
                        throw new InvalidOperationException("原始游戏代码恢复后校验失败。");
                }
                else
                    throw new InvalidOperationException("游戏代码部分写入或被其他程序修改，未覆盖未知内容。");
            }
            catch (Exception restoreError)
            {
                throw new AggregateException("游戏代码修改失败，无法确认已恢复；请退出游戏以清除内存修改。", error, restoreError);
            }
            throw;
        }
    }
}
