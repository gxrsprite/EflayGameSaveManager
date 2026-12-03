using System.Buffers.Binary;
using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcTrainerDefinitionsTests
{
    [Fact]
    public void SignatureScannerSupportsWildcardsAndFindsOverlaps()
    {
        byte[] data = [0x8b, 0x01, 0x8b, 0x02, 0x8b];
        Assert.Equal(new[] { 0, 2 }, DmcTrainerDefinitions.FindMatches(data, "8B ?? 8B"));
        Assert.Empty(DmcTrainerDefinitions.FindMatches(data, "8B FF"));
        Assert.Throws<ArgumentException>(() => DmcTrainerDefinitions.FindMatches(data, "?? ??"));
    }

    [Theory]
    [InlineData(0x00400000u, 0x01000000u, 6)]
    [InlineData(0xf0000000u, 0x00400000u, 7)]
    public void RelativeJumpReachesItsTargetAcross32BitWrap(uint from, uint to, int length)
    {
        var bytes = DmcTrainerDefinitions.CreateJump(from, to, length);
        Assert.Equal(0xe9, bytes[0]);
        Assert.Equal(to, unchecked(from + 5 + BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(1))));
        Assert.All(bytes.Skip(5), b => Assert.Equal(0x90, b));
    }

    [Fact]
    public void PositionInstructionMustStillBeTheExpectedAbsoluteLoad()
    {
        byte[] instruction = [0x8b, 0x0d, 0x78, 0x56, 0x34, 0x12];
        Assert.Equal(0x12345678u, DmcGameTrainer.DecodePositionInstruction(instruction, 0x12345678u));
        Assert.Throws<InvalidOperationException>(() => DmcGameTrainer.DecodePositionInstruction(instruction.AsSpan(0, 5), 0x12345678u));
        Assert.Throws<InvalidOperationException>(() => DmcGameTrainer.DecodePositionInstruction(instruction, 0x12345679u));
        instruction[0] = 0xe9;
        Assert.Throws<InvalidOperationException>(() => DmcGameTrainer.DecodePositionInstruction(instruction, 0x12345678u));
    }

    [Fact]
    public void EachBodyPreservesTheCompleteOverwrittenInstructions()
    {
        Assert.Equal(DmcTrainerDefinitions.All.Count, DmcTrainerDefinitions.All.Select(p => p.Id).Distinct().Count());
        foreach (var patch in DmcTrainerDefinitions.All)
        {
            var original = DmcTrainerDefinitions.ParseBytes(patch.Original);
            var body = DmcTrainerDefinitions.ParseBytes(patch.Body);
            Assert.True(original.Length >= 5, patch.Id);
            Assert.True(body.AsSpan().IndexOf(original) >= 0, patch.Id);
            Assert.Single(DmcTrainerDefinitions.FindMatches(original, patch.Original));
        }
    }
    [Fact]
    public void SkillFreezeCoversNativeAndScriptAccessorsWithSameBody()
    {
        var native = DmcTrainerDefinitions.All.Single(p => p.Id == "skill_freeze");
        var script = DmcTrainerDefinitions.All.Single(p => p.Id == "skill_freeze_script");
        Assert.Equal(native.Original, script.Original);
        Assert.Equal(native.Body, script.Body);
        Assert.NotEqual(native.Pattern, script.Pattern);
    }
    [Fact]
    public void RedOrbPatchEmbedsCurrentCounterIdentity()
    {
        var body = DmcTrainerDefinitions.CreateRedOrbBody(0x11223344, 0x55667788, 0x12345678);
        Assert.Equal(0x11223344u, BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(1, 4)));
        Assert.Equal(0x55667788u, BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(9, 4)));
        Assert.Equal(0x12345678u, BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(18, 4)));
        Assert.Equal(new byte[] { 0x03, 0x48, 0x0c, 0x83, 0xf9, 0xff }, body[^6..]);
        Assert.NotEqual(body, DmcTrainerDefinitions.CreateRedOrbBody(0x11223348, 0x55667788, 0x12345678));
    }
    [Fact]
    public void ConsumablesPatchRejectsEmptyDuplicateOrExcessTargets()
    {
        Assert.Throws<ArgumentException>(() => DmcTrainerDefinitions.CreateConsumablesBody(0x400000, []));
        Assert.Throws<ArgumentException>(() => DmcTrainerDefinitions.CreateConsumablesBody(0x400000, [(0x200000, 1), (0x200000, 2)]));
        var many = Enumerable.Range(0, 7).Select(i => ((uint)(0x200000 + i * 4096), (uint)i)).ToArray();
        Assert.Throws<ArgumentException>(() => DmcTrainerDefinitions.CreateConsumablesBody(0x400000, many));
        var body = DmcTrainerDefinitions.CreateConsumablesBody(0x400000, [(0x200000, 123)]);
        Assert.Equal(new byte[] { 0x8b, 0x48, 0x0c, 0x85, 0xc9 }, body[^5..]);
    }
    [Fact]
    public void OneHitPatchEmbedsPlayerClassAndBranchesToOriginalInstruction()
    {
        var body = DmcTrainerDefinitions.CreateOneHitBody(0x12345678);
        Assert.Equal(new byte[] { 0x81, 0x7e, 0x30 }, body[..3]);
        Assert.Equal(0x12345678u, BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(3, 4)));
        Assert.Equal(0x74, body[7]);
        var original = DmcTrainerDefinitions.ParseBytes(DmcTrainerDefinitions.All.Single(p => p.Id == "one_hit").Original);
        Assert.Equal(body.Length - original.Length, 9 + body[8]);
        Assert.Equal(original, body[^original.Length..]);
    }
}
