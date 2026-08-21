using TinyJson;

namespace TOTS_Editor.Services;

/// <summary>
/// Discovers item names, shop owners and the freeform "reference" values that item fields point at
/// (category traits, trader ids, inventory names, …) from JSON files on disk (authored mod files,
/// the bundled Examples, and anything the mod has exported from the game). Used to power the
/// cross-reference dropdowns so modders can pick an existing value by name instead of typing a raw
/// string - while still being free to type a new one (the game's fields are open strings).
/// </summary>
public sealed class ItemCatalog
{
    public SortedSet<string> ItemNames { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Item Name -> English DisplayName, for showing a friendly label beside an id picker.</summary>
    public Dictionary<string, string> ItemDisplayNames { get; } = new(StringComparer.OrdinalIgnoreCase);
    public SortedSet<string> ShopOwnerIds { get; } = new(StringComparer.OrdinalIgnoreCase);
    public SortedSet<string> TraderIds { get; } = new(StringComparer.OrdinalIgnoreCase);
    public SortedSet<string> CategoryTraits { get; } = new(StringComparer.OrdinalIgnoreCase);
    public SortedSet<string> Inventories { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Per-file cache of the tokens extracted from a JSON file, so a rebuild (which happens on
    /// every save and mod-folder change) doesn't re-parse the whole exported game dump every time.
    /// Keyed by path; invalidated when the file's write time or length changes. The catalog is
    /// rebuilt often but the files it scans - mostly the read-only Exported/Examples dumps - rarely
    /// change, so the parse (the expensive part) is skipped for unchanged files.
    /// </summary>
    private static readonly Dictionary<string, CacheEntry> _cache = new(StringComparer.OrdinalIgnoreCase);

    private static readonly string[] Empty = Array.Empty<string>();

    private readonly struct CacheEntry
    {
        public readonly long WriteTicks;
        public readonly long Length;
        public readonly string ItemName;         // item file's Name, or a shop file's ItemName
        public readonly string DisplayName;      // item file's English DisplayName
        public readonly string OwnerId;          // shop files, or an item's BuyableAspect.ShopOwnerID
        public readonly string TraderId;         // item files (BuyableAspect.TraderID)
        public readonly string CategoryTrait;    // item files (BuyableAspect.CategoryTrait)
        public readonly string[] Inventories;    // item files (StorageAspect valid/default inventories)

        public CacheEntry(long writeTicks, long length, string itemName, string displayName, string ownerId, string traderId, string categoryTrait, string[] inventories)
        {
            WriteTicks = writeTicks;
            Length = length;
            ItemName = itemName;
            DisplayName = displayName;
            OwnerId = ownerId;
            TraderId = traderId;
            CategoryTrait = categoryTrait;
            Inventories = inventories ?? Empty;
        }
    }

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
            CacheEntry entry = GetOrParse(file, isShop: false);
            Add(ItemNames, entry.ItemName);
            if (!string.IsNullOrWhiteSpace(entry.ItemName) && !string.IsNullOrWhiteSpace(entry.DisplayName))
            {
                ItemDisplayNames[entry.ItemName.Trim()] = entry.DisplayName.Trim();
            }
            Add(ShopOwnerIds, entry.OwnerId);
            Add(TraderIds, entry.TraderId);
            Add(CategoryTraits, entry.CategoryTrait);
            foreach (string inv in entry.Inventories)
            {
                Add(Inventories, inv);
            }
        }

        foreach (string file in SafeEnumerate(dir, "*_shopStock.json"))
        {
            CacheEntry entry = GetOrParse(file, isShop: true);
            Add(ShopOwnerIds, entry.OwnerId);
            Add(ItemNames, entry.ItemName);
        }
    }

    private static void Add(SortedSet<string> set, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            set.Add(value.Trim());
        }
    }

    private static CacheEntry GetOrParse(string file, bool isShop)
    {
        long writeTicks = 0;
        long length = 0;
        try
        {
            var info = new FileInfo(file);
            writeTicks = info.LastWriteTimeUtc.Ticks;
            length = info.Length;
        }
        catch
        {
            // Can't stat it - fall through and (re)parse; a failed parse just yields empty tokens.
        }

        if (_cache.TryGetValue(file, out CacheEntry cached) && cached.WriteTicks == writeTicks && cached.Length == length)
        {
            return cached;
        }

        string itemName = null;
        string displayName = null;
        string ownerId = null;
        string traderId = null;
        string categoryTrait = null;
        string[] inventories = Empty;
        try
        {
            if (isShop)
            {
                ShopStockData data = File.ReadAllText(file).FromJson<ShopStockData>();
                ownerId = data?.OwnerID;
                itemName = data?.ItemName;
            }
            else
            {
                ItemTypeData data = File.ReadAllText(file).FromJson<ItemTypeData>();
                itemName = data?.Name;
                displayName = EnglishOf(data?.DisplayName);
                if (data?.BuyableAspect != null)
                {
                    ownerId = data.BuyableAspect.ShopOwnerID;
                    traderId = data.BuyableAspect.TraderID;
                    categoryTrait = data.BuyableAspect.CategoryTrait;
                }
                if (data?.StorageAspect != null)
                {
                    inventories = CollectInventories(data.StorageAspect);
                }
            }
        }
        catch
        {
            // Ignore unparseable files - the catalog is best-effort. Cache the empty result so we
            // don't retry the parse until the file changes.
        }

        var fresh = new CacheEntry(writeTicks, length, itemName, displayName, ownerId, traderId, categoryTrait, inventories);
        _cache[file] = fresh;
        return fresh;
    }

    private static string EnglishOf(LocalizableField field)
    {
        if (field == null)
        {
            return null;
        }
        foreach (KeyValuePair<UnityEngine.SystemLanguage, string> kv in field.GetTranslations())
        {
            if (LocalizableField.LanguageToCode(kv.Key) == "en")
            {
                return kv.Value;
            }
        }
        return null;
    }

    private static string[] CollectInventories(StorageAspectData storage)
    {
        var values = new List<string>();
        if (storage.ValidInventories != null)
        {
            values.AddRange(storage.ValidInventories.Where(v => !string.IsNullOrWhiteSpace(v)));
        }
        if (!string.IsNullOrWhiteSpace(storage.DefaultInventory))
        {
            values.Add(storage.DefaultInventory);
        }
        return values.Count == 0 ? Empty : values.ToArray();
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
