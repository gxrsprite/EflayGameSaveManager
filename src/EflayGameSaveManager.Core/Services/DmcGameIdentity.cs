namespace EflayGameSaveManager.Core.Services;

internal static class DmcGameIdentity
{
    internal static bool IsMatch(string? gameName, string? configuredPath)
    {
        static string Normalize(string? value) => new((value ?? string.Empty)
            .Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
        var name = Normalize(gameName);
        if (name is "DMCDEVILMAYCRY" or "DMC鬼泣") return true;
        var path = (configuredPath ?? string.Empty).Trim().TrimEnd('\\', '/');
        var start = path.LastIndexOfAny(['\\', '/']) + 1;
        var leaf = Normalize(path[start..]);
        return leaf is "DMCDEVILMAYCRYEXE" or "DMCDEVILMAYCRY" or "DMC鬼泣";
    }
}
