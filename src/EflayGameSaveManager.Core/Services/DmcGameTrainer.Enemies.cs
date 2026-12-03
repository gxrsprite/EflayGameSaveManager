using System.Buffers.Binary;
using System.ComponentModel;

namespace EflayGameSaveManager.Core.Services;

public sealed partial class DmcGameTrainer
{
    private readonly object _enemyLock = new();
    private readonly Dictionary<uint, EnemySpeedRecord> _slowedEnemies = [];
    private Timer? _enemyTimer;
    private volatile bool _enemySlowEnabled;
    private uint _normalEnemyName;
    private uint _bossEnemyName;
    private uint _worldInfoName;
    private string? _enemySlowError;
    private const float EnemySlowMultiplier = 0.3375f;
    internal sealed record EnemySpeedRecord(uint Class, uint Name, uint NameNumber, uint World, float Original);
    public bool EnemySlowEnabled => _enemySlowEnabled;
    public string? EnemySlowError => Volatile.Read(ref _enemySlowError);

    public void SetEnemySlowEnabled(bool enabled)
    {
        EnsureAlive();
        lock (_enemyLock)
        {
            if (!enabled) { StopEnemySlow(); return; }
            if (_enemySlowEnabled) return;
            if (_slowedEnemies.Count > 0) StopEnemySlow(); // Retry any previously failed restores first.
            _normalEnemyName = FindNameId("DVPawn_NormalEnemy");
            _bossEnemyName = FindNameId("DVPawn_Boss");
            _worldInfoName = FindNameId("WorldInfo");
            _enemySlowError = null;
            _enemySlowEnabled = true;
            try
            {
                UpdateEnemySpeeds();
                _enemyTimer = new Timer(_ => EnemySlowTick(), null, TimeSpan.FromSeconds(4), Timeout.InfiniteTimeSpan);
            }
            catch (Exception error)
            {
                try { StopEnemySlow(); }
                catch (Exception restoreError) { throw new AggregateException("敌人慢动作启动失败，恢复也失败。", error, restoreError); }
                throw;
            }
        }
    }

    private void EnemySlowTick()
    {
        lock (_enemyLock)
        {
            if (!_enemySlowEnabled || _disposed) return;
            try
            {
                UpdateEnemySpeeds();
                _enemyTimer?.Change(TimeSpan.FromSeconds(4), Timeout.InfiniteTimeSpan);
            }
            catch (Exception ex)
            {
                _enemySlowError = ex.Message;
                _enemyTimer?.Change(Timeout.Infinite, Timeout.Infinite);
            }
        }
    }

    private void UpdateEnemySpeeds()
    {
        EnsureAlive();
        var position = ReadPosition();
        if (position.Address < 0x10050) throw new InvalidOperationException("角色对象地址无效。");
        var player = position.Address - 0x50;
        var world = BitConverter.ToUInt32(Read(_handle, checked(player + 0xd8), 4));
        if (world < 0x10000 || world > uint.MaxValue - 0x48) throw new InvalidOperationException("未找到当前世界对象。");
        ValidateObjectClass(world, _worldInfoName, "WorldInfo");
        var candidates = new Dictionary<uint, uint>();
        ScanPrivateMemory((baseAddress, data) =>
        {
            var span = data.AsSpan();
            for (var i = 0; i <= span.Length - 0xdc; i += 4)
            {
                if (BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(i + 0xd8, 4)) != world) continue;
                var address = checked(baseAddress + (uint)i);
                if (address == player) continue;
                if (_slowedEnemies.TryGetValue(address, out var tracked))
                {
                    if (MatchesEnemyIdentity(data.AsSpan(i, 0xdc), tracked))
                    {
                        if (BitConverter.ToSingle(span.Slice(i + 0x8c, 4)) == EnemySlowMultiplier) continue;
                    }
                    else _slowedEnemies.Remove(address);
                }
                var type = BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(i + 0x30, 4));
                if (type >= 0x10000 && type <= uint.MaxValue - 0x48) candidates[address] = type;
            }
        });
        if (ReadPosition().Address != position.Address || BitConverter.ToUInt32(Read(_handle, checked(player + 0xd8), 4)) != world)
            throw new InvalidOperationException("角色或关卡已切换，请重试。");
        var types = new Dictionary<uint, bool>();
        foreach (var (address, type) in candidates)
        {
            var writing = false;
            try
            {
                if (!types.TryGetValue(type, out var isEnemy))
                    types[type] = isEnemy = IsEnemyClass(type);
                if (!isEnemy) continue;
                var snapshot = Read(_handle, address, 0xdc);
                if (BitConverter.ToUInt32(snapshot, 0x30) != type || BitConverter.ToUInt32(snapshot, 0xd8) != world) continue;
                var speed = BitConverter.ToSingle(snapshot, 0x8c);
                if (!ShouldApplyEnemySlow(speed)) continue;
                _slowedEnemies.TryGetValue(address, out var existing);
                var identity = CaptureEnemySpeedRecord(snapshot, type, world, speed, existing);
                var beforeWrite = Read(_handle, address, 0xdc);
                if (!MatchesEnemyIdentity(beforeWrite, identity) || BitConverter.ToSingle(beforeWrite, 0x8c) != speed) continue;
                _slowedEnemies[address] = identity;
                writing = true;
                Write(_handle, checked(address + 0x8c), BitConverter.GetBytes(EnemySlowMultiplier));
            }
            catch (Exception ex) when (!writing && ex is Win32Exception or OverflowException) { }
        }
    }

    private bool IsEnemyClass(uint type)
    {
        var seen = new HashSet<uint>();
        while (type >= 0x10000 && type <= uint.MaxValue - 0x48 && seen.Add(type) && seen.Count <= 128)
        {
            var header = Read(_handle, type, 0x48);
            var name = BitConverter.ToUInt32(header, 0x28);
            if (IsEnemyClassName(name, BitConverter.ToUInt32(header, 0x2c), _normalEnemyName, _bossEnemyName)) return true;
            type = BitConverter.ToUInt32(header, 0x44);
        }
        return false;
    }

    internal static bool ShouldApplyEnemySlow(float speed) =>
        float.IsFinite(speed) && speed >= 0.01f && speed <= 10f && speed != EnemySlowMultiplier;

    internal static EnemySpeedRecord CaptureEnemySpeedRecord(byte[] snapshot, uint type, uint world, float speed, EnemySpeedRecord? existing) =>
        existing is not null && MatchesEnemyIdentity(snapshot, existing)
            ? existing
            : new EnemySpeedRecord(type, BitConverter.ToUInt32(snapshot, 0x28), BitConverter.ToUInt32(snapshot, 0x2c), world, speed);

    internal static bool IsEnemyClassName(uint name, uint number, uint normalEnemy, uint bossEnemy) =>
        number == 0 && (name == normalEnemy || name == bossEnemy);

    private static bool MatchesEnemyIdentity(ReadOnlySpan<byte> data, EnemySpeedRecord record) =>
        MatchesEnemyIdentity(data, record.Class, record.Name, record.NameNumber, record.World);

    internal static bool MatchesEnemyIdentity(ReadOnlySpan<byte> data, uint type, uint name, uint number, uint world) =>
        data.Length >= 0xdc && BitConverter.ToUInt32(data.Slice(0x28, 4)) == name &&
        BitConverter.ToUInt32(data.Slice(0x2c, 4)) == number && BitConverter.ToUInt32(data.Slice(0x30, 4)) == type &&
        BitConverter.ToUInt32(data.Slice(0xd8, 4)) == world;

    private void StopEnemySlow()
    {
        _enemySlowEnabled = false;
        _enemyTimer?.Dispose(); _enemyTimer = null;
        _enemySlowError = null;
        var failures = new List<Exception>();
        var retry = new Dictionary<uint, EnemySpeedRecord>();
        foreach (var (address, record) in _slowedEnemies)
        {
            try
            {
                RestoreEnemySpeed(() => Read(_handle, address, 0xdc),
                    value => Write(_handle, checked(address + 0x8c), BitConverter.GetBytes(value)),
                    record.Class, record.Name, record.NameNumber, record.World, record.Original);
            }
            // A failed read does not prove the object was destroyed. Keep it for a retry.
            catch (Exception ex) { failures.Add(ex); retry[address] = record; }
        }
        _slowedEnemies.Clear();
        foreach (var (address, record) in retry) _slowedEnemies.Add(address, record);
        if (failures.Count != 0) throw new AggregateException("部分敌人速度未能恢复。", failures);
    }

    internal static void RestoreEnemySpeed(Func<byte[]> read, Action<float> write,
        uint type, uint name, uint number, uint world, float original)
    {
        var snapshot = read();
        if (!MatchesEnemyIdentity(snapshot, type, name, number, world) ||
            BitConverter.ToSingle(snapshot, 0x8c) != EnemySlowMultiplier) return;
        write(original);
        var after = read();
        if (!MatchesEnemyIdentity(after, type, name, number, world) || BitConverter.ToSingle(after, 0x8c) != original)
            throw new InvalidOperationException("敌人速度恢复后发生变化。");
    }

    private void RestoreEnemySlow()
    {
        lock (_enemyLock) StopEnemySlow();
    }

    private void AbandonEnemySlow()
    {
        lock (_enemyLock)
        {
            _enemySlowEnabled = false;
            _enemyTimer?.Dispose(); _enemyTimer = null;
            _slowedEnemies.Clear();
        }
    }
}
