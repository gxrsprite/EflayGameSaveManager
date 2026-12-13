using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.AwAUI;

internal sealed class UiStrings
{
    public bool IsChinese { get; }

    public UiStrings(string language)
    {
        IsChinese = GameDisplayNames.IsChinese(language);
    }

    public string T(string zh, string en) => IsChinese ? zh : en;
}
