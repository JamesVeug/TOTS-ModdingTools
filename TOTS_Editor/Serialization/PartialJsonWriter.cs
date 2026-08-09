using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using TinyJson;

namespace TOTS_Editor.Serialization;

/// <summary>
/// Writes the JSONLoader (TinyJson) dialect, but OMITS anything that is "unset" so the output is a
/// clean partial/override document. This is deliberately different from
/// <c>TinyJson.JSONParser.ToJSON</c>, which serialises every field and turns unset values into
/// <c>0</c>/<c>false</c>/<c>null</c> - fine for a full game export, but destructive for authored
/// files (e.g. it would write <c>"HasSellableAspect": false</c>, making the loader REMOVE the
/// aspect, and <c>0</c> for every unset nullable, clobbering game defaults).
///
/// Omission rules (a field is skipped entirely when):
///   - the value is null (this also covers unset <c>int?</c>/<c>float?</c>/<c>bool?</c>, whose
///     boxed form is null);
///   - a string is null or empty;
///   - an array/list is null or empty;
///   - a <see cref="IFlexibleField"/> (localised text) has no translations.
/// Non-nullable primitives and enums always have a meaningful value and are always written.
///
/// The <c>HasXAspect</c>/<c>XAspect</c> pairing in <c>ItemTypeData</c> is handled automatically by
/// these generic rules (see the class remarks in the plan): a null <c>bool?</c> flag is omitted,
/// a present aspect object is written - which reproduces both the "new item" style
/// (<c>HasXAspect:true</c> + data) and the partial-override style (data only, no flag) exactly.
/// </summary>
public static class PartialJsonWriter
{
    public static string ToJson(object obj)
    {
        if (obj == null)
        {
            return "{}\n";
        }

        var sb = new StringBuilder();
        WriteObject(sb, obj, obj.GetType(), "");
        sb.Append('\n');
        return sb.ToString();
    }

    /// <summary>Writes an object body <c>{ ... }</c>, returning false if nothing was written.</summary>
    private static bool WriteObject(StringBuilder sb, object obj, Type type, string prefix)
    {
        string childPrefix = prefix + "\t";
        var parts = new List<string>();

        foreach (FieldInfo field in GetSerializableFields(type))
        {
            object value = field.GetValue(obj);
            if (!ShouldWrite(field.FieldType, value))
            {
                continue;
            }

            if (value is IFlexibleField flexible)
            {
                // LocalizableField.ToJSON emits its own "name_en": "..." entries (no wrapping name),
                // already prefixed with "\n{childPrefix}". Strip the leading newline+prefix from the
                // first line so the loop below adds it uniformly (later lines keep their prefix).
                string loc = flexible.ToJSON(childPrefix);
                string lead = "\n" + childPrefix;
                if (loc.StartsWith(lead))
                {
                    loc = loc.Substring(lead.Length);
                }
                parts.Add(loc);
                continue;
            }

            string rendered = WriteValue(value, field.FieldType, childPrefix);
            if (rendered == "{}")
            {
                // A non-null nested object with nothing set (e.g. an auto-instantiated optional
                // sub-object the user never filled in) - omit it to keep the file clean.
                continue;
            }
            parts.Add($"\"{field.Name}\": {rendered}");
        }

        if (parts.Count == 0)
        {
            sb.Append("{}");
            return false;
        }

        sb.Append('{');
        for (int i = 0; i < parts.Count; i++)
        {
            sb.Append('\n').Append(childPrefix).Append(parts[i]);
            if (i < parts.Count - 1)
            {
                sb.Append(',');
            }
        }
        sb.Append('\n').Append(prefix).Append('}');
        return true;
    }

    private static string WriteValue(object value, Type declaredType, string prefix)
    {
        Type type = value.GetType();

        if (value is string s)
        {
            return Quote(s);
        }
        if (type.IsEnum)
        {
            return Quote(value.ToString());
        }
        if (value is bool b)
        {
            return b ? "true" : "false";
        }
        if (IsIntegral(type))
        {
            return System.Convert.ToInt64(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
        }
        if (IsFloating(type))
        {
            double d = System.Convert.ToDouble(value, CultureInfo.InvariantCulture);
            // "R" keeps full precision; invariant culture keeps '.' as the decimal separator.
            return d.ToString("R", CultureInfo.InvariantCulture);
        }
        if (value is IFlexibleField flexible)
        {
            return flexible.ToJSON(prefix);
        }
        if (value is IEnumerable enumerable && type != typeof(string))
        {
            return WriteArray(enumerable, prefix);
        }

        // Nested object.
        var sb = new StringBuilder();
        WriteObject(sb, value, type, prefix);
        return sb.ToString();
    }

    private static string WriteArray(IEnumerable enumerable, string prefix)
    {
        string childPrefix = prefix + "\t";
        var rendered = new List<string>();
        foreach (object item in enumerable)
        {
            rendered.Add(item == null ? "null" : WriteValue(item, item.GetType(), childPrefix));
        }

        if (rendered.Count == 0)
        {
            return "[]";
        }

        var sb = new StringBuilder();
        sb.Append('[');
        for (int i = 0; i < rendered.Count; i++)
        {
            sb.Append('\n').Append(childPrefix).Append(rendered[i]);
            if (i < rendered.Count - 1)
            {
                sb.Append(',');
            }
        }
        sb.Append('\n').Append(prefix).Append(']');
        return sb.ToString();
    }

    private static bool ShouldWrite(Type declaredType, object value)
    {
        if (value == null)
        {
            return false; // also covers unset Nullable<T>
        }

        if (value is string s)
        {
            return s.Length > 0;
        }

        if (value is IFlexibleField flexible)
        {
            return HasTranslations(flexible);
        }

        if (value is IEnumerable enumerable && !(value is string))
        {
            foreach (object _ in enumerable)
            {
                return true; // at least one element
            }
            return false;
        }

        return true;
    }

    private static bool HasTranslations(IFlexibleField flexible)
    {
        // LocalizableField exposes GetTranslations(); fall back to a non-empty ToJSON otherwise.
        if (flexible is LocalizableField loc)
        {
            foreach (var _ in loc.GetTranslations())
            {
                return true;
            }
            return false;
        }
        string json = flexible.ToJSON("");
        return !string.IsNullOrWhiteSpace(json) && !json.Contains("\": \"\"");
    }

    private static IEnumerable<FieldInfo> GetSerializableFields(Type type)
    {
        // Public instance fields, plus private ones the mod marks [SerializeField] - matching how
        // TinyJson.JSONParser chooses which fields to (de)serialise. Ordered to match the mod.
        FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        return fields
            .Where(f => !f.IsPrivate || f.GetCustomAttribute<UnityEngine.SerializeField>() != null)
            .OrderBy(JSONParser.OrderFieldsByHierarchy);
    }

    private static bool IsIntegral(Type t) =>
        t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte) ||
        t == typeof(uint) || t == typeof(ulong) || t == typeof(ushort) || t == typeof(sbyte);

    private static bool IsFloating(Type t) =>
        t == typeof(float) || t == typeof(double) || t == typeof(decimal);

    private static string Quote(string value)
    {
        var sb = new StringBuilder(value.Length + 2);
        sb.Append('"');
        foreach (char c in value)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default: sb.Append(c); break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }
}
