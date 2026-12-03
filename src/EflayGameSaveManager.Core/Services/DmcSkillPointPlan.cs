using System.Buffers.Binary;

namespace EflayGameSaveManager.Core.Services;

/// <summary>Calculates the coordinated counters used by the game's bonus-point operation.</summary>
public readonly record struct DmcSkillPointPlan(int Total, int Unspent, int FromExperience, int FromOther)
{
    internal static DmcSkillPointPlan FromBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != 16) throw new ArgumentException("技能点资料长度无效。", nameof(bytes));
        return new(BinaryPrimitives.ReadInt32LittleEndian(bytes),
            BinaryPrimitives.ReadInt32LittleEndian(bytes[4..]),
            BinaryPrimitives.ReadInt32LittleEndian(bytes[8..]),
            BinaryPrimitives.ReadInt32LittleEndian(bytes[12..]));
    }

    internal byte[] ToBytes()
    {
        var bytes = new byte[16];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, Total);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4), Unspent);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(8), FromExperience);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), FromOther);
        return bytes;
    }

    public DmcSkillPointPlan WithUnspent(int desired)
    {
        if (desired is < 0 or > 999999)
            throw new ArgumentOutOfRangeException(nameof(desired), "技能点数量应在 0 到 999999 之间。");
        if (Total < 0 || Unspent < 0 || Unspent > Total || FromExperience < 0 ||
            (long)FromExperience + FromOther != Total)
            throw new InvalidOperationException("技能点数据不一致，未执行修改。");

        long delta = (long)desired - Unspent;
        long total = Total + delta;
        long other = FromOther + delta;
        if (total > int.MaxValue || other < int.MinValue || other > int.MaxValue)
            throw new InvalidOperationException("该数量会使技能点总数或来源超出范围。");
        return new((int)total, desired, FromExperience, (int)other);
    }
    internal static uint PlanFreezeCounterSync(uint baselineAcquired, int baselineTotal, int currentTotal, uint currentAcquired)
    {
        var expected = AdjustAcquiredCounter(baselineAcquired, baselineTotal, currentTotal);
        // The hook only adds points. A falling counter or total implies another operation
        // has changed the accounting, so the baseline cannot safely explain it.
        if (currentTotal < baselineTotal || currentAcquired < baselineAcquired || currentAcquired > expected)
            throw new InvalidOperationException("技能点统计与启用前记录不一致，未自动同步；请检查游戏数据。");
        return expected;
    }

    internal static uint AdjustAcquiredCounter(uint acquired, int oldTotal, int newTotal)
    {
        var value = (long)acquired + ((long)newTotal - oldTotal);
        if (value < 0 || value > uint.MaxValue)
            throw new InvalidOperationException("技能点统计数量超出范围，未执行修改。");
        return (uint)value;
    }

}
