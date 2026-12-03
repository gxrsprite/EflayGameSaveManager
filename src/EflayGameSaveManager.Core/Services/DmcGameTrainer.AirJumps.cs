using System.Buffers.Binary;
using System.ComponentModel;

namespace EflayGameSaveManager.Core.Services;

public sealed partial class DmcGameTrainer
{
    private uint _jumpParameters;
    private uint _jumpParametersClass;
    private uint _jumpParametersName;
    private int _originalJumpLimit;
    private uint _gravityParameters;
    private uint _gravityClass;
    private uint _gravityName;
    private float[]? _originalGravity;
    private static readonly int[] GravityOffsets = [0x11c, 0x120, 0x128, 0x12c];
    private static readonly float[] DefaultGravity = [4438.6005859375f, 7558.09912109375f, 4730.4140625f, 4730.4140625f];
    private const float LowGravityFactor = 0.25f;
    public bool AirJumpsEnabled => _jumpParameters != 0;
    public bool LowGravityEnabled => _gravityParameters != 0;

    public void SetAirJumpsEnabled(bool enabled)
    {
        EnsureAlive();
        if (!enabled) { RestoreAirJumps(); return; }
        if (_jumpParameters != 0) return;
        var (address, type, name) = FindJumpParameters();
        _jumpParameters = address; _jumpParametersClass = type; _jumpParametersName = name; _originalJumpLimit = 1;
        try
        {
            Write(_handle, checked(address + 0x74), BitConverter.GetBytes(int.MaxValue));
            if (BitConverter.ToInt32(Read(_handle, checked(address + 0x74), 4)) != int.MaxValue)
                throw new InvalidOperationException("跳跃次数上限写入后发生变化。");
        }
        catch (Exception writeError)
        {
            try { RestoreAirJumps(); }
            catch (Exception restoreError) { throw new AggregateException("跳跃上限写入失败，恢复也失败；请退出游戏以清除内存修改。", writeError, restoreError); }
            throw;
        }
    }

    private (uint Address, uint Class, uint Name) FindJumpParameters()
    {
        var name = FindNameId("DanteJumpParameters");
        var candidates = new HashSet<uint>();
        ScanPrivateMemory((baseAddress, data) =>
        {
            var span = data.AsSpan();
            for (var i = 0; i <= span.Length - 0x130; i += 4)
                if (MatchesAirJumpParameters(span.Slice(i, 0x130), name, AirJumpsEnabled, LowGravityEnabled))
                    candidates.Add(checked(baseAddress + (uint)i));
        });
        var valid = new List<(uint Address, uint Class)>();
        foreach (var candidate in candidates)
        {
            try { valid.Add((candidate, ValidateObjectClass(candidate, "DVMovementParameters_Jump"))); }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or OverflowException) { }
        }
        if (valid.Count != 1) throw new InvalidOperationException($"匹配到 {valid.Count} 个主角跳跃参数，未修改；请进入关卡后重试。");
        var (address, type) = valid[0];
        var snapshot = Read(_handle, address, 0x130);
        if (!MatchesAirJumpParameters(snapshot, name, AirJumpsEnabled, LowGravityEnabled) ||
            BitConverter.ToUInt32(snapshot, 0x30) != type ||
            (_jumpParameters != 0 && address != _jumpParameters) ||
            (_gravityParameters != 0 && address != _gravityParameters))
            throw new InvalidOperationException("跳跃参数已变化，未执行修改。");
        CheckPlayerJumpParameters(address);
        return (address, type, name);
    }

    private void CheckPlayerJumpParameters(uint jump) =>
        DmcJumpChainValidator.Check(jump, () => ReadPosition().Address,
            (address, length) => Read(_handle, address, length), ValidateObjectClass);

    internal static bool MatchesAirJumpParameters(ReadOnlySpan<byte> data, uint name, bool airJumps = false, bool lowGravity = false)
    {
        if (data.Length < 0x130 || BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(0x28, 4)) != name ||
            BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(0x2c, 4)) != 0 ||
            BinaryPrimitives.ReadInt32LittleEndian(data.Slice(0x74, 4)) != (airJumps ? int.MaxValue : 1)) return false;
        for (var i = 0; i < GravityOffsets.Length; i++)
        {
            var actual = BitConverter.ToSingle(data.Slice(GravityOffsets[i], 4));
            var expected = DefaultGravity[i] * (lowGravity ? LowGravityFactor : 1f);
            if (!float.IsFinite(actual) || MathF.Abs(actual - expected) > 0.1f) return false;
        }
        return true;
    }

    public void SetLowGravityEnabled(bool enabled)
    {
        EnsureAlive();
        if (!enabled) { RestoreLowGravity(); return; }
        if (LowGravityEnabled) return;
        var (address, type, name) = FindJumpParameters();
        var snapshot = Read(_handle, address, 0x130);
        if (!MatchesAirJumpParameters(snapshot, name, AirJumpsEnabled) || BitConverter.ToUInt32(snapshot, 0x30) != type)
            throw new InvalidOperationException("跳跃参数已变化，未执行修改。");
        var originals = GravityOffsets.Select(offset => BitConverter.ToSingle(snapshot, offset)).ToArray();
        _gravityParameters = address; _gravityClass = type; _gravityName = name; _originalGravity = originals;
        try
        {
            for (var i = 0; i < GravityOffsets.Length; i++)
                Write(_handle, checked(address + (uint)GravityOffsets[i]), BitConverter.GetBytes(originals[i] * LowGravityFactor));
            if (!MatchesAirJumpParameters(Read(_handle, address, 0x130), name, AirJumpsEnabled, true))
                throw new InvalidOperationException("低重力参数写入后发生变化。");
        }
        catch (Exception writeError)
        {
            try { RestoreLowGravity(); }
            catch (Exception restoreError) { throw new AggregateException("低重力写入失败，恢复也失败；请退出游戏以清除内存修改。", writeError, restoreError); }
            throw;
        }
    }

    private void RestoreLowGravity()
    {
        if (_gravityParameters == 0 || _originalGravity is null) return;
        var header = Read(_handle, checked(_gravityParameters + 0x28), 12);
        if (BitConverter.ToUInt32(header, 0) == _gravityName && BitConverter.ToUInt32(header, 4) == 0 &&
            BitConverter.ToUInt32(header, 8) == _gravityClass)
        {
            for (var i = 0; i < GravityOffsets.Length; i++)
            {
                var target = checked(_gravityParameters + (uint)GravityOffsets[i]);
                var current = BitConverter.ToSingle(Read(_handle, target, 4));
                if (current == _originalGravity[i] * LowGravityFactor)
                    Write(_handle, target, BitConverter.GetBytes(_originalGravity[i]));
            }
        }
        _gravityParameters = _gravityClass = _gravityName = 0; _originalGravity = null;
    }

    private void RestoreAirJumps()
    {
        if (_jumpParameters == 0) return;
        var header = Read(_handle, checked(_jumpParameters + 0x28), 12);
        if (BitConverter.ToUInt32(header, 0) == _jumpParametersName && BitConverter.ToUInt32(header, 4) == 0 &&
            BitConverter.ToUInt32(header, 8) == _jumpParametersClass &&
            BitConverter.ToInt32(Read(_handle, checked(_jumpParameters + 0x74), 4)) == int.MaxValue)
            Write(_handle, checked(_jumpParameters + 0x74), BitConverter.GetBytes(_originalJumpLimit));
        _jumpParameters = _jumpParametersClass = _jumpParametersName = 0;
    }
}
