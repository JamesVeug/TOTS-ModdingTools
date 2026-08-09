namespace TOTS_Editor.Services;

/// <summary>
/// Locates and validates the data the ModdingTools mod exports from the game into
/// <c>BepInEx/plugins/ModdingTools/Exported</c>. The editor needs this (item templates, shop
/// owners, schemas) to work well, so the UI checks it up front.
/// </summary>
public sealed class ExportedData
{
    public string Root { get; }

    public ExportedData(string pluginsDir)
    {
        Root = pluginsDir == null ? null : Path.Combine(pluginsDir, "ModdingTools", "Exported");
    }

    public string ItemsDir => Root == null ? null : Path.Combine(Root, "ItemTypes");
    public string ShopStockDir => Root == null ? null : Path.Combine(Root, "ShopStock");
    public string SchemasDir => Root == null ? null : Path.Combine(Root, "Schemas");

    public bool HasItems => HasFiles(ItemsDir, "*_itemType.json");
    public bool HasShopStock => HasFiles(ShopStockDir, "*_shopStock.json");
    public bool HasSchemas => HasFiles(SchemasDir, "*.json");

    public bool IsComplete => HasItems && HasShopStock && HasSchemas;

    public IEnumerable<string> MissingParts()
    {
        if (!HasItems)
        {
            yield return "Items (Exported/ItemTypes/*_itemType.json)";
        }
        if (!HasShopStock)
        {
            yield return "Shop stock (Exported/ShopStock/*_shopStock.json)";
        }
        if (!HasSchemas)
        {
            yield return "Schemas (Exported/Schemas/*.json)";
        }
    }

    private static bool HasFiles(string dir, string pattern)
    {
        try
        {
            return dir != null && Directory.Exists(dir) && Directory.EnumerateFiles(dir, pattern, SearchOption.AllDirectories).Any();
        }
        catch
        {
            return false;
        }
    }
}
