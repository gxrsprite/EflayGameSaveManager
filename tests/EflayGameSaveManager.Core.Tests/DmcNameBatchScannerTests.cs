using System.Buffers.Binary;
using System.Text;
using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcNameBatchScannerTests
{
    private static void Put(byte[] data, int offset, uint id, string name)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(offset), id << 1);
        Encoding.ASCII.GetBytes(name + "\0").CopyTo(data, offset + 8);
    }

    [Fact]
    public void OneScanFindsMultipleNamesAndAllowsMissingEntries()
    {
        var memory = new byte[128];
        Put(memory, 0, 12, "VitalStar_Small");
        Put(memory, 40, 21, "Orb_Gold");
        var scanner = new DmcNameBatchScanner(["VitalStar_Small", "Orb_Gold", "Orb_GoldSpecial"]);
        scanner.Inspect(0x10000, memory);
        Assert.Equal((0x10000u, 12u), scanner.Find("VitalStar_Small"));
        Assert.Equal((0x10028u, 21u), scanner.Find("Orb_Gold"));
        Assert.Null(scanner.Find("Orb_GoldSpecial"));
    }

    [Fact]
    public void DuplicateSameIndexAcrossChunksIsAllowedButDifferentIndicesAreRejected()
    {
        var first = new byte[64]; var second = new byte[64];
        Put(first, 0, 12, "Orb_Gold"); Put(second, 0, 12, "Orb_Gold");
        var scanner = new DmcNameBatchScanner(["Orb_Gold"]);
        scanner.Inspect(0x10000, first); scanner.Inspect(0x11000, second);
        Assert.Equal((0x10000u, 12u), scanner.Find("Orb_Gold"));
        Put(second, 0, 13, "Orb_Gold"); scanner.Inspect(0x11000, second);
        Assert.Throws<InvalidOperationException>(() => scanner.Find("Orb_Gold"));
    }

    [Fact]
    public void RejectsWrongEncodingAndNonterminatedNames()
    {
        var memory = new byte[48];
        Put(memory, 0, 12, "Orb_Gold");
        memory[0] |= 1;
        var scanner = new DmcNameBatchScanner(["Orb_Gold"]);
        scanner.Inspect(0x10000, memory);
        Assert.Null(scanner.Find("Orb_Gold"));
        memory[0] &= 0xfe; memory[8 + "Orb_Gold".Length] = 1;
        scanner.Inspect(0x10000, memory);
        Assert.Null(scanner.Find("Orb_Gold"));
    }
}
