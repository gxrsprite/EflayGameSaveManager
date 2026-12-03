namespace EflayGameSaveManager.Core.Services;

// Coordinates the two accessors that can trigger the same skill-point hook.
internal static class DmcSkillPatchPair
{
    internal sealed record Patch(Func<bool> IsEnabled, Action Enable, Action Disable);

    internal static void Enable(Patch native, Patch script, Action prepare, Action synchronize)
    {
        if (native.IsEnabled() || script.IsEnabled()) return;
        prepare();
        try
        {
            script.Enable();
            native.Enable();
        }
        catch (Exception patchError)
        {
            var errors = new List<Exception> { patchError };
            foreach (var patch in new[] { native, script })
                if (patch.IsEnabled())
                    try { patch.Disable(); } catch (Exception ex) { errors.Add(ex); }
            if (!native.IsEnabled() && !script.IsEnabled())
                try { synchronize(); } catch (Exception ex) { errors.Add(ex); }
            if (errors.Count > 1)
                throw new AggregateException("技能点开关启用失败，恢复或统计同步也失败。", errors);
            throw;
        }
    }

    internal static void Disable(Patch native, Patch script, Action synchronize)
    {
        var errors = new List<Exception>();
        foreach (var patch in new[] { native, script })
            if (patch.IsEnabled())
                try { patch.Disable(); } catch (Exception ex) { errors.Add(ex); }
        if (!native.IsEnabled() && !script.IsEnabled())
            try { synchronize(); } catch (Exception ex) { errors.Add(ex); }
        if (errors.Count > 0) throw new AggregateException("技能点开关未能完整关闭或同步。", errors);
    }
}
