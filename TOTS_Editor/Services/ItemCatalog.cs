using TinyJson;

namespace TOTS_Editor.Services;

/// <summary>
/// Discovers item names and shop owners from JSON files on disk (authored mod files, the bundled
/// Examples, and anything the mod has exported from the game). Used to power cross-reference
/// pickers so modders can select existing items/owners by name instead of typing raw strings.
/// </summary>
public sealed class ItemCatalog
{
    public SortedSet<string> ItemNames { get; } = new(StringComparer.OrdinalIgnoreCase);
    public SortedSet<string> ShopOwnerIds { get; } = new(StringComparer.OrdinalIgnoreCase);

    public static ItemCatalog Build(IEnumerable<string> searchDirs)
    {
        var catalog = new ItemCatalog();
        foreach (string dir in searchDirs.Where(d => !string.IsNullOrEmpty(d) && Directory.Exists(d)).Distinct())
        {
            catalog.ScanDirectory(dir);
        }
        return catalog;
    }

    private void ScanDirectory(string dir)
    {
        foreach (string file in SafeEnumerate(dir, "*_itemType.json"))
        {
            try
            {
                ItemTypeData data = File.ReadAllText(file).FromJson<ItemTypeData>();
                if (!string.IsNullOrWhiteSpace(data?.Name))
                {
                    ItemNames.Add(data.Name);
                }
            }
            catch
            {
                // Ignore unparseable files - the catalog is best-effort.
            }
        }

        foreach (string file in SafeEnumerate(dir, "*_shopStock.json"))
        {
            try
            {
                ShopStockData data = File.ReadAllText(file).FromJson<ShopStockData>();
                if (!string.IsNullOrWhiteSpace(data?.OwnerID))
                {
                    ShopOwnerIds.Add(data.OwnerID);
                }
                if (!string.IsNullOrWhiteSpace(data?.ItemName))
                {
                    ItemNames.Add(data.ItemName);
                }
            }
            catch
            {
                // Ignore.
            }
        }
    }

    private static IEnumerable<string> SafeEnumerate(string dir, string pattern)
    {
        try
        {
            return Directory.EnumerateFiles(dir, pattern, SearchOption.AllDirectories);
        }
        catch
        {
            return Array.Empty<string>();
        }
    }
}
