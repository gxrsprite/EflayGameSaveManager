using System.Buffers.Binary;
using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcAirJumpParameterTests
{
    private const uint Name = 1234;

    private static byte[] Candidate()
    {
        var data = new byte[0x130];
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x28), Name);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x74), 1);
        BitConverter.TryWriteBytes(data.AsSpan(0x11c), 4438.6005859375f);
        BitConverter.TryWriteBytes(data.AsSpan(0x120), 7558.09912109375f);
        BitConverter.TryWriteBytes(data.AsSpan(0x128), 4730.4140625f);
        BitConverter.TryWriteBytes(data.AsSpan(0x12c), 4730.4140625f);
        return data;
    }

    [Fact]
    public void ExpectedParameterSnapshotMatches()
    {
        Assert.True(DmcGameTrainer.MatchesAirJumpParameters(Candidate(), Name));
        Assert.False(DmcGameTrainer.MatchesAirJumpParameters(Candidate(), Name + 1));
        Assert.False(DmcGameTrainer.MatchesAirJumpParameters(Candidate().AsSpan(0, 0x12f), Name));
    }

    [Fact]
    public void RejectsPreviouslyAssumedFourBytesEarlierLayout()
    {
        var data = new byte[0x130];
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x28), Name);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x70), 1);
        BitConverter.TryWriteBytes(data.AsSpan(0x118), 4438.6005859375f);
        BitConverter.TryWriteBytes(data.AsSpan(0x11c), 7558.09912109375f);
        BitConverter.TryWriteBytes(data.AsSpan(0x124), 4730.4140625f);
        BitConverter.TryWriteBytes(data.AsSpan(0x128), 4730.4140625f);
        Assert.False(DmcGameTrainer.MatchesAirJumpParameters(data, Name));
    }

    [Fact]
    public void GravityAllowsSmallRoundingChangesButRejectsUnrelatedValues()
    {
        var data = Candidate();
        BitConverter.TryWriteBytes(data.AsSpan(0x11c), 4438.65f);
        Assert.True(DmcGameTrainer.MatchesAirJumpParameters(data, Name));
        BitConverter.TryWriteBytes(data.AsSpan(0x11c), 4439f);
        Assert.False(DmcGameTrainer.MatchesAirJumpParameters(data, Name));
        BitConverter.TryWriteBytes(data.AsSpan(0x11c), float.NaN);
        Assert.False(DmcGameTrainer.MatchesAirJumpParameters(data, Name));
    }

    [Fact]
    public void SignatureRecognizesBothToggleStatesTogether()
    {
        var data = Candidate();
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(0x74), int.MaxValue);
        foreach (var offset in new[] { 0x11c, 0x120, 0x128, 0x12c })
            BitConverter.TryWriteBytes(data.AsSpan(offset), BitConverter.ToSingle(data, offset) * 0.25f);
        Assert.True(DmcGameTrainer.MatchesAirJumpParameters(data, Name, airJumps: true, lowGravity: true));
        Assert.False(DmcGameTrainer.MatchesAirJumpParameters(data, Name, airJumps: false, lowGravity: true));
        Assert.False(DmcGameTrainer.MatchesAirJumpParameters(data, Name, airJumps: true, lowGravity: false));
    }

    [Theory]
    [InlineData(0x28)]
    [InlineData(0x2c)]
    [InlineData(0x74)]
    [InlineData(0x11f)]
    [InlineData(0x123)]
    [InlineData(0x12b)]
    [InlineData(0x12f)]
    public void ChangedIdentityOrParameterIsRejected(int offset)
    {
        var data = Candidate();
        data[offset] ^= 1;
        Assert.False(DmcGameTrainer.MatchesAirJumpParameters(data, Name));
    }
}
