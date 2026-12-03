using System.Buffers.Binary;
using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcGoldShopLayoutTests
{
    [Fact]
    public void RequiresCorrectedLayoutAndMatchingPlayer()
    {
        var data = new byte[0xe0];
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x30), 0x10000);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0xdc), 0x20000);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0xc8), 3);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0xcc), 3);
        Assert.True(DmcGameTrainer.MatchesGoldShop(data, 0x10000, 0x20000));
        Assert.False(DmcGameTrainer.MatchesGoldShop(data, 0x10000, 0x20004));
        Assert.False(DmcGameTrainer.MatchesGoldShop(data.AsSpan(0, 0xdf), 0x10000, 0x20000));
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0xcc), 4);
        Assert.False(DmcGameTrainer.MatchesGoldShop(data, 0x10000, 0x20000));
    }

    [Fact]
    public void RejectsPreviouslyAssumedFourBytesEarlierLayout()
    {
        var data = new byte[0xe0];
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x30), 0x10000);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0xd8), 0x20000);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0xc4), 3);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0xc8), 3);
        Assert.False(DmcGameTrainer.MatchesGoldShop(data, 0x10000, 0x20000));
    }
}
