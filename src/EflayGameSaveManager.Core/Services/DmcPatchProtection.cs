namespace EflayGameSaveManager.Core.Services;

internal static class DmcPatchProtection
{
    internal static void Execute(Action patch, Action restoreProtection)
    {
        try { patch(); }
        catch (Exception patchError)
        {
            try { restoreProtection(); }
            catch (Exception protectionError)
            {
                throw new AggregateException("代码修改失败，页面保护属性也未能恢复。", patchError, protectionError);
            }
            throw;
        }
        restoreProtection();
    }
}
