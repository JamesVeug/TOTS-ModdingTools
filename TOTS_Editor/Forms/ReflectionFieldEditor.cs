using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;
using TinyJson;
using TOTS_Editor.Services;

namespace TOTS_Editor.Forms;

/// <summary>
/// Builds friendly WinForms editors for the fields of a JSONLoader DTO object by reflection, and
/// commits the edited values back onto the object. Handles the field shapes used across
/// <c>ItemTypeData</c> / <c>ShopStockData</c>: strings, localised text, nullable/non-nullable
/// numerics and bools, enums, enum arrays, primitive arrays, nested DTO objects, and arrays of
/// nested DTO objects.
/// </summary>
public sealed class ReflectionFieldEditor
{
    private const int LabelWidth = 190;

    private readonly List<Action> _committers = new();
    private readonly ItemCatalog _catalog;

    public Control Control { get; }

    public ReflectionFieldEditor(object target, ItemCatalog catalog, ISet<string> skip = null)
    {
        _catalog = catalog;
        Control = BuildContainer(target, target.GetType(), skip);
    }

    /// <summary>Write all edited control values back onto the bound object graph.</summary>
    public void Commit()
    {
        foreach (Action c in _committers)
        {
            c();
        }
    }

    private Control BuildContainer(object target, Type type, ISet<string> skip)
    {
        var flow = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Top,
        };

        foreach (FieldInfo field in GetFields(type))
        {
            if (skip != null && skip.Contains(field.Name))
            {
                continue;
            }

            Control row = BuildRow(target, field);
            if (row != null)
            {
                flow.Controls.Add(row);
            }
        }

        return flow;
    }

    private Control BuildRow(object target, FieldInfo field)
    {
        Type type = field.FieldType;
        Type nullable = Nullable.GetUnderlyingType(type);
        Type core = nullable ?? type;

        // Array-of-DTO -> grid; enum array -> checklist; primitive array -> multiline.
        if (type.IsArray)
        {
            Type element = type.GetElementType();
            if (element.IsEnum)
            {
                return LabeledColumn(field.Name, BuildEnumArray(target, field, element));
            }
            if (IsSimple(element))
            {
                return LabeledColumn(field.Name, BuildPrimitiveArray(target, field, element));
            }
            return LabeledColumn(field.Name, BuildDtoArray(target, field, element));
        }

        if (typeof(IFlexibleField).IsAssignableFrom(type))
        {
            return LabeledRow(field.Name, BuildLocalized(target, field));
        }

        if (core.IsEnum)
        {
            return LabeledRow(field.Name, BuildEnum(target, field, core));
        }

        if (core == typeof(bool))
        {
            return LabeledRow(field.Name, BuildBool(target, field, nullable != null));
        }

        if (IsNumeric(core))
        {
            return LabeledRow(field.Name, BuildText(target, field, core, nullable != null));
        }

        if (core == typeof(string))
        {
            return LabeledRow(field.Name, BuildString(target, field));
        }

        // Nested DTO object.
        return BuildNested(target, field);
    }

    // ----- individual editors ---------------------------------------------------------------

    private Control BuildString(object target, FieldInfo field)
    {
        var tb = new TextBox { Width = 360, Text = (string)field.GetValue(target) ?? "" };
        _committers.Add(() => field.SetValue(target, tb.Text));
        return tb;
    }

    private Control BuildLocalized(object target, FieldInfo field)
    {
        var value = field.GetValue(target) as LocalizableField;
        string english = "";
        if (value != null)
        {
            foreach (var kv in value.GetTranslations())
            {
                if (LocalizableField.LanguageToCode(kv.Key) == "en")
                {
                    english = kv.Value;
                }
            }
        }

        var tb = new TextBox { Width = 360, Text = english };
        _committers.Add(() =>
        {
            var lf = field.GetValue(target) as LocalizableField;
            if (lf == null)
            {
                lf = new LocalizableField(field.Name);
                field.SetValue(target, lf);
            }
            if (!string.IsNullOrEmpty(tb.Text))
            {
                lf.SetValueWithLanguageCode("en", tb.Text);
            }
        });
        return tb;
    }

    private Control BuildEnum(object target, FieldInfo field, Type enumType)
    {
        var cb = new ComboBox { Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
        cb.Items.AddRange(Enum.GetNames(enumType));
        object current = field.GetValue(target);
        if (current != null)
        {
            cb.SelectedItem = current.ToString();
        }
        if (cb.SelectedIndex < 0 && cb.Items.Count > 0)
        {
            cb.SelectedIndex = 0;
        }
        _committers.Add(() =>
        {
            if (cb.SelectedItem != null)
            {
                field.SetValue(target, Enum.Parse(enumType, (string)cb.SelectedItem));
            }
        });
        return cb;
    }

    private Control BuildBool(object target, FieldInfo field, bool isNullable)
    {
        var cb = new CheckBox { ThreeState = isNullable, AutoSize = true };
        object v = field.GetValue(target);
        cb.CheckState = v == null ? CheckState.Indeterminate : ((bool)v ? CheckState.Checked : CheckState.Unchecked);
        _committers.Add(() =>
        {
            if (isNullable)
            {
                field.SetValue(target, cb.CheckState == CheckState.Indeterminate ? (bool?)null : cb.Checked);
            }
            else
            {
                field.SetValue(target, cb.Checked);
            }
        });
        return cb;
    }

    private Control BuildText(object target, FieldInfo field, Type core, bool isNullable)
    {
        object v = field.GetValue(target);
        var tb = new TextBox { Width = 160, Text = v == null ? "" : System.Convert.ToString(v, CultureInfo.InvariantCulture) };
        _committers.Add(() =>
        {
            string t = tb.Text.Trim();
            if (t.Length == 0)
            {
                field.SetValue(target, isNullable ? null : Activator.CreateInstance(core));
                return;
            }
            field.SetValue(target, System.Convert.ChangeType(t, core, CultureInfo.InvariantCulture));
        });
        return tb;
    }

    private Control BuildEnumArray(object target, FieldInfo field, Type element)
    {
        var list = new CheckedListBox { Width = 260, Height = 90, CheckOnClick = true };
        list.Items.AddRange(Enum.GetNames(element));
        var current = field.GetValue(target) as Array;
        if (current != null)
        {
            foreach (object item in current)
            {
                int idx = list.Items.IndexOf(item.ToString());
                if (idx >= 0)
                {
                    list.SetItemChecked(idx, true);
                }
            }
        }
        _committers.Add(() =>
        {
            var checkedItems = list.CheckedItems.Cast<string>().ToArray();
            Array arr = Array.CreateInstance(element, checkedItems.Length);
            for (int i = 0; i < checkedItems.Length; i++)
            {
                arr.SetValue(Enum.Parse(element, checkedItems[i]), i);
            }
            field.SetValue(target, arr);
        });
        return list;
    }

    private Control BuildPrimitiveArray(object target, FieldInfo field, Type element)
    {
        var current = field.GetValue(target) as Array;
        var lines = new List<string>();
        if (current != null)
        {
            foreach (object item in current)
            {
                lines.Add(System.Convert.ToString(item, CultureInfo.InvariantCulture));
            }
        }
        var tb = new TextBox
        {
            Multiline = true,
            Width = 360,
            Height = 70,
            ScrollBars = ScrollBars.Vertical,
            Text = string.Join(Environment.NewLine, lines),
        };
        _committers.Add(() =>
        {
            string[] entries = tb.Text
                .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => s.Length > 0)
                .ToArray();
            Array arr = Array.CreateInstance(element, entries.Length);
            for (int i = 0; i < entries.Length; i++)
            {
                arr.SetValue(element == typeof(string)
                    ? entries[i]
                    : System.Convert.ChangeType(entries[i], element, CultureInfo.InvariantCulture), i);
            }
            field.SetValue(target, arr);
        });
        return tb;
    }

    private Control BuildDtoArray(object target, FieldInfo field, Type element)
    {
        var grid = new ArrayGridEditor(element);
        grid.Load(field.GetValue(target) as Array);
        _committers.Add(() => field.SetValue(target, grid.BuildArray()));
        return grid.Control;
    }

    private Control BuildNested(object target, FieldInfo field)
    {
        Type type = field.FieldType;
        object value = field.GetValue(target);
        if (value == null)
        {
            // Auto-instantiate so sub-fields are editable; the writer drops it again if left empty.
            value = Activator.CreateInstance(type);
            field.SetValue(target, value);
        }

        var group = new GroupBox { Text = field.Name, AutoSize = true, Padding = new Padding(6), Margin = new Padding(3, 6, 3, 6) };
        var nested = new ReflectionFieldEditor(value, _catalog);
        _committers.Add(nested.Commit);
        nested.Control.Dock = DockStyle.Top;
        group.Controls.Add(nested.Control);
        group.Width = 620;
        return group;
    }

    // ----- layout helpers -------------------------------------------------------------------

    private static Control LabeledRow(string label, Control editor)
    {
        var panel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Margin = new Padding(3, 2, 3, 2),
        };
        panel.Controls.Add(new Label { Text = Humanize(label), Width = LabelWidth, TextAlign = System.Drawing.ContentAlignment.MiddleLeft, AutoSize = false });
        editor.Margin = new Padding(3, 1, 3, 1);
        panel.Controls.Add(editor);
        return panel;
    }

    private static Control LabeledColumn(string label, Control editor)
    {
        var panel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Margin = new Padding(3, 2, 3, 6),
        };
        panel.Controls.Add(new Label { Text = Humanize(label), AutoSize = true, Font = new System.Drawing.Font(Control.DefaultFont, System.Drawing.FontStyle.Bold) });
        panel.Controls.Add(editor);
        return panel;
    }

    internal static string Humanize(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return name;
        }
        if (name.StartsWith("m_"))
        {
            name = name.Substring(2);
        }
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (i > 0 && char.IsUpper(c) && (!char.IsUpper(name[i - 1]) || (i + 1 < name.Length && !char.IsUpper(name[i + 1]))))
            {
                sb.Append(' ');
            }
            sb.Append(c);
        }
        return sb.ToString();
    }

    // ----- type helpers ---------------------------------------------------------------------

    internal static IEnumerable<FieldInfo> GetFields(Type type)
    {
        return type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(f => !f.IsPrivate || f.GetCustomAttribute<UnityEngine.SerializeField>() != null)
            .OrderBy(JSONParser.OrderFieldsByHierarchy);
    }

    internal static bool IsNumeric(Type t) =>
        t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte) ||
        t == typeof(uint) || t == typeof(ulong) || t == typeof(ushort) || t == typeof(sbyte) ||
        t == typeof(float) || t == typeof(double) || t == typeof(decimal);

    internal static bool IsSimple(Type t)
    {
        Type core = Nullable.GetUnderlyingType(t) ?? t;
        return core == typeof(string) || core == typeof(bool) || core.IsEnum || IsNumeric(core);
    }
}
