using System.Buffers.Binary;
using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcEnemyIdentityTests
{
    [Fact]
    public void OnlyNamedEnemyClassBranchesMatch()
    {
        Assert.True(DmcGameTrainer.IsEnemyClassName(10, 0, 10, 20));
        Assert.True(DmcGameTrainer.IsEnemyClassName(20, 0, 10, 20));
        Assert.False(DmcGameTrainer.IsEnemyClassName(30, 0, 10, 20));
        Assert.False(DmcGameTrainer.IsEnemyClassName(10, 1, 10, 20));
    }

    [Fact]
    public void ReappliesSlowOnlyToFiniteNormalSpeeds()
    {
        Assert.True(DmcGameTrainer.ShouldApplyEnemySlow(1f));
        Assert.False(DmcGameTrainer.ShouldApplyEnemySlow(0.3375f));
        Assert.False(DmcGameTrainer.ShouldApplyEnemySlow(0f));
        Assert.False(DmcGameTrainer.ShouldApplyEnemySlow(float.NaN));
        Assert.False(DmcGameTrainer.ShouldApplyEnemySlow(float.PositiveInfinity));
        Assert.False(DmcGameTrainer.ShouldApplyEnemySlow(11f));
    }

    [Theory]
    [InlineData(0x28)]
    [InlineData(0x2c)]
    [InlineData(0x30)]
    [InlineData(0xd8)]
    public void ChangedIdentityPreventsRestoration(int offset)
    {
        var data = new byte[0xdc];
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x28), 12);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x2c), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x30), 100);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0xd8), 200);
        Assert.True(DmcGameTrainer.MatchesEnemyIdentity(data, 100, 12, 2, 200));
        data[offset] ^= 1;
        Assert.False(DmcGameTrainer.MatchesEnemyIdentity(data, 100, 12, 2, 200));
        Assert.False(DmcGameTrainer.MatchesEnemyIdentity(data.AsSpan(0, 0xdb), 100, 12, 2, 200));
    }
    [Fact]
    public void RestorationChecksIdentityValueAndReadback()
    {
        var data = new byte[0xdc];
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x28), 12);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x2c), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x30), 100);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0xd8), 200);
        BitConverter.GetBytes(0.3375f).CopyTo(data, 0x8c);
        int writes = 0;
        void Write(float v) { writes++; BitConverter.GetBytes(v).CopyTo(data, 0x8c); }
        DmcGameTrainer.RestoreEnemySpeed(() => data.ToArray(), Write, 100, 12, 2, 200, 2f);
        Assert.Equal(2f, BitConverter.ToSingle(data, 0x8c));
        Assert.Equal(1, writes);
        DmcGameTrainer.RestoreEnemySpeed(() => data.ToArray(), Write, 100, 12, 2, 200, 1f);
        Assert.Equal(1, writes);
        BitConverter.GetBytes(0.3375f).CopyTo(data, 0x8c);
        Assert.Throws<InvalidOperationException>(() => DmcGameTrainer.RestoreEnemySpeed(
            () => data.ToArray(), _ => { }, 100, 12, 2, 200, 2f));
        Assert.Throws<IOException>(() => DmcGameTrainer.RestoreEnemySpeed(
            () => throw new IOException(), Write, 100, 12, 2, 200, 2f));
    }

    [Fact]
    public void RepeatedSlowPreservesOriginalSpeedAndReusedAddressGetsNewRecord()
    {
        var data = new byte[0xdc];
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x28), 12);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x30), 100);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0xd8), 200);
        var first = DmcGameTrainer.CaptureEnemySpeedRecord(data, 100, 200, 1f, null);
        var repeated = DmcGameTrainer.CaptureEnemySpeedRecord(data, 100, 200, 2f, first);
        BitConverter.GetBytes(0.3375f).CopyTo(data, 0x8c);
        DmcGameTrainer.RestoreEnemySpeed(() => data.ToArray(), value => BitConverter.GetBytes(value).CopyTo(data, 0x8c),
            repeated.Class, repeated.Name, repeated.NameNumber, repeated.World, repeated.Original);
        Assert.Equal(1f, BitConverter.ToSingle(data, 0x8c));

        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x28), 13);
        var replacement = DmcGameTrainer.CaptureEnemySpeedRecord(data, 100, 200, 3f, repeated);
        Assert.Equal(13u, replacement.Name);
        Assert.Equal(3f, replacement.Original);
    }

}
