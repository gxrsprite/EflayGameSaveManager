namespace EflayGameSaveManager.Core.Services;

internal static class DmcJumpChainValidator
{
    internal static void Check(uint jump, Func<uint> getPosition, Func<uint, int, byte[]> read,
        Func<uint, string, uint> validate)
    {
        var position = getPosition();
        if (position < 0x10050) throw new InvalidOperationException("角色对象地址无效。");
        var player = position - 0x50;
        var playerClass = validate(player, "DVPawn_Dante");
        var movement = BitConverter.ToUInt32(read(checked(player + 0xfe4), 4));
        if (movement < 0x10000 || movement > uint.MaxValue - 0x17c)
            throw new InvalidOperationException("未找到主角移动参数，未执行修改。");
        var movementClass = validate(movement, "DVMovementParameters_Dante");
        // The native base-class size and script field chain place Normal at +0xdc;
        // the Dante subclass adds Demon and Angel at +0x174/+0x178.
        var normal = BitConverter.ToUInt32(read(checked(movement + 0xdc), 4));
        var modeBytes = read(checked(movement + 0x174), 8);
        var modes = new[] { normal, BitConverter.ToUInt32(modeBytes, 0), BitConverter.ToUInt32(modeBytes, 4) };
        var checkedModes = new Dictionary<uint, uint>();
        foreach (var mode in modes.Distinct())
        {
            if (mode < 0x10000 || mode > uint.MaxValue - 0x54)
                throw new InvalidOperationException("主角移动模式尚未初始化，未执行修改。");
            var modeClass = validate(mode, "DVMovementParameters_PlayMode");
            if (BitConverter.ToUInt32(read(checked(mode + 0x50), 4)) != jump)
                throw new InvalidOperationException("各移动模式的跳跃参数不同，未执行修改。");
            checkedModes.Add(mode, modeClass);
        }
        if (getPosition() != position ||
            BitConverter.ToUInt32(read(checked(player + 0x30), 4)) != playerClass ||
            BitConverter.ToUInt32(read(checked(player + 0xfe4), 4)) != movement ||
            BitConverter.ToUInt32(read(checked(movement + 0x30), 4)) != movementClass ||
            BitConverter.ToUInt32(read(checked(movement + 0xdc), 4)) != normal ||
            !read(checked(movement + 0x174), 8).AsSpan().SequenceEqual(modeBytes))
            throw new InvalidOperationException("主角移动参数已变化，未执行修改。");
        foreach (var (mode, modeClass) in checkedModes)
            if (BitConverter.ToUInt32(read(checked(mode + 0x30), 4)) != modeClass ||
                BitConverter.ToUInt32(read(checked(mode + 0x50), 4)) != jump)
                throw new InvalidOperationException("主角移动模式已变化，未执行修改。");
    }
}
