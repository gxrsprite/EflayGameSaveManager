using System.Buffers.Binary;

namespace EflayGameSaveManager.Core.Services;

public sealed partial class DmcGameTrainer
{
    private uint _goldShop;
    private uint _goldShopClass;
    private uint _goldPlayer;
    private int _goldOriginalCapacity;
    public bool GoldCapacityEnabled => _goldShop != 0;

    public void SetGoldCapacityEnabled(bool enabled)
    {
        EnsureAlive();
        if (!enabled) { RestoreGoldCapacity(); return; }
        if (_goldShop != 0) return;
        var position = ReadPosition();
        if (position.Address < 0x10050) throw new InvalidOperationException("角色对象地址无效。");
        var player = position.Address - 0x50;
        var playerClass = ValidateObjectClass(player, "Actor");
        var className = FindNameId("DVShopComponent");
        var metaName = FindNameId("Class");
        var possibleClasses = new HashSet<uint>();
        ScanPrivateMemory((baseAddress, data) =>
        {
            var span = data.AsSpan();
            for (var i = 0; i <= span.Length - 0x34; i += 4)
                if (BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(i + 0x28, 4)) == className &&
                    BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(i + 0x2c, 4)) == 0)
                    possibleClasses.Add(checked(baseAddress + (uint)i));
        });
        var classes = new HashSet<uint>();
        foreach (var candidate in possibleClasses)
        {
            try
            {
                var meta = BinaryPrimitives.ReadUInt32LittleEndian(Read(_handle, checked(candidate + 0x30), 4));
                if (meta < 0x10000 || meta > uint.MaxValue - 0x30) continue;
                var name = Read(_handle, checked(meta + 0x28), 8);
                if (BinaryPrimitives.ReadUInt32LittleEndian(name) == metaName && BinaryPrimitives.ReadUInt32LittleEndian(name.AsSpan(4)) == 0)
                    classes.Add(candidate);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or OverflowException) { }
        }
        if (classes.Count != 1) throw new InvalidOperationException("商店类型无法唯一定位，未修改库存上限。");
        var shopClass = classes.Single();
        var shops = new HashSet<uint>();
        ScanPrivateMemory((baseAddress, data) =>
        {
            var span = data.AsSpan();
            for (var i = 0; i <= span.Length - 0xe0; i += 4)
                if (MatchesGoldShop(span.Slice(i, 0xe0), shopClass, player))
                    shops.Add(checked(baseAddress + (uint)i));
        });
        if (shops.Count != 1) throw new InvalidOperationException($"匹配到 {shops.Count} 个商店对象，未修改库存上限；请进入关卡后重试。");
        var shop = shops.Single();
        if (ReadPosition().Address != position.Address || BitConverter.ToUInt32(Read(_handle, checked(player + 0x30), 4)) != playerClass ||
            !MatchesGoldShop(Read(_handle, shop, 0xe0), shopClass, player))
            throw new InvalidOperationException("商店或角色数据已变化，请重试。");
        _goldShop = shop; _goldShopClass = shopClass; _goldPlayer = player; _goldOriginalCapacity = 3;
        try
        {
            Write(_handle, checked(shop + 0xc8), BitConverter.GetBytes(999));
            if (BitConverter.ToInt32(Read(_handle, checked(shop + 0xc8), 4)) != 999)
                throw new InvalidOperationException("库存上限写入后发生变化，请重试。");
        }
        catch (Exception writeError)
        {
            try { RestoreGoldCapacity(); }
            catch (Exception restoreError) { throw new AggregateException("库存上限写入失败，恢复也失败；请退出游戏以清除内存修改。", writeError, restoreError); }
            throw;
        }
    }

    internal static bool MatchesGoldShop(ReadOnlySpan<byte> data, uint shopClass, uint player) =>
        data.Length >= 0xe0 && BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(0x30, 4)) == shopClass &&
        BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(0xdc, 4)) == player &&
        BinaryPrimitives.ReadInt32LittleEndian(data.Slice(0xc8, 4)) == 3 &&
        BinaryPrimitives.ReadInt32LittleEndian(data.Slice(0xcc, 4)) == 3;

    private void RestoreGoldCapacity()
    {
        if (_goldShop == 0) return;
        var position = ReadPosition();
        if (position.Address >= 0x10050 && position.Address - 0x50 == _goldPlayer &&
            BitConverter.ToUInt32(Read(_handle, checked(_goldShop + 0x30), 4)) == _goldShopClass &&
            BitConverter.ToUInt32(Read(_handle, checked(_goldShop + 0xdc), 4)) == _goldPlayer &&
            BitConverter.ToInt32(Read(_handle, checked(_goldShop + 0xc8), 4)) == 999)
            Write(_handle, checked(_goldShop + 0xc8), BitConverter.GetBytes(_goldOriginalCapacity));
        _goldShop = _goldShopClass = _goldPlayer = 0;
    }
}
