using System.Buffers.Binary;
using System.Text;
using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcNameCacheEntryTests
{
    [Fact]
    public void CachedEntryRequiresOriginalIndexAndNullTerminatedName()
    {
        var name = Encoding.ASCII.GetBytes("Orb_Red\0");
        var bytes = new byte[8 + name.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, 246);
        name.CopyTo(bytes, 8);
        Assert.True(DmcNameCacheEntry.Matches(bytes, name, 123));
        Assert.False(DmcNameCacheEntry.Matches(bytes, name, 124));
        Assert.False(DmcNameCacheEntry.Matches(bytes.AsSpan(0, bytes.Length - 1), name, 123));
        bytes[^1] = 1;
        Assert.False(DmcNameCacheEntry.Matches(bytes, name, 123));
        bytes[^1] = 0;
        bytes[0] |= 1;
        Assert.False(DmcNameCacheEntry.Matches(bytes, name, 123));
    }
}
