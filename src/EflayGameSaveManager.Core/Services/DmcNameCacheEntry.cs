using System.Buffers.Binary;

namespace EflayGameSaveManager.Core.Services;

internal static class DmcNameCacheEntry
{
    internal static bool Matches(ReadOnlySpan<byte> entry, ReadOnlySpan<byte> name, uint id)
    {
        if (entry.Length != 8 + name.Length || id == 0 || id >= 0x800000) return false;
        return BinaryPrimitives.ReadUInt32LittleEndian(entry) == id << 1 && entry[8..].SequenceEqual(name);
    }
}
