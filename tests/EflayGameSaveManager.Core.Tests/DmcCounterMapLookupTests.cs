using System.Buffers.Binary;
using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcCounterMapLookupTests
{
    private const uint Map = 0x10000, Entries = 0x20000, Buckets = 0x30000, Bits = 0x40000;
    private readonly byte[] _map = new byte[0x3c];
    private readonly byte[] _entries = new byte[40];
    private readonly byte[] _buckets = new byte[16];
    private readonly byte[] _bits = new byte[4];

    public DmcCounterMapLookupTests()
    {
        BinaryPrimitives.WriteUInt32LittleEndian(_map, Entries);
        BinaryPrimitives.WriteInt32LittleEndian(_map.AsSpan(4), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(_map.AsSpan(0x0c), 3);
        BinaryPrimitives.WriteInt32LittleEndian(_map.AsSpan(0x20), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(_map.AsSpan(0x34), Buckets);
        BinaryPrimitives.WriteUInt32LittleEndian(_map.AsSpan(0x38), 4);
        for (var i = 0; i < 4; i++) BinaryPrimitives.WriteInt32LittleEndian(_buckets.AsSpan(i * 4), -1);
    }

    private byte[] Read(uint address, int length)
    {
        foreach (var (start, bytes) in new[] { (Map, _map), (Entries, _entries), (Buckets, _buckets), (Bits, _bits) })
        {
            if (address >= start && (ulong)address + (uint)length <= (ulong)start + (uint)bytes.Length)
                return bytes.AsSpan((int)(address - start), length).ToArray();
        }
        throw new InvalidOperationException("invalid test read");
    }

    [Fact]
    public void FollowsHashCollisionAndReturnsTheMatchedCounter()
    {
        BinaryPrimitives.WriteInt32LittleEndian(_buckets.AsSpan(4), 0);
        BinaryPrimitives.WriteUInt32LittleEndian(_entries, 5);
        BinaryPrimitives.WriteInt32LittleEndian(_entries.AsSpan(12), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(_entries.AsSpan(20), 9);
        BinaryPrimitives.WriteUInt32LittleEndian(_entries.AsSpan(28), 0x41000);
        BinaryPrimitives.WriteInt32LittleEndian(_entries.AsSpan(32), -1);
        Assert.Equal(0x41000u, DmcCounterMapLookup.Find(Map, 9, Read));
    }

    [Fact]
    public void UsesInlineBucketAndRejectsDifferentNameNumber()
    {
        BinaryPrimitives.WriteUInt32LittleEndian(_map.AsSpan(0x34), 0);
        BinaryPrimitives.WriteUInt32LittleEndian(_map.AsSpan(0x38), 1);
        BinaryPrimitives.WriteInt32LittleEndian(_map.AsSpan(0x30), 0);
        BinaryPrimitives.WriteUInt32LittleEndian(_entries, 9);
        BinaryPrimitives.WriteUInt32LittleEndian(_entries.AsSpan(4), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(_entries.AsSpan(8), 0x41000);
        BinaryPrimitives.WriteInt32LittleEndian(_entries.AsSpan(12), -1);
        Assert.Throws<InvalidOperationException>(() => DmcCounterMapLookup.Find(Map, 9, Read));
        BinaryPrimitives.WriteUInt32LittleEndian(_entries.AsSpan(4), 0);
        Assert.Equal(0x41000u, DmcCounterMapLookup.Find(Map, 9, Read));
    }

    [Fact]
    public void RejectsCyclesAndInvalidHashLayouts()
    {
        BinaryPrimitives.WriteInt32LittleEndian(_buckets.AsSpan(4), 0);
        BinaryPrimitives.WriteInt32LittleEndian(_entries.AsSpan(12), 0);
        Assert.Throws<InvalidOperationException>(() => DmcCounterMapLookup.Find(Map, 9, Read));
        BinaryPrimitives.WriteUInt32LittleEndian(_map.AsSpan(0x38), 3);
        Assert.Throws<InvalidOperationException>(() => DmcCounterMapLookup.Find(Map, 9, Read));
    }

    [Fact]
    public void RejectsOutOfBoundsNodesAndInvalidInlineBucketCount()
    {
        BinaryPrimitives.WriteInt32LittleEndian(_buckets.AsSpan(4), 2);
        Assert.Throws<InvalidOperationException>(() => DmcCounterMapLookup.Find(Map, 9, Read));
        BinaryPrimitives.WriteUInt32LittleEndian(_map.AsSpan(0x34), 0);
        Assert.Throws<InvalidOperationException>(() => DmcCounterMapLookup.Find(Map, 9, Read));
    }

    [Fact]
    public void RejectsFreeSlotsEvenWhenTheNameMatches()
    {
        BinaryPrimitives.WriteInt32LittleEndian(_buckets.AsSpan(4), 0);
        BinaryPrimitives.WriteUInt32LittleEndian(_entries, 9);
        BinaryPrimitives.WriteUInt32LittleEndian(_entries.AsSpan(8), 0x41000);
        BinaryPrimitives.WriteInt32LittleEndian(_entries.AsSpan(12), -1);
        BinaryPrimitives.WriteUInt32LittleEndian(_map.AsSpan(0x0c), 2);
        Assert.Throws<InvalidOperationException>(() => DmcCounterMapLookup.Find(Map, 9, Read));
    }

    [Fact]
    public void SupportsExternalAllocationBits()
    {
        BinaryPrimitives.WriteUInt32LittleEndian(_map.AsSpan(0x1c), Bits);
        BinaryPrimitives.WriteUInt32LittleEndian(_bits, 1);
        BinaryPrimitives.WriteInt32LittleEndian(_buckets.AsSpan(4), 0);
        BinaryPrimitives.WriteUInt32LittleEndian(_entries, 9);
        BinaryPrimitives.WriteUInt32LittleEndian(_entries.AsSpan(8), 0x41000);
        BinaryPrimitives.WriteInt32LittleEndian(_entries.AsSpan(12), -1);
        Assert.Equal(0x41000u, DmcCounterMapLookup.Find(Map, 9, Read));
        BinaryPrimitives.WriteUInt32LittleEndian(_bits, 0);
        Assert.Throws<InvalidOperationException>(() => DmcCounterMapLookup.Find(Map, 9, Read));
    }

    [Fact]
    public void EmptyBucketDoesNotReturnAnUnrelatedObject()
    {
        Assert.Throws<InvalidOperationException>(() => DmcCounterMapLookup.Find(Map, 9, Read));
        Assert.False(DmcCounterMapLookup.TryFind(Map, 9, Read, out var missing));
        Assert.Equal(0u, missing);
        BinaryPrimitives.WriteUInt32LittleEndian(_map.AsSpan(0x38), 3);
        Assert.Throws<InvalidOperationException>(() => DmcCounterMapLookup.TryFind(Map, 9, Read, out _));
    }
}
