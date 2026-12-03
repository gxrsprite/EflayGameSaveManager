using System.Buffers.Binary;

namespace EflayGameSaveManager.Core.Services;

// Layout follows the supported game's Counter_Get lookup; all addresses are 32-bit target addresses.
internal static class DmcCounterMapLookup
{
    internal static uint Find(uint mapAddress, uint nameId, Func<uint, int, byte[]> read) =>
        TryFind(mapAddress, nameId, read, out var result)
            ? result
            : throw new InvalidOperationException("游戏统计表中没有对应计数器，已拒绝修改。");

    internal static bool TryFind(uint mapAddress, uint nameId, Func<uint, int, byte[]> read, out uint result)
    {
        var map = read(mapAddress, 0x3c);
        if (map.Length != 0x3c) throw new InvalidOperationException("统计表读取不完整。");
        var entries = BinaryPrimitives.ReadUInt32LittleEndian(map);
        var entryCount = BinaryPrimitives.ReadInt32LittleEndian(map.AsSpan(4));
        var bitPointer = BinaryPrimitives.ReadUInt32LittleEndian(map.AsSpan(0x1c));
        var bitCount = BinaryPrimitives.ReadInt32LittleEndian(map.AsSpan(0x20));
        var inlineBucket = checked(mapAddress + 0x30);
        var bucketPointer = BinaryPrimitives.ReadUInt32LittleEndian(map.AsSpan(0x34));
        var buckets = bucketPointer == 0 ? inlineBucket : bucketPointer;
        var bucketCount = BinaryPrimitives.ReadUInt32LittleEndian(map.AsSpan(0x38));
        if (entries < 0x10000 || buckets < 0x10000 || entryCount <= 0 || entryCount > 1_000_000 ||
            bitCount < entryCount || bitCount > 1_000_000 || (bitPointer == 0 && bitCount > 128) ||
            (bitPointer != 0 && bitPointer < 0x10000) ||
            bucketCount == 0 || bucketCount > 1_048_576 || (bucketPointer == 0 && bucketCount != 1) ||
            (bucketCount & (bucketCount - 1)) != 0)
            throw new InvalidOperationException("游戏统计表尚未初始化或布局不符。");
        var bucketAddress = checked(buckets + (nameId & (bucketCount - 1)) * 4);
        var index = BinaryPrimitives.ReadInt32LittleEndian(read(bucketAddress, 4));
        var visited = new HashSet<int>();
        while (index != -1)
        {
            if (index < 0 || index >= entryCount || !visited.Add(index) || visited.Count > 100_000)
                throw new InvalidOperationException("游戏统计表索引无效，已拒绝修改。");
            var wordOffset = (uint)(index / 32) * 4;
            var bitsAddress = bitPointer == 0 ? checked(mapAddress + 0x0c + wordOffset) : checked(bitPointer + wordOffset);
            var allocatedBits = BinaryPrimitives.ReadUInt32LittleEndian(read(bitsAddress, 4));
            if ((allocatedBits & (1u << (index & 31))) == 0)
                throw new InvalidOperationException("游戏统计表引用了已释放的槽位，已拒绝修改。");
            var node = read(checked(entries + (uint)index * 20), 16);
            if (node.Length != 16) throw new InvalidOperationException("游戏统计表节点读取不完整。");
            if (BinaryPrimitives.ReadUInt32LittleEndian(node) == nameId &&
                BinaryPrimitives.ReadUInt32LittleEndian(node.AsSpan(4)) == 0)
            {
                result = BinaryPrimitives.ReadUInt32LittleEndian(node.AsSpan(8));
                return true;
            }
            index = BinaryPrimitives.ReadInt32LittleEndian(node.AsSpan(12));
        }
        result = 0;
        return false;
    }
}
