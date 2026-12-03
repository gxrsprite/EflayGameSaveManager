using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace EflayGameSaveManager.Core.Services;

public sealed partial class DmcGameTrainer
{
    // The verified resource objects use the same vtable and an Unreal name index.
    // Resolve both at runtime; absolute heap addresses and name indices change per run.
    private const uint ResourceVtableRva = 0x020F31D0;
    private const uint CounterMapRva = 0x02753F6C;
    private readonly ConcurrentDictionary<string, (uint Address, uint Id)> _nameCache = new(StringComparer.Ordinal);
    private const int ScanChunkSize = 1024 * 1024;
    private const int ScanChunkOverlap = 0x130; // Covers the largest object signature, aligned to four bytes.

    public uint ReadRedOrbs() => ReadResource("Orb_Red");
    public uint ReadGoldOrbs() => ReadResource("Orb_Gold");
    public uint ReadSpecialGoldOrbs() => ReadResource("Orb_GoldSpecial");

    public void SetGoldOrbs(uint value) => SetGoldResource("Orb_Gold", value);
    public void SetSpecialGoldOrbs(uint value) => SetGoldResource("Orb_GoldSpecial", value);

    public uint ReadKeyCount(DmcKeyType type) => ReadResource(KeyResourceName(type));
    public void SetKeyCount(DmcKeyType type, uint value)
    {
        if (value > 999) throw new ArgumentOutOfRangeException(nameof(value), "钥匙数量应在 0 到 999 之间。");
        WriteResource(KeyResourceName(type), value);
    }

    public uint ReadItemCount(DmcItemType type) => ReadResource(ItemResourceName(type));

    public void SetItemCount(DmcItemType type, uint value)
    {
        if (value > 999) throw new ArgumentOutOfRangeException(nameof(value), "道具数量应在 0 到 999 之间。");
        WriteResource(ItemResourceName(type), value);
    }

    internal static string ItemResourceName(DmcItemType type) => type switch
    {
        DmcItemType.BlueOrbFragment => "OrbFragment_Blue",
        DmcItemType.PurpleOrbFragment => "OrbFragment_Purple",
        DmcItemType.SmallVitalStar => "VitalStar_Small",
        DmcItemType.LargeVitalStar => "VitalStar_Large",
        DmcItemType.SmallDevilStar => "DevilTriggerStar_Small",
        DmcItemType.LargeDevilStar => "DevilTriggerStar_Large",
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    private static string KeyResourceName(DmcKeyType type) => type switch
    {
        DmcKeyType.Bronze => "MundusKeyBronze",
        DmcKeyType.Silver => "MundusKeySilver",
        DmcKeyType.Gold => "MundusKeyGold",
        DmcKeyType.Ivory => "MundusKeyIvory",
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    private void SetGoldResource(string name, uint value)
    {
        if (value > 999) throw new ArgumentOutOfRangeException(nameof(value), "金魔魂石数量应在 0 到 999 之间。");
        WriteResource(name, value);
    }

    public void SetRedOrbs(uint value)
    {
        if (value > 999999) throw new ArgumentOutOfRangeException(nameof(value), "红魂数量应在 0 到 999999 之间。");
        WriteResource("Orb_Red", value);
    }

    private uint ReadResource(string name)
    {
        EnsureAlive();
        var (address, nameId) = FindResource(name);
        CheckResourceIdentity(address, nameId);
        return BinaryPrimitives.ReadUInt32LittleEndian(Read(_handle, address + 12, 4));
    }

    private void WriteResource(string name, uint value)
    {
        EnsureAlive();
        var (address, nameId) = FindResource(name);
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        var valueAddress = checked(address + 12);
        DmcResourceWrite.Execute(() => CheckResourceIdentity(address, nameId),
            () => Read(_handle, valueAddress, 4),
            updated => Write(_handle, valueAddress, updated), bytes);
    }

    private void CheckResourceIdentity(uint address, uint nameId)
    {
        var header = Read(_handle, address, 12);
        if (BinaryPrimitives.ReadUInt32LittleEndian(header) != checked(_baseAddress + ResourceVtableRva) ||
            BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4)) != nameId ||
            BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8)) != 0)
            throw new InvalidOperationException("资源对象已变化，请重新读取后再试。");
        var mapAddress = checked(_baseAddress + CounterMapRva);
        var mapped = DmcCounterMapLookup.Find(mapAddress, nameId, (address, length) => Read(_handle, address, length));
        if (mapped != address)
            throw new InvalidOperationException("资源对象与游戏统计表不一致，已拒绝修改。");
    }

    private (uint Address, uint NameId) FindResource(string name) => TryFindResource(name) ??
        throw new InvalidOperationException($"游戏统计表中没有资源 {name} 的计数器，请进入关卡后重试。");

    private (uint Address, uint NameId)? TryFindResource(string name) => TryFindResource(name, TryFindNameId(name));

    private (uint Address, uint NameId)? TryFindResource(string name, uint? nameId)
    {
        if (nameId is null) return null;
        if (!DmcCounterMapLookup.TryFind(checked(_baseAddress + CounterMapRva), nameId.Value,
            (candidate, length) => Read(_handle, candidate, length), out var address)) return null;
        if (address < 0x10000 || address > uint.MaxValue - 16)
            throw new InvalidOperationException($"资源 {name} 的统计表指针无效，已拒绝修改。");
        CheckResourceIdentity(address, nameId.Value);
        return (address, nameId.Value);
    }

    private uint FindNameId(string name) => TryFindNameId(name) ??
        throw new InvalidOperationException($"未能定位资源名称 {name}，请进入关卡后重试。");

    private uint? TryFindNameId(string name) => FindNameIds([name])[name];

    private Dictionary<string, uint?> FindNameIds(IEnumerable<string> names)
    {
        var result = new Dictionary<string, uint?>(StringComparer.Ordinal);
        var pending = new List<string>();
        foreach (var name in names.Distinct(StringComparer.Ordinal))
        {
            var needle = Encoding.ASCII.GetBytes(name + "\0");
            if (_nameCache.TryGetValue(name, out var cached))
            {
                try
                {
                    if (DmcNameCacheEntry.Matches(Read(_handle, cached.Address, checked(8 + needle.Length)), needle, cached.Id))
                    {
                        result[name] = cached.Id;
                        continue;
                    }
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or OverflowException) { }
                _nameCache.TryRemove(name, out _);
            }
            pending.Add(name);
        }
        if (pending.Count == 0) return result;
        var scanner = new DmcNameBatchScanner(pending);
        ScanPrivateMemory(scanner.Inspect);
        foreach (var name in pending)
        {
            var found = scanner.Find(name);
            if (found is null) { result[name] = null; continue; }
            var needle = Encoding.ASCII.GetBytes(name + "\0");
            var entry = Read(_handle, found.Value.Address, checked(8 + needle.Length));
            if (!DmcNameCacheEntry.Matches(entry, needle, found.Value.Id))
                throw new InvalidOperationException($"资源名称 {name} 已变化，请重试。");
            _nameCache[name] = found.Value;
            result[name] = found.Value.Id;
        }
        return result;
    }

    private void ScanPrivateMemory(Action<uint, byte[]> inspect)
    {
        ulong address = 0;
        while (address < 0x80000000 && VirtualQueryEx(_handle, (IntPtr)(long)address, out var info, (nuint)Marshal.SizeOf<MemoryInfo>()) != 0)
        {
            var regionStart = (ulong)info.BaseAddress.ToInt64();
            var regionEnd = regionStart + (ulong)info.RegionSize;
            if (regionEnd <= address) break;
            address = regionEnd;
            if (info.State != 0x1000 || info.Type != 0x20000 || (info.Protect & 0x101) != 0 || (info.Protect & 0xee) == 0) continue;
            for (var cursor = regionStart; cursor < regionEnd;)
            {
                var count = (int)Math.Min((ulong)ScanChunkSize, regionEnd - cursor);
                var buffer = new byte[count];
                if (ReadProcessMemory(_handle, (IntPtr)(long)cursor, buffer, (nuint)count, out var read) && read == (nuint)count)
                    inspect((uint)cursor, buffer);
                if (count <= ScanChunkOverlap) break;
                cursor += (uint)(count - ScanChunkOverlap);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryInfo
    {
        public IntPtr BaseAddress;
        public IntPtr AllocationBase;
        public uint AllocationProtect;
        public ushort PartitionId;
        public nuint RegionSize;
        public uint State;
        public uint Protect;
        public uint Type;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nuint VirtualQueryEx(SafeProcessHandle process, IntPtr address, out MemoryInfo info, nuint length);
}

public enum DmcKeyType { Bronze, Silver, Gold, Ivory }

public enum DmcItemType { BlueOrbFragment, PurpleOrbFragment, SmallVitalStar, LargeVitalStar, SmallDevilStar, LargeDevilStar }
