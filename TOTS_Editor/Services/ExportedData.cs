using TinyJson;

namespace TOTS_Editor.Services;

/// <summary>
/// Locates and validates the data the ModdingTools mod exports from the game into
/// <c>BepInEx/plugins/ModdingTools/Exported</c>. The editor needs this (item templates, shop
/// owners, schemas) to work well, so the UI checks it up front.
///
/// It also serves the export as the <b>default data</b> for the editor: given a record the user is
/// editing, <see cref="GetDefaultItem"/> (and future per-category wrappers over the generic
/// <see cref="GetDefault{T}"/>) return the matching exported record so the field editors can offer a
/// "reset to default" affordance.
/// </summary>
public sealed class ExportedData
{
    /// <summary>Resolved exported defaults, keyed by "subDir|stem|guid" so repeat selects don't re-scan.</summary>
    private readonly Dictionary<string, object> _defaultCache = new(StringComparer.Ordinal);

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

    // ----- exported data as "default" records -----------------------------------------------

    /// <summary>
    /// The exported item that the game uses as the default for <paramref name="item"/>, or null.
    /// An exported record is the default only when both its <c>Name</c> and <c>Guid</c> match
    /// (see <see cref="NameGuidMatch"/>) - the game's real key is Guid+Name and the same Name can
    /// appear under different item sets.
    /// </summary>
    public ItemTypeData GetDefaultItem(ItemTypeData item)
    {
        if (string.IsNullOrWhiteSpace(item?.Name))
        {
            return null;
        }
        return GetDefault<ItemTypeData>("ItemTypes", item.Name, ItemTypeLoader.fileExtension,
            d => NameGuidMatch(d.Name, d.Guid, item.Name, item.Guid), Norm(item.Guid));
    }

    /// <summary>
    /// Find the exported default record of type <typeparamref name="T"/> for one category. Generic so
    /// every category (items now, shops/others later) reuses the same lookup - only the match
    /// predicate differs.
    /// </summary>
    /// <param name="subDir">Category subfolder under <c>Exported/</c>, e.g. "ItemTypes".</param>
    /// <param name="fileStem">File-name stem to narrow candidates (item Name; shop "Owner_Item").</param>
    /// <param name="fileSuffix">File suffix, e.g. <c>ItemTypeLoader.fileExtension</c>.</param>
    /// <param name="isMatch">Per-type key check on the parsed record (Name+Guid for items).</param>
    /// <param name="cacheKeyExtra">Extra key part (e.g. the record's Guid) so same-stem records cache apart.</param>
    public T GetDefault<T>(string subDir, string fileStem, string fileSuffix, Func<T, bool> isMatch, string cacheKeyExtra = "")
        where T : class
    {
        if (Root == null || string.IsNullOrWhiteSpace(fileStem))
        {
            return null;
        }

        string cacheKey = subDir + "|" + fileStem + "|" + (cacheKeyExtra ?? "");
        if (_defaultCache.TryGetValue(cacheKey, out object cached))
        {
            return (T)cached;
        }

        T result = null;
        string dir = Path.Combine(Root, subDir);
        string wanted = fileStem + fileSuffix;
        if (Directory.Exists(dir))
        {
            try
            {
                foreach (string file in Directory.EnumerateFiles(dir, "*" + fileSuffix, SearchOption.AllDirectories))
                {
                    if (!string.Equals(Path.GetFileName(file), wanted, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    try
                    {
                        T parsed = File.ReadAllText(file).FromJson<T>();
                        if (parsed != null && isMatch(parsed))
                        {
                            result = parsed;
                            break;
                        }
                    }
                    catch
                    {
                        // Skip unparseable candidates; a missing default just means no reset buttons.
                    }
                }
            }
            catch
            {
                // Enumeration failed - treat as "no default".
            }
        }

        _defaultCache[cacheKey] = result;
        return result;
    }

    private static bool NameGuidMatch(string aName, string aGuid, string bName, string bGuid) =>
        string.Equals(aName, bName, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(Norm(aGuid), Norm(bGuid), StringComparison.OrdinalIgnoreCase);

    private static string Norm(string s) => string.IsNullOrWhiteSpace(s) ? "" : s.Trim();
}
