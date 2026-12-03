using System.Buffers.Binary;

namespace EflayGameSaveManager.Core.Services;

public sealed partial class DmcGameTrainer
{
    private const uint GamerProfileVtableRva = 0x022c72c0;
    private const uint ProfileAccessorRva = 0x00b2e1d0;
    private const uint GameFrameworkGlobalRva = 0x0272c328;
    private uint? _gameEngineClassName;
    private SkillFreezeBaseline? _skillFreezeBaseline;
    private sealed record SkillFreezeBaseline(uint Profile, uint ProfileName, int Total, uint Counter, uint CounterName, uint Acquired);

    public int ReadSkillPoints()
    {
        var (address, nameId) = FindGamerProfile();
        CheckGamerProfile(address, nameId);
        var current = BinaryPrimitives.ReadInt32LittleEndian(Read(_handle, checked(address + 0xf4), 4));
        if (current is < 0 or > 999999)
            throw new InvalidOperationException("技能点数据无效，请进入关卡后重试。");
        return current;
    }

    public void SetSkillPoints(int desired)
    {
        if (IsEnabled("skill_freeze"))
            throw new InvalidOperationException("请先关闭无限技能点，再设置自定义数量。");
        RequireSkillFreezeOriginal();
        SynchronizeSkillFreezeCounter();
        var (address, nameId) = FindGamerProfile();
        CheckGamerProfile(address, nameId);
        var fieldAddress = checked(address + 0xf0);
        var original = Read(_handle, fieldAddress, 16);
        var current = DmcSkillPointPlan.FromBytes(original);
        var updated = current.WithUnspent(desired);
        var bytes = updated.ToBytes();
        // AddBonusUpgradePoints also adjusts the acquired-points counter by the same delta.
        var (counter, counterName) = FindResource("UPGRADES_POINTSACQUIRED");
        CheckResourceIdentity(counter, counterName);
        var counterAddress = checked(counter + 12);
        var previousCounterBytes = Read(_handle, counterAddress, 4);
        var previousCounter = BinaryPrimitives.ReadUInt32LittleEndian(previousCounterBytes);
        var newCounter = DmcSkillPointPlan.AdjustAcquiredCounter(previousCounter, current.Total, updated.Total);
        var newCounterBytes = BitConverter.GetBytes(newCounter);
        DmcSkillPointWrite.Execute(
            () => CheckGamerProfile(address, nameId),
            () => CheckResourceIdentity(counter, counterName),
            () => Read(_handle, fieldAddress, 16),
            () => Read(_handle, counterAddress, 4),
            value => Write(_handle, fieldAddress, value),
            value => Write(_handle, counterAddress, value),
            original, bytes, previousCounterBytes, newCounterBytes);
    }

    private SkillFreezeBaseline CaptureSkillFreezeBaseline()
    {
        var (address, nameId) = FindGamerProfile();
        var fields = Read(_handle, checked(address + 0xf0), 16);
        var current = DmcSkillPointPlan.FromBytes(fields);
        _ = current.WithUnspent(current.Unspent);
        var (counter, counterName) = FindResource("UPGRADES_POINTSACQUIRED");
        var acquired = BinaryPrimitives.ReadUInt32LittleEndian(Read(_handle, checked(counter + 12), 4));
        CheckGamerProfile(address, nameId);
        CheckResourceIdentity(counter, counterName);
        if (!Read(_handle, checked(address + 0xf0), 16).AsSpan().SequenceEqual(fields) ||
            BinaryPrimitives.ReadUInt32LittleEndian(Read(_handle, checked(counter + 12), 4)) != acquired)
            throw new InvalidOperationException("技能点数据正在变化，请重试。");
        return new(address, nameId, current.Total, counter, counterName, acquired);
    }

    private void SynchronizeSkillFreezeCounter()
    {
        var baseline = _skillFreezeBaseline;
        if (baseline is null) return;
        RequireSkillFreezeOriginal();
        CheckGamerProfile(baseline.Profile, baseline.ProfileName);
        CheckResourceIdentity(baseline.Counter, baseline.CounterName);
        var fields = Read(_handle, checked(baseline.Profile + 0xf0), 16);
        var current = DmcSkillPointPlan.FromBytes(fields);
        _ = current.WithUnspent(current.Unspent);
        var counterAddress = checked(baseline.Counter + 12);
        var previous = BinaryPrimitives.ReadUInt32LittleEndian(Read(_handle, counterAddress, 4));
        var expected = DmcSkillPointPlan.PlanFreezeCounterSync(baseline.Acquired, baseline.Total, current.Total, previous);
        CheckGamerProfile(baseline.Profile, baseline.ProfileName);
        CheckResourceIdentity(baseline.Counter, baseline.CounterName);
        if (!Read(_handle, checked(baseline.Profile + 0xf0), 16).AsSpan().SequenceEqual(fields) ||
            BinaryPrimitives.ReadUInt32LittleEndian(Read(_handle, counterAddress, 4)) != previous)
            throw new InvalidOperationException("技能点数据正在变化，无法同步统计。");
        if (previous != expected)
        {
            Write(_handle, counterAddress, BitConverter.GetBytes(expected));
            CheckResourceIdentity(baseline.Counter, baseline.CounterName);
            if (BinaryPrimitives.ReadUInt32LittleEndian(Read(_handle, counterAddress, 4)) != expected)
                throw new InvalidOperationException("技能点统计同步后发生变化。");
        }
        _skillFreezeBaseline = null;
    }

    private void RequireSkillFreezeOriginal()
    {
        foreach (var id in new[] { "skill_freeze", "skill_freeze_script" })
        {
            var site = _sites[id];
            DmcPatchWrite.RequireOriginal(Read(_handle, site.Address, site.Original.Length), site.Original);
        }
    }

    private (uint Address, uint NameId) FindGamerProfile()
    {
        EnsureAlive();
        var nameId = FindNameId("DVGamerProfile");
        var address = FindCurrentProfileAddress();
        CheckGamerProfile(address, nameId);
        return (address, nameId);
    }

    private void CheckGamerProfile(uint address, uint nameId)
    {
        EnsureAlive();
        var header = Read(_handle, address, 0x30);
        if (BinaryPrimitives.ReadUInt32LittleEndian(header) != checked(_baseAddress + GamerProfileVtableRva) ||
            BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(0x28)) != nameId ||
            BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(0x2c)) != 0)
            throw new InvalidOperationException("玩家数据已变化，请重新读取后再试。");
        if (FindCurrentProfileAddress() != address)
            throw new InvalidOperationException("找到的玩家资料不属于当前游戏框架，已拒绝修改。");
    }

    private uint FindCurrentProfileAddress()
    {
        // The getter reads a relocated global, validates the framework, then loads +0x7d4.
        var accessor = Read(_handle, checked(_baseAddress + ProfileAccessorRva), 5);
        var global = checked(_baseAddress + GameFrameworkGlobalRva);
        if (!IsExpectedProfileAccessor(accessor, global))
            throw new InvalidOperationException("玩家资料访问器与预期不符，已拒绝修改。");
        var framework = BinaryPrimitives.ReadUInt32LittleEndian(Read(_handle, global, 4));
        if (framework < 0x10000 || framework > uint.MaxValue - 0x7d8)
            throw new InvalidOperationException("当前游戏框架无效，未读取玩家资料。");
        var className = _gameEngineClassName ??= FindNameId("NTGameEngine");
        ValidateObjectClass(framework, className, "NTGameEngine");
        var address = BinaryPrimitives.ReadUInt32LittleEndian(Read(_handle, checked(framework + 0x7d4), 4));
        if (address < 0x10000 || address > uint.MaxValue - 0x100)
            throw new InvalidOperationException("当前玩家资料无效，请进入关卡后重试。");
        return address;
    }

    internal static bool IsExpectedProfileAccessor(ReadOnlySpan<byte> code, uint globalAddress) =>
        code.Length >= 5 && code[0] == 0xa1 &&
        BinaryPrimitives.ReadUInt32LittleEndian(code.Slice(1, 4)) == globalAddress;

}
