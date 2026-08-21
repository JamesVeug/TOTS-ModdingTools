using System.Reflection;
using TinyJson;
using TOTS_Editor.Forms;

namespace TOTS_Editor.Services;

/// <summary>
/// Best-effort, non-blocking sanity checks run after a Save: duplicate ids, and references (item
/// names, shop owners, ingredients) that don't resolve to anything the catalog knows about. These
/// are warnings, not errors - the game's fields are open strings, so a modder may legitimately point
/// at something the editor hasn't seen (e.g. content from another mod that isn't loaded here).
/// </summary>
public static class Validation
{
    /// <summary>String[] fields whose entries reference another item by Name (e.g. recipe ingredients).</summary>
    private static readonly HashSet<string> ItemNameRefArrays = new(StringComparer.Ordinal)
    {
        "FixedIngredients", "Ingredients",
    };

    public static List<string> ValidateItem(ItemTypeData item, ItemCatalog catalog, string savedPath, string modFolder)
    {
        var warnings = new List<string>();
        if (item == null)
        {
            return warnings;
        }

        if (string.IsNullOrWhiteSpace(item.Name))
        {
            warnings.Add("Name is empty.");
        }
        else if (modFolder != null && Directory.Exists(modFolder))
        {
            int duplicates = 0;
            foreach (string f in SafeFiles(modFolder, "*_itemType.json"))
            {
                if (UiHelpers.IsReferenceDump(f) || (savedPath != null && UiHelpers.PathsEqual(f, savedPath)))
                {
                    continue;
                }
                try
                {
                    ItemTypeData other = File.ReadAllText(f).FromJson<ItemTypeData>();
                    if (string.Equals(other?.Name, item.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        duplicates++;
                    }
                }
                catch
                {
                    // ignore unparseable files
                }
            }
            if (duplicates > 0)
            {
                warnings.Add($"Another item named \"{item.Name}\" exists in the mod folder — the game loads only one.");
            }
        }

        if (catalog != null)
        {
            foreach ((string label, string value) in CollectItemReferences(item))
            {
                if (!string.IsNullOrWhiteSpace(value) && !catalog.ItemNames.Contains(value))
                {
                    warnings.Add($"{label} references unknown item \"{value}\".");
                }
            }
        }

        return warnings;
    }

    public static List<string> ValidateShop(ShopStockData shop, ItemCatalog catalog)
    {
        var warnings = new List<string>();
        if (shop == null)
        {
            return warnings;
        }

        if (string.IsNullOrWhiteSpace(shop.OwnerID))
        {
            warnings.Add("Shop owner id is empty.");
        }
        else if (catalog != null && !catalog.ShopOwnerIds.Contains(shop.OwnerID))
        {
            warnings.Add($"Owner id \"{shop.OwnerID}\" isn't a known shop owner.");
        }

        if (string.IsNullOrWhiteSpace(shop.ItemName))
        {
            warnings.Add("Item is empty.");
        }
        else if (catalog != null && !catalog.ItemNames.Contains(shop.ItemName))
        {
            warnings.Add($"Item \"{shop.ItemName}\" isn't a known item.");
        }

        return warnings;
    }

    /// <summary>
    /// Reflectively gather every "points at another item by name" value on the item's aspects: single
    /// string fields named like an item reference (FinishedProduct, SeedItem, …) and string[] fields
    /// that list item names (ingredients). Reuses the field-name set the editor's pickers use.
    /// </summary>
    private static IEnumerable<(string label, string value)> CollectItemReferences(object root)
    {
        var results = new List<(string, string)>();
        Walk(root, new HashSet<object>(ReferenceEqualityComparer.Instance), results);
        return results;
    }

    private static void Walk(object obj, HashSet<object> seen, List<(string, string)> results)
    {
        if (obj == null || !seen.Add(obj))
        {
            return;
        }

        foreach (FieldInfo field in ReflectionFieldEditor.GetFields(obj.GetType()))
        {
            object value = field.GetValue(obj);
            if (value == null)
            {
                continue;
            }

            Type ft = field.FieldType;
            if (ft == typeof(string))
            {
                if (ReflectionFieldEditor.ItemNameRefFields.Contains(field.Name))
                {
                    results.Add((ReflectionFieldEditor.Humanize(field.Name), (string)value));
                }
            }
            else if (ft == typeof(string[]) && ItemNameRefArrays.Contains(field.Name))
            {
                foreach (string s in (string[])value)
                {
                    results.Add((ReflectionFieldEditor.Humanize(field.Name), s));
                }
            }
            else if (!ft.IsArray && !ft.IsPrimitive && !ft.IsEnum && ft != typeof(string) && Nullable.GetUnderlyingType(ft) == null
                     && ft.Namespace != null && !ft.Namespace.StartsWith("System"))
            {
                // A nested aspect/DTO object - recurse into it.
                Walk(value, seen, results);
            }
        }
    }

    private static IEnumerable<string> SafeFiles(string dir, string pattern)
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

    private sealed class ReferenceEqualityComparer : IEqualityComparer<object>
    {
        public static readonly ReferenceEqualityComparer Instance = new();
        bool IEqualityComparer<object>.Equals(object x, object y) => ReferenceEquals(x, y);
        int IEqualityComparer<object>.GetHashCode(object obj) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(obj);
    }
}
