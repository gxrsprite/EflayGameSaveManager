namespace EflayGameSaveManager.Core.Services;

internal static class DmcHealthDependency
{
    internal static void Enable(Action enableHealth, Action enableOneHit, Action verifyOneHitRestored,
        Action disableHealth, Action<bool> setAutoHealth)
    {
        enableHealth();
        setAutoHealth(true);
        try { enableOneHit(); }
        catch (Exception patchError)
        {
            try
            {
                verifyOneHitRestored();
                disableHealth();
                setAutoHealth(false);
            }
            catch (Exception restoreError)
            {
                throw new AggregateException("一击必杀启用失败；生命保护未能安全关闭，请退出游戏以恢复。", patchError, restoreError);
            }
            throw;
        }
    }
}
