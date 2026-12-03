namespace EflayGameSaveManager.Core.Services;

// Coordinates two independently writable game objects; this is not an atomic transaction.
internal static class DmcSkillPointWrite
{
    internal static void Execute(Action checkProfile, Action checkCounter,
        Func<byte[]> readProfile, Func<byte[]> readCounter,
        Action<byte[]> writeProfile, Action<byte[]> writeCounter,
        byte[] oldProfile, byte[] newProfile, byte[] oldCounter, byte[] newCounter)
    {
        void CheckBoth() { checkProfile(); checkCounter(); }
        bool Matches(Func<byte[]> read, byte[] expected) => read().AsSpan().SequenceEqual(expected);
        CheckBoth();
        if (!Matches(readProfile, oldProfile) || !Matches(readCounter, oldCounter))
            throw new InvalidOperationException("技能点数据正在变化，请重试。");

        var counterAttempted = false;
        var profileAttempted = false;
        try
        {
            counterAttempted = true;
            writeCounter(newCounter);
            CheckBoth();
            if (!Matches(readProfile, oldProfile) || !Matches(readCounter, newCounter))
                throw new InvalidOperationException("技能点数据正在变化，请重试。");
            profileAttempted = true;
            writeProfile(newProfile);
            CheckBoth();
            if (!Matches(readProfile, newProfile) || !Matches(readCounter, newCounter))
                throw new InvalidOperationException("技能点写入后校验失败；游戏可能已重新计算点数。");
        }
        catch (Exception error)
        {
            var failures = new List<Exception>();
            void Restore(Action check, Func<byte[]> read, Action<byte[]> write, byte[] before, byte[] after, string name)
            {
                try
                {
                    check();
                    var actual = read();
                    if (actual.AsSpan().SequenceEqual(after))
                    {
                        write(before);
                        check();
                        if (!Matches(read, before))
                            failures.Add(new InvalidOperationException($"{name}回滚后校验失败。"));
                    }
                    else if (!actual.AsSpan().SequenceEqual(before))
                        failures.Add(new InvalidOperationException($"{name}在回滚前发生变化，未覆盖其内容。"));
                }
                catch (Exception ex) { failures.Add(ex); }
            }
            if (profileAttempted) Restore(checkProfile, readProfile, writeProfile, oldProfile, newProfile, "玩家资料");
            if (counterAttempted) Restore(checkCounter, readCounter, writeCounter, oldCounter, newCounter, "点数统计");
            if (failures.Count != 0)
            {
                failures.Insert(0, error);
                throw new AggregateException("技能点修改失败，部分数据无法安全恢复；请检查游戏数据。", failures);
            }
            throw;
        }
    }
}
