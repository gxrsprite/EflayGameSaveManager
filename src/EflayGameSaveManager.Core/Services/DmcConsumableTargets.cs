namespace EflayGameSaveManager.Core.Services;

internal static class DmcConsumableTargets
{
    internal static readonly string[] Names = ["VitalStar_Small", "VitalStar_Large", "DevilTriggerStar_Small",
        "DevilTriggerStar_Large", "Orb_Gold", "Orb_GoldSpecial"];

    internal static (uint Address, uint NameId)[] Resolve(Func<string, (uint Address, uint NameId)?> find)
    {
        var targets = new List<(uint Address, uint NameId)>();
        foreach (var name in Names)
        {
            var target = find(name);
            if (target is not null) targets.Add(target.Value);
        }
        if (targets.Count == 0)
            throw new InvalidOperationException("尚未找到消耗品计数器，请进入关卡后重试。");
        if (targets.Select(t => t.Address).Distinct().Count() != targets.Count)
            throw new InvalidOperationException("消耗品计数器出现重复地址，已拒绝启用。");
        return targets.ToArray();
    }
}
