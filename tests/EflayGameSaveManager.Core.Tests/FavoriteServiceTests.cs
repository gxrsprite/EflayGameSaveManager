using EflayGameSaveManager.Core.Models;
using EflayGameSaveManager.Core.Services;

namespace EflayGameSaveManager.Core.Tests;

public class FavoriteServiceTests
{
    [Fact]
    public async Task FavoriteRoundTripPreservesExistingNodesAndRemovesOnlySelectedGame()
    {
        var config = new GameSaveManagerConfigurationService().CreateDefault();
        config.Favorites =
        [
            new FavoriteNode { NodeId = "group", Label = "分组", IsLeaf = false, Children =
                [new FavoriteNode { NodeId = "nested", Label = "Existing", IsLeaf = true }] },
            new FavoriteNode { NodeId = "another", Label = "Other", IsLeaf = true }
        ];
        config.Favorites = FavoriteService.SetFavorite(config.Favorites, "Game", true);
        config.Favorites = FavoriteService.SetFavorite(config.Favorites, "Game", true);
        Assert.Single(config.Favorites, node => node.Label == "Game");
        var path = Path.Combine(Path.GetTempPath(), "rgsm-favorites-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            var service = new GameSaveManagerConfigurationService();
            await service.SaveAsync(path, config);
            var loaded = await service.LoadAsync(path);
            Assert.True(FavoriteService.Contains(loaded.Favorites, "Game"));
            Assert.True(FavoriteService.Contains(loaded.Favorites, "Existing"));
            loaded.Favorites = FavoriteService.SetFavorite(loaded.Favorites, "Existing", false);
            Assert.False(FavoriteService.Contains(loaded.Favorites, "Existing"));
            Assert.True(FavoriteService.Contains(loaded.Favorites, "Other"));
            Assert.Equal("group", loaded.Favorites[0].NodeId);
            Assert.Empty(loaded.Favorites[0].Children!);
        }
        finally { File.Delete(path); }
    }
}
