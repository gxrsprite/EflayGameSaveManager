using System.Buffers.Binary;
using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public sealed class DmcJumpChainValidatorTests
{
    private const uint Player = 0x20000, Movement = 0x30000, Normal = 0x40000,
        Demon = 0x41000, Angel = 0x42000, Jump = 0x50000;
    private const uint PlayerClass = 0x60000, MovementClass = 0x61000, ModeClass = 0x62000;
    private readonly Dictionary<uint, byte[]> _memory = [];

    public DmcJumpChainValidatorTests()
    {
        Put(Player + 0x30, PlayerClass); Put(Player + 0xfe4, Movement);
        Put(Movement + 0x30, MovementClass); Put(Movement + 0xdc, Normal);
        Put(Movement + 0x174, Demon, Angel);
        foreach (var mode in new[] { Normal, Demon, Angel })
        {
            Put(mode + 0x30, ModeClass); Put(mode + 0x50, Jump);
        }
    }

    private void Put(uint address, params uint[] values)
    {
        var bytes = new byte[values.Length * 4];
        for (var i = 0; i < values.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4), values[i]);
        _memory[address] = bytes;
    }

    private byte[] Read(uint address, int length)
    {
        var data = _memory[address];
        Assert.Equal(length, data.Length);
        return data.ToArray();
    }

    private static uint Validate(uint address, string type) => (address, type) switch
    {
        (Player, "DVPawn_Dante") => PlayerClass,
        (Movement, "DVMovementParameters_Dante") => MovementClass,
        (Normal or Demon or Angel, "DVMovementParameters_PlayMode") => ModeClass,
        _ => throw new InvalidOperationException("Wrong object class")
    };

    [Fact]
    public void AcceptsThreeModesLinkedToTheSameJumpObject() =>
        DmcJumpChainValidator.Check(Jump, () => Player + 0x50, Read, Validate);

    [Fact]
    public void RejectsMissingOrDifferentMode()
    {
        Put(Angel + 0x50, Jump + 4);
        Assert.Throws<InvalidOperationException>(() => DmcJumpChainValidator.Check(Jump, () => Player + 0x50, Read, Validate));
        Put(Movement + 0x174, Demon, 0);
        Assert.Throws<InvalidOperationException>(() => DmcJumpChainValidator.Check(Jump, () => Player + 0x50, Read, Validate));
    }

    [Fact]
    public void RejectsPlayerOrModeChangesDuringValidation()
    {
        var positions = 0;
        Assert.Throws<InvalidOperationException>(() => DmcJumpChainValidator.Check(Jump,
            () => ++positions == 1 ? Player + 0x50 : Player + 0x54, Read, Validate));
        var modeReads = 0;
        byte[] ChangingRead(uint address, int length)
        {
            if (address == Normal + 0x50 && ++modeReads == 2) return BitConverter.GetBytes(Jump + 4);
            return Read(address, length);
        }
        Assert.Throws<InvalidOperationException>(() => DmcJumpChainValidator.Check(Jump, () => Player + 0x50, ChangingRead, Validate));
    }
}
