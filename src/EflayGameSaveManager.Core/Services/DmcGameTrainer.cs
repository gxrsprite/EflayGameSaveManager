using System.ComponentModel;
using System.Diagnostics;
using System.Reflection.PortableExecutable;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;

namespace EflayGameSaveManager.Core.Services;

/// <summary>Owns reversible in-memory DmC code patches for one running game process.</summary>
public sealed partial class DmcGameTrainer : IDisposable
{
    public const string SupportedSha256 = "C36516FDFC927A062DE6676745D6419DEFD20F0E1453D30512C944A62ED5B409";
    private readonly Process _process;
    private readonly SafeProcessHandle _handle;
    private readonly uint _baseAddress;
    private readonly Dictionary<string, Site> _sites;
    private readonly uint _positionInstruction;
    private readonly uint _positionGlobal;
    private Position? _savedPosition;
    private Position? _undoPosition;
    private uint _speedAddress;
    private uint _speedClass;
    private float _originalSpeed;
    private float _appliedSpeed;
    private uint _worldAddress;
    private uint _worldClass;
    private float _originalWorldSpeed;
    private sealed record Position(uint Address, float X, float Y, float Z);
    private bool _autoHealth;
    private int _consumableTargetCount;
    public int ConsumableTargetCount => _consumableTargetCount;
    private bool _disposed;

    private sealed class Site(DmcTrainerDefinitions.Patch definition, uint address, byte[] original)
    {
        public DmcTrainerDefinitions.Patch Definition { get; } = definition;
        public uint Address { get; } = address;
        public byte[] Original { get; } = original;
        public uint Trampoline { get; set; }
        public byte[]? Jump { get; set; }
        public bool Enabled { get; set; }
    }

    private DmcGameTrainer(Process process, SafeProcessHandle handle, uint baseAddress, Dictionary<string, Site> sites, uint positionInstruction, uint positionGlobal)
    { _process = process; _handle = handle; _baseAddress = baseAddress; _sites = sites; _positionInstruction = positionInstruction; _positionGlobal = positionGlobal; }

    public int ProcessId => _process.Id;
    public bool IsAlive => !_disposed && !_process.HasExited;
    public bool IsEnabled(string id) => id == "skill_freeze"
        ? _sites["skill_freeze"].Enabled || _sites["skill_freeze_script"].Enabled
        : _sites.TryGetValue(id, out var site) && site.Enabled;

    public static DmcGameTrainer Attach(string executablePath)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("DmC 修改器仅支持 Windows。");
        var path = ResolveDmcExecutablePath(executablePath, File.Exists, Directory.Exists);
        using var stream = File.OpenRead(path);
        var hash = Convert.ToHexString(SHA256.HashData(stream));
        if (!string.Equals(hash, SupportedSha256, StringComparison.Ordinal))
            throw new InvalidOperationException("游戏程序版本不受支持；请使用已验证的 DmC 1.0.8916.1 版本。");
        stream.Position = 0;
        using var pe = new PEReader(stream, PEStreamOptions.LeaveOpen);
        if (pe.PEHeaders.CoffHeader.Machine != Machine.I386) throw new InvalidOperationException("游戏程序不是 32 位版本。");
        stream.Position = 0;
        var file = new byte[checked((int)stream.Length)];
        stream.ReadExactly(file);
        var selected = new List<Process>();
        foreach (var p in Process.GetProcessesByName("DMC-DevilMayCry"))
        {
            try
            {
                if (string.Equals(Path.GetFullPath(p.MainModule!.FileName), path, StringComparison.OrdinalIgnoreCase)) selected.Add(p);
                else p.Dispose();
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException)
            { p.Dispose(); }
        }
        if (selected.Count != 1)
        {
            foreach (var p in selected) p.Dispose();
            throw new InvalidOperationException(selected.Count == 0 ? "未找到正在运行的已配置游戏；请先启动游戏。" : "检测到多个相同游戏进程，请只运行一个。");
        }
        var process = selected[0];
        SafeProcessHandle? handle = null;
        try
        {
            var imageBase = checked((uint)process.MainModule!.BaseAddress.ToInt64());
            handle = OpenProcess(0x0002 | 0x0008 | 0x0010 | 0x0020 | 0x0400, false, process.Id);
            if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error(), "无法访问游戏进程，请检查运行权限。");
            var sites = new Dictionary<string, Site>(StringComparer.Ordinal);
            foreach (var definition in DmcTrainerDefinitions.All)
            {
                var matches = DmcTrainerDefinitions.FindMatches(file, definition.Pattern);
                if (matches.Count != 1) throw new InvalidOperationException($"功能 {definition.Id} 的特征码匹配到 {matches.Count} 处，已拒绝修改。");
                var offset = matches[0];
                var section = pe.PEHeaders.SectionHeaders.FirstOrDefault(s => offset >= s.PointerToRawData && offset < s.PointerToRawData + s.SizeOfRawData);
                if (section.SizeOfRawData == 0) throw new InvalidOperationException("功能地址不在程序映像中。");
                var rva = checked((uint)(section.VirtualAddress + offset - section.PointerToRawData));
                var original = DmcTrainerDefinitions.ParseBytes(definition.Original);
                var address = checked(imageBase + rva);
                // Each patch checks its original bytes immediately before applying it.
                // An unrelated modified site should not prevent resource controls from connecting.
                sites.Add(definition.Id, new Site(definition, address, original));
            }
            const string positionPattern = "8B 0D ?? ?? ?? ?? 56 8B 74 ?? ?? 57 8B 7C ?? ?? ?? ?? 74";
            var positionMatches = DmcTrainerDefinitions.FindMatches(file, positionPattern);
            if (positionMatches.Count != 1) throw new InvalidOperationException("传送功能的特征码不是唯一匹配。");
            var positionOffset = positionMatches[0];
            var positionSection = pe.PEHeaders.SectionHeaders.FirstOrDefault(s => positionOffset >= s.PointerToRawData && positionOffset < s.PointerToRawData + s.SizeOfRawData);
            if (positionSection.SizeOfRawData == 0) throw new InvalidOperationException("传送指令不在程序映像中。");
            var positionAddress = checked(imageBase + (uint)(positionSection.VirtualAddress + positionOffset - positionSection.PointerToRawData));
            var preferredBase = checked((uint)pe.PEHeaders.PEHeader!.ImageBase);
            var preferredGlobal = BitConverter.ToUInt32(file, checked(positionOffset + 2));
            if (preferredGlobal < preferredBase) throw new InvalidOperationException("传送功能的全局地址无效。");
            var positionGlobal = checked(imageBase + (preferredGlobal - preferredBase));
            return new DmcGameTrainer(process, handle, imageBase, sites, positionAddress, positionGlobal);
        }
        catch { handle?.Dispose(); process.Dispose(); throw; }
    }

    internal static string ResolveDmcExecutablePath(string configuredPath, Func<string, bool> isFile, Func<string, bool> isDirectory)
    {
        if (string.IsNullOrWhiteSpace(configuredPath)) throw new InvalidOperationException("请先配置当前设备的游戏程序路径或游戏目录。");
        var path = Path.GetFullPath(configuredPath.Trim());
        if (isFile(path)) return path;
        if (isDirectory(path))
        {
            const string executable = "DMC-DevilMayCry.exe";
            var candidates = new[]
            {
                Path.Combine(path, executable),
                Path.Combine(path, "Binaries", "Win32", executable)
            }.Where(isFile).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if (candidates.Length == 1) return candidates[0];
            if (candidates.Length > 1) throw new InvalidOperationException("游戏目录中存在多个 DmC 程序，请在配置中指定要使用的程序文件。");
        }
        throw new FileNotFoundException("找不到配置的 DmC 游戏程序。", path);
    }

    public bool HasSavedLocation => _savedPosition is not null;
    public bool CanUndoTeleport => _undoPosition is not null;
    public bool BulletTimeEnabled => _worldAddress != 0;

    public void SetBulletTime(bool enabled)
    {
        EnsureAlive();
        if (!enabled) { RestoreWorldSpeed(); return; }
        if (_worldAddress != 0) return;
        var position = ReadPosition();
        var pointerAddress = checked(position.Address + 0x88); // Actor.WorldInfo (+0xd8).
        var world = BitConverter.ToUInt32(Read(_handle, pointerAddress, 4));
        if (world < 0x10000 || world > uint.MaxValue - 0x5fc)
            throw new InvalidOperationException("尚未找到世界对象，请进入关卡后重试。");
        var worldClass = ValidateObjectClass(world, "WorldInfo");
        var values = Read(_handle, checked(world + 0x5f0), 12);
        var dilation = BitConverter.ToSingle(values, 0);
        var demoDilation = BitConverter.ToSingle(values, 4);
        var time = BitConverter.ToSingle(values, 8);
        if (!float.IsFinite(dilation) || dilation <= 0 || dilation > 10 ||
            !float.IsFinite(demoDilation) || demoDilation <= 0 || demoDilation > 10 ||
            !float.IsFinite(time) || time < 0)
            throw new InvalidOperationException("世界时间数据无效，未执行修改。");
        if (ReadPosition().Address != position.Address || BitConverter.ToUInt32(Read(_handle, pointerAddress, 4)) != world ||
            BitConverter.ToUInt32(Read(_handle, checked(world + 0x30), 4)) != worldClass)
            throw new InvalidOperationException("角色或世界已切换，请重试。");
        _worldAddress = world;
        _worldClass = worldClass;
        _originalWorldSpeed = dilation;
        Write(_handle, checked(world + 0x5f0), BitConverter.GetBytes(0.4f));
        if (BitConverter.ToSingle(Read(_handle, checked(world + 0x5f0), 4)) != 0.4f)
            throw new InvalidOperationException("世界时间倍率写入后发生变化，请重试。");
    }

    private void RestoreWorldSpeed()
    {
        if (_worldAddress == 0) return;
        var position = ReadPosition();
        var world = BitConverter.ToUInt32(Read(_handle, checked(position.Address + 0x88), 4));
        if (world == _worldAddress && BitConverter.ToUInt32(Read(_handle, checked(world + 0x30), 4)) == _worldClass &&
            BitConverter.ToSingle(Read(_handle, checked(world + 0x5f0), 4)) == 0.4f)
            Write(_handle, checked(world + 0x5f0), BitConverter.GetBytes(_originalWorldSpeed));
        _worldAddress = 0;
        _worldClass = 0;
    }

    private uint ValidateObjectClass(uint instance, string expectedClass) =>
        ValidateObjectClass(instance, FindNameId(expectedClass), expectedClass);

    private uint ValidateObjectClass(uint instance, uint expectedName, string expectedClass)
    {
        var firstClass = BitConverter.ToUInt32(Read(_handle, checked(instance + 0x30), 4));
        var type = firstClass;
        var visited = new HashSet<uint>();
        while (type >= 0x10000 && type <= uint.MaxValue - 0x48 && visited.Add(type) && visited.Count <= 128)
        {
            var header = Read(_handle, type, 0x48);
            if (BitConverter.ToUInt32(header, 0x28) == expectedName && BitConverter.ToUInt32(header, 0x2c) == 0)
                return firstClass;
            type = BitConverter.ToUInt32(header, 0x44);
        }
        throw new InvalidOperationException($"对象类型不属于 {expectedClass}，未执行修改。");
    }

    public void SetPlayerSpeed(float multiplier)
    {
        EnsureAlive();
        if (multiplier != 0.3375f && multiplier != 1f && multiplier != 3f)
            throw new ArgumentOutOfRangeException(nameof(multiplier));
        var position = ReadPosition();
        if (position.Address < 0x10050) throw new InvalidOperationException("角色对象地址无效。");
        var actor = position.Address - 0x50;
        var actorClass = ValidateObjectClass(actor, "Actor");
        var address = checked(position.Address + 0x3c); // Actor.CustomTimeDilation: +0x8c relative to Actor.
        var previous = BitConverter.ToSingle(Read(_handle, address, 4));
        if (!float.IsFinite(previous) || previous <= 0 || previous > 100)
            throw new InvalidOperationException("角色时间倍率无效，未执行修改。");
        if (ReadPosition().Address != position.Address || BitConverter.ToUInt32(Read(_handle, checked(actor + 0x30), 4)) != actorClass)
            throw new InvalidOperationException("角色或关卡已切换，请重试。");
        if (_speedAddress != address)
        {
            RestorePlayerSpeed();
            _speedAddress = address;
            _speedClass = actorClass;
            _originalSpeed = previous;
        }
        else if (previous != _appliedSpeed)
        {
            // The game changed the value since our last action; preserve that newer value.
            _originalSpeed = previous;
        }
        // Track the current value before attempting a write: Write may report a cache-flush
        // failure after the target memory has already changed.
        _appliedSpeed = previous;
        void CheckActor()
        {
            if (ReadPosition().Address != position.Address ||
                BitConverter.ToUInt32(Read(_handle, checked(actor + 0x30), 4)) != actorClass)
                throw new InvalidOperationException("角色或关卡已切换，请重试。");
        }
        try
        {
            DmcResourceWrite.Execute(CheckActor, () => Read(_handle, address, 4),
                value => Write(_handle, address, value), BitConverter.GetBytes(multiplier));
            _appliedSpeed = multiplier;
        }
        catch (Exception writeError)
        {
            try
            {
                CheckActor();
                var actual = BitConverter.ToSingle(Read(_handle, address, 4));
                if (actual == multiplier) _appliedSpeed = multiplier;
            }
            catch (Exception checkError)
            {
                throw new AggregateException("角色速度修改失败，无法确认当前状态。", writeError, checkError);
            }
            throw;
        }
    }

    private void RestorePlayerSpeed()
    {
        if (_speedAddress == 0) return;
        var position = ReadPosition();
        if (checked(position.Address + 0x3c) == _speedAddress &&
            BitConverter.ToUInt32(Read(_handle, checked(position.Address - 0x20), 4)) == _speedClass &&
            BitConverter.ToSingle(Read(_handle, _speedAddress, 4)) == _appliedSpeed)
            Write(_handle, _speedAddress, BitConverter.GetBytes(_originalSpeed));
        _speedAddress = 0;
        _speedClass = 0;
    }

    /// <summary>Raises the current character by the same 600 units used by the reference trainer.</summary>
    public void SuperJump()
    {
        EnsureAlive();
        var position = ReadPosition();
        if (position.Address < 0x10050) throw new InvalidOperationException("角色对象地址无效。");
        var actor = position.Address - 0x50;
        var actorClass = ValidateObjectClass(actor, "Actor");
        var current = ReadPosition();
        if (current.Address != position.Address || BitConverter.ToUInt32(Read(_handle, checked(actor + 0x30), 4)) != actorClass)
            throw new InvalidOperationException("角色或关卡已切换，请重试。");
        var target = current.Z + 600f;
        if (!float.IsFinite(target) || target <= current.Z)
            throw new InvalidOperationException("角色高度无效，未执行超级跳。");
        Write(_handle, checked(position.Address + 8), BitConverter.GetBytes(target));
    }

    public void SaveLocation()
    {
        EnsureAlive();
        _savedPosition = ReadPosition();
        _undoPosition = null;
    }

    public void Teleport()
    {
        EnsureAlive();
        var saved = _savedPosition ?? throw new InvalidOperationException("请先保存位置。");
        var current = ReadPosition();
        if (current.Address != saved.Address) throw new InvalidOperationException("角色或关卡已切换，请重新保存位置。");
        WritePosition(saved with { Z = saved.Z + 5 });
        _undoPosition = current;
    }

    public void UndoTeleport()
    {
        EnsureAlive();
        var undo = _undoPosition ?? throw new InvalidOperationException("没有可撤销的传送。");
        if (ReadPosition().Address != undo.Address) throw new InvalidOperationException("角色或关卡已切换，无法撤销传送。");
        WritePosition(undo with { Z = undo.Z + 5 });
        _undoPosition = null;
    }

    private void EnsureAlive()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_process.HasExited) throw new InvalidOperationException("游戏进程已退出，请重新连接。");
    }

    private Position ReadPosition()
    {
        var address = DecodePositionInstruction(Read(_handle, _positionInstruction, 6), _positionGlobal);
        foreach (uint offset in new uint[] { 0x73c, 0x614, 0x50 })
        {
            if (address < 0x10000) throw new InvalidOperationException("尚未找到角色位置，请进入游戏后重试。");
            var pointer = BitConverter.ToUInt32(Read(_handle, address, 4));
            if (pointer < 0x10000 || pointer > uint.MaxValue - offset) throw new InvalidOperationException("尚未找到角色位置，请进入游戏后重试。");
            address = pointer + offset;
        }
        var bytes = Read(_handle, address, 12);
        var x = BitConverter.ToSingle(bytes, 0); var y = BitConverter.ToSingle(bytes, 4); var z = BitConverter.ToSingle(bytes, 8);
        if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z)) throw new InvalidOperationException("角色坐标无效，未执行传送。");
        return new Position(address, x, y, z);
    }

    internal static uint DecodePositionInstruction(ReadOnlySpan<byte> instruction, uint expectedGlobal)
    {
        if (instruction.Length != 6 || instruction[0] != 0x8b || instruction[1] != 0x0d ||
            System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(instruction.Slice(2, 4)) != expectedGlobal)
            throw new InvalidOperationException("角色定位指令已变化，请重新连接后再试。");
        return expectedGlobal;
    }

    private void WritePosition(Position p)
    {
        if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z)) throw new InvalidOperationException("目标坐标无效。");
        var bytes = new byte[12];
        BitConverter.TryWriteBytes(bytes.AsSpan(0, 4), p.X);
        BitConverter.TryWriteBytes(bytes.AsSpan(4, 4), p.Y);
        BitConverter.TryWriteBytes(bytes.AsSpan(8, 4), p.Z);
        void CheckActor()
        {
            if (ReadPosition().Address != p.Address)
                throw new InvalidOperationException("角色或关卡已切换，请重新保存位置。");
        }
        DmcPositionWrite.Execute(CheckActor, () => Read(_handle, p.Address, bytes.Length),
            value => Write(_handle, p.Address, value), bytes);
    }

    public void SetEnabled(string id, bool enabled)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_process.HasExited) throw new InvalidOperationException("游戏进程已退出，请重新附加。");
        if (!_sites.TryGetValue(id, out var site)) throw new ArgumentException("未知修改功能。", nameof(id));
        if (id == "skill_freeze")
        {
            DmcSkillPatchPair.Patch Wrap(Site candidate) => new(
                () => candidate.Enabled, () => Apply(candidate, true), () => Apply(candidate, false));
            var native = Wrap(site);
            var script = Wrap(_sites["skill_freeze_script"]);
            if (enabled)
                DmcSkillPatchPair.Enable(native, script, () =>
                {
                    SynchronizeSkillFreezeCounter();
                    _skillFreezeBaseline = CaptureSkillFreezeBaseline();
                }, SynchronizeSkillFreezeCounter);
            else
                DmcSkillPatchPair.Disable(native, script, SynchronizeSkillFreezeCounter);
            return;
        }
        if (id == "health" && !enabled) EnsureOneHitRestored();
        if (id == "one_hit" && enabled && !site.Enabled)
        {
            // Refresh the class guard when the player or level may have changed.
            site.Trampoline = 0;
            site.Jump = null;
        }
        if (id == "one_hit" && enabled && !site.Enabled && !IsEnabled("health"))
        {
            DmcHealthDependency.Enable(() => Apply(_sites["health"], true), () => Apply(site, true),
                EnsureOneHitRestored, () => Apply(_sites["health"], false), value => _autoHealth = value);
            return;
        }
        if ((id == "red_orbs" || id == "items") && enabled && !site.Enabled)
        {
            // Counter objects may change on level reload; never reuse an old target.
            // Old trampolines remain allocated because a game thread may still be in one.
            site.Trampoline = 0;
            site.Jump = null;
        }
        Apply(site, enabled);
        if (id == "one_hit" && !enabled && _autoHealth)
        {
            EnsureOneHitRestored();
            Apply(_sites["health"], false);
            _autoHealth = false;
        }
        else if (id == "health" && enabled && _autoHealth) _autoHealth = false;
    }

    internal static bool CanReleaseHealthProtection(bool oneHitEnabled, ReadOnlySpan<byte> current, ReadOnlySpan<byte> original) =>
        !oneHitEnabled && current.SequenceEqual(original);

    private void EnsureOneHitRestored()
    {
        var oneHit = _sites["one_hit"];
        if (!CanReleaseHealthProtection(oneHit.Enabled, Read(_handle, oneHit.Address, oneHit.Original.Length), oneHit.Original))
            throw new InvalidOperationException("一击必杀仍启用或代码状态不明，生命保护保持开启；请先关闭一击必杀或退出游戏。");
    }

    private void Apply(Site site, bool enabled)
    {
        if (site.Enabled == enabled) return;
        var expected = enabled ? site.Original : site.Jump!;
        if (!Read(_handle, site.Address, expected.Length).AsSpan().SequenceEqual(expected))
            throw new InvalidOperationException($"功能 {site.Definition.Id} 的代码已被更改，未覆盖其他修改。");
        if (enabled && site.Trampoline == 0)
        {
            byte[] body;
            if (site.Definition.Id == "red_orbs")
            {
                var (counter, nameId) = FindResource("Orb_Red");
                CheckResourceIdentity(counter, nameId);
                body = DmcTrainerDefinitions.CreateRedOrbBody(counter, checked(_baseAddress + ResourceVtableRva), nameId);
            }
            else if (site.Definition.Id == "one_hit")
            {
                var position = ReadPosition();
                if (position.Address < 0x10050) throw new InvalidOperationException("角色对象地址无效。");
                var player = position.Address - 0x50;
                var playerClass = ValidateObjectClass(player, "DVPawn_Player");
                if (ReadPosition().Address != position.Address ||
                    BitConverter.ToUInt32(Read(_handle, checked(player + 0x30), 4)) != playerClass)
                    throw new InvalidOperationException("角色或关卡已切换，请重试。");
                body = DmcTrainerDefinitions.CreateOneHitBody(playerClass);
            }
            else if (site.Definition.Id == "items")
            {
                var nameIds = FindNameIds(DmcConsumableTargets.Names);
                var targets = DmcConsumableTargets.Resolve(name => TryFindResource(name, nameIds[name]));
                foreach (var (counter, nameId) in targets) CheckResourceIdentity(counter, nameId);
                body = DmcTrainerDefinitions.CreateConsumablesBody(checked(_baseAddress + ResourceVtableRva), targets);
                _consumableTargetCount = targets.Length;
            }
            else body = DmcTrainerDefinitions.ParseBytes(site.Definition.Body);
            var ptr = VirtualAllocEx(_handle, IntPtr.Zero, (nuint)(body.Length + 5), 0x3000, 0x40);
            if (ptr == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "无法为游戏分配代码空间。");
            var trampoline = checked((uint)ptr.ToInt64());
            var bytes = body.Concat(DmcTrainerDefinitions.CreateJump(unchecked(trampoline + (uint)body.Length), unchecked(site.Address + (uint)site.Original.Length))).ToArray();
            Write(_handle, trampoline, bytes);
            site.Trampoline = trampoline;
            site.Jump = DmcTrainerDefinitions.CreateJump(site.Address, trampoline, site.Original.Length);
        }
        var replacement = enabled ? site.Jump! : site.Original;
        if (!VirtualProtectEx(_handle, (IntPtr)(long)site.Address, (nuint)replacement.Length, 0x40, out var old))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "无法修改游戏代码页的保护属性。");
        DmcPatchProtection.Execute(
            () => DmcPatchWrite.Execute(
                () => Read(_handle, site.Address, replacement.Length),
                value => Write(_handle, site.Address, value), expected, replacement,
                present => site.Enabled = present ? enabled : !enabled),
            () =>
            {
                if (!VirtualProtectEx(_handle, (IntPtr)(long)site.Address, (nuint)replacement.Length, old, out _))
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "游戏代码页的保护属性未能恢复；请退出游戏。");
            });
    }

    private static byte[] Read(SafeProcessHandle h, uint address, int length)
    {
        var bytes = new byte[length];
        if (!ReadProcessMemory(h, (IntPtr)(long)address, bytes, (nuint)length, out var read) || read != (nuint)length)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "读取游戏内存失败。");
        return bytes;
    }
    private static void Write(SafeProcessHandle h, uint address, byte[] bytes)
    {
        if (!WriteProcessMemory(h, (IntPtr)(long)address, bytes, (nuint)bytes.Length, out var written) || written != (nuint)bytes.Length)
            throw new Win32Exception(Marshal.GetLastWin32Error(), "写入游戏内存失败。");
        if (!FlushInstructionCache(h, (IntPtr)(long)address, (nuint)bytes.Length))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "刷新游戏指令缓存失败。");
    }

    public void Dispose()
    {
        if (_disposed) return;
        try
        {
            if (!_process.HasExited)
            {
                var errors = new List<Exception>();
                try { RestoreEnemySlow(); } catch (Exception ex) { errors.Add(ex); }
                try { RestoreLowGravity(); } catch (Exception ex) { errors.Add(ex); }
                try { RestoreAirJumps(); } catch (Exception ex) { errors.Add(ex); }
                try { RestoreGoldCapacity(); } catch (Exception ex) { errors.Add(ex); }
                try { RestoreWorldSpeed(); } catch (Exception ex) { errors.Add(ex); }
                try { RestorePlayerSpeed(); } catch (Exception ex) { errors.Add(ex); }
                foreach (var site in _sites.Values.Where(s => s.Enabled).Reverse())
                    try
                    {
                        if (site.Definition.Id == "health") EnsureOneHitRestored();
                        Apply(site, false);
                    }
                    catch (Exception ex) { errors.Add(ex); }
                if (!IsEnabled("skill_freeze"))
                    try { SynchronizeSkillFreezeCounter(); } catch (Exception ex) { errors.Add(ex); }
                if (errors.Count > 0) throw new AggregateException("部分修改未能恢复，请退出游戏以清除内存修改。", errors);
            }
            else AbandonEnemySlow();
        }
        finally { _disposed = true; _handle.Dispose(); _process.Dispose(); }
        // Trampolines are deliberately left allocated until the game exits: a game thread may still be executing one.
    }

    [DllImport("kernel32.dll", SetLastError = true)] private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool ReadProcessMemory(SafeProcessHandle process, IntPtr address, [Out] byte[] buffer, nuint size, out nuint read);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool WriteProcessMemory(SafeProcessHandle process, IntPtr address, byte[] buffer, nuint size, out nuint written);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr VirtualAllocEx(SafeProcessHandle process, IntPtr address, nuint size, uint allocationType, uint protect);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool VirtualProtectEx(SafeProcessHandle process, IntPtr address, nuint size, uint protect, out uint oldProtect);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool FlushInstructionCache(SafeProcessHandle process, IntPtr address, nuint size);
}

