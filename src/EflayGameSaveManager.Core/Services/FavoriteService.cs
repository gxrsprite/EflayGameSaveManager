using EflayGameSaveManager.Core.Models;

namespace EflayGameSaveManager.Core.Services;

public static class FavoriteService
{
    public static bool Contains(IEnumerable<FavoriteNode> nodes, string gameName) =>
        nodes.Any(node => node.IsLeaf && string.Equals(node.Label, gameName, StringComparison.Ordinal) ||
            node.Children is not null && Contains(node.Children, gameName));

    public static List<FavoriteNode> SetFavorite(IEnumerable<FavoriteNode> nodes, string gameName, bool favorite)
    {
        var source = nodes.ToList();
        if (favorite)
        {
            if (!Contains(source, gameName))
                source.Add(new FavoriteNode { NodeId = Guid.NewGuid().ToString(), Label = gameName, IsLeaf = true });
            return source;
        }
        return source.Where(node => !(node.IsLeaf && string.Equals(node.Label, gameName, StringComparison.Ordinal)))
            .Select(node => node.Children is null ? node : new FavoriteNode
            {
                NodeId = node.NodeId, Label = node.Label, IsLeaf = node.IsLeaf,
                Children = SetFavorite(node.Children, gameName, false)
            }).ToList();
    }
}
