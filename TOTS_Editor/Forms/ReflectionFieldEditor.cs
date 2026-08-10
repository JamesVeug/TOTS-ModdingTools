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

    /// <summary>
    /// A record of the same shape as the edited object holding the game's default values (the mod's
    /// exported data), or null when there is no default. When present, each simple scalar field shows
    /// a "Default: X" button that resets its control to the default. Nested objects pass their
    /// corresponding default object down (see <see cref="BuildNested"/>).
    /// </summary>
    private readonly object _defaults;

    public Control Control { get; }

    public ReflectionFieldEditor(object target, ItemCatalog catalog, ISet<string> skip = null, object defaults = null)
    {
        _catalog = catalog;
        _defaults = defaults;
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
                // string[] fields that pick from a known set (e.g. ValidInventories) get a checklist
                // instead of a raw multiline box.
                IReadOnlyCollection<string> arraySuggestions = element == typeof(string) ? ArraySuggestionsFor(field.Name) : null;
                if (arraySuggestions != null)
                {
                    return LabeledColumn(field.Name, BuildStringChecklist(target, field, arraySuggestions));
                }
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
            return SimpleFieldRow(field, BuildEnum(target, field, core));
        }

        if (core == typeof(bool))
        {
            return SimpleFieldRow(field, BuildBool(target, field, nullable != null));
        }

        if (IsNumeric(core))
        {
            return SimpleFieldRow(field, BuildText(target, field, core, nullable != null));
        }

        if (core == typeof(string))
        {
            // Image fields keep their thumbnail control (no default-reset affordance).
            if (SpriteResolver.IsImageField(field.Name))
            {
                return LabeledRow(field.Name, BuildImage(target, field));
            }
            IReadOnlyCollection<string> suggestions = SuggestionsFor(field.Name);
            SimpleEditor se = suggestions != null
                ? BuildStringCombo(target, field, suggestions)
                : BuildPlainString(target, field);
            return SimpleFieldRow(field, se);
        }

        // Nested DTO object.
        return BuildNested(target, field);
    }

    // ----- individual editors ---------------------------------------------------------------

    private SimpleEditor BuildPlainString(object target, FieldInfo field)
    {
        var tb = new TextBox { Width = 360, Text = (string)field.GetValue(target) ?? "" };
        _committers.Add(() => field.SetValue(target, tb.Text));
        return new SimpleEditor
        {
            Control = tb,
            Read = () => tb.Text,
            Apply = def => tb.Text = (string)def ?? "",
            Subscribe = h => tb.TextChanged += (_, _) => h(),
        };
    }

    private SimpleEditor BuildStringCombo(object target, FieldInfo field, IReadOnlyCollection<string> suggestions)
    {
        // Fields that reference a known set of values (shop owners, category traits, other items, …)
        // get an editable dropdown seeded from the catalog. It stays editable (DropDown, not
        // DropDownList) because the game's fields are open strings - the modder can always type a
        // value the catalog hasn't seen yet.
        var cb = new ComboBox
        {
            Width = 300,
            DropDownStyle = ComboBoxStyle.DropDown,
            AutoCompleteMode = AutoCompleteMode.SuggestAppend,
            AutoCompleteSource = AutoCompleteSource.ListItems,
        };
        cb.Items.Add(""); // allow clearing the field back to empty
        foreach (string s in suggestions)
        {
            cb.Items.Add(s);
        }
        cb.Text = (string)field.GetValue(target) ?? "";
        _committers.Add(() => field.SetValue(target, cb.Text?.Trim() ?? ""));
        return new SimpleEditor
        {
            Control = cb,
            Read = () => cb.Text?.Trim() ?? "",
            Apply = def => cb.Text = (string)def ?? "",
            Subscribe = h => { cb.TextChanged += (_, _) => h(); cb.SelectedIndexChanged += (_, _) => h(); },
        };
    }

    private Control BuildImage(object target, FieldInfo field)
    {
        var tb = new TextBox { Width = 300, Text = (string)field.GetValue(target) ?? "" };
        var preview = new PictureBox
        {
            Width = 64,
            Height = 64,
            SizeMode = PictureBoxSizeMode.Zoom,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(6, 0, 0, 0),
        };
        var note = new Label { AutoSize = true, ForeColor = System.Drawing.Color.Firebrick, Margin = new Padding(6, 24, 0, 0) };

        void UpdatePreview()
        {
            preview.Image?.Dispose();
            preview.Image = SpriteResolver.Resolve(tb.Text);
            note.Text = string.IsNullOrWhiteSpace(tb.Text) || preview.Image != null ? "" : "image not found";
        }

        UpdatePreview();
        // Resolve on Leave (not per keystroke): the lookup recurses the whole plugins tree, so it's
        // too costly to run on every character.
        tb.Leave += (_, _) => UpdatePreview();

        _committers.Add(() => field.SetValue(target, tb.Text));

        var panel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Margin = new Padding(0),
        };
        panel.Controls.Add(tb);
        panel.Controls.Add(preview);
        panel.Controls.Add(note);
        return panel;
    }

    private Control BuildStringChecklist(object target, FieldInfo field, IReadOnlyCollection<string> suggestions)
    {
        var list = new CheckedListBox { Width = 260, Height = 110, CheckOnClick = true };

        var current = (field.GetValue(target) as Array)?.Cast<object>()
            .Select(o => o?.ToString())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToList() ?? new List<string>();

        // Show the known values plus any current value the catalog hasn't seen, so an authored file's
        // custom inventory is preserved and stays checkable.
        var options = new List<string>(suggestions);
        foreach (string c in current)
        {
            if (!options.Contains(c, StringComparer.OrdinalIgnoreCase))
            {
                options.Add(c);
            }
        }

        foreach (string option in options)
        {
            int idx = list.Items.Add(option);
            if (current.Contains(option, StringComparer.OrdinalIgnoreCase))
            {
                list.SetItemChecked(idx, true);
            }
        }

        _committers.Add(() => field.SetValue(target, list.CheckedItems.Cast<string>().ToArray()));
        return list;
    }

    /// <summary>Known-value suggestions for a single-string field, or null to keep a plain text box.</summary>
    private IReadOnlyCollection<string> SuggestionsFor(string fieldName)
    {
        if (_catalog == null)
        {
            return null;
        }
        return fieldName switch
        {
            "ShopOwnerID" => _catalog.ShopOwnerIds,
            "TraderID" => _catalog.TraderIds,
            "CategoryTrait" => _catalog.CategoryTraits,
            "DefaultInventory" => _catalog.Inventories,
            // Fields that point at another item by its name.
            "SeedItem" or "PlantToGrow" or "HarvestItemType" or "HarvestedItemType"
                or "ForageableItem" or "FinishedProduct" or "Recipe" => _catalog.ItemNames,
            _ => null,
        };
    }

    /// <summary>Known-value suggestions for a string[] field, or null to keep the multiline box.</summary>
    private IReadOnlyCollection<string> ArraySuggestionsFor(string fieldName)
    {
        if (_catalog == null)
        {
            return null;
        }
        return fieldName == "ValidInventories" ? _catalog.Inventories : null;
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

    private SimpleEditor BuildEnum(object target, FieldInfo field, Type enumType)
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
        return new SimpleEditor
        {
            Control = cb,
            Read = () => cb.SelectedItem == null ? null : Enum.Parse(enumType, (string)cb.SelectedItem),
            Apply = def => { if (def != null) cb.SelectedItem = def.ToString(); },
            Subscribe = h => cb.SelectedIndexChanged += (_, _) => h(),
        };
    }

    private SimpleEditor BuildBool(object target, FieldInfo field, bool isNullable)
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
        return new SimpleEditor
        {
            Control = cb,
            Read = () => isNullable ? (cb.CheckState == CheckState.Indeterminate ? (object)null : cb.Checked) : cb.Checked,
            Apply = def => cb.CheckState = def == null ? CheckState.Indeterminate : ((bool)def ? CheckState.Checked : CheckState.Unchecked),
            Subscribe = h => cb.CheckStateChanged += (_, _) => h(),
        };
    }

    private SimpleEditor BuildText(object target, FieldInfo field, Type core, bool isNullable)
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
        return new SimpleEditor
        {
            Control = tb,
            Read = () =>
            {
                string t = tb.Text.Trim();
                if (t.Length == 0)
                {
                    return isNullable ? null : Activator.CreateInstance(core);
                }
                try { return System.Convert.ChangeType(t, core, CultureInfo.InvariantCulture); }
                catch { return null; } // mid-edit partial input ("-", "1.") - treat as no value
            },
            Apply = def => tb.Text = def == null ? "" : System.Convert.ToString(def, CultureInfo.InvariantCulture),
            Subscribe = h => tb.TextChanged += (_, _) => h(),
        };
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

        var group = new GroupBox { Text = Humanize(field.Name), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6), Margin = new Padding(3, 6, 3, 6) };
        object nestedDefaults = _defaults != null ? field.GetValue(_defaults) : null;
        var nested = new ReflectionFieldEditor(value, _catalog, defaults: nestedDefaults);
        _committers.Add(nested.Commit);
        // Don't dock: a Top-docked child inside an AutoSize GroupBox collapses to zero width and the
        // nested fields never render. Let the GroupBox size to the editor's preferred size.
        nested.Control.Dock = DockStyle.None;
        nested.Control.Location = new System.Drawing.Point(6, 18);
        group.Controls.Add(nested.Control);
        return group;
    }

    // ----- default ("reset to game value") affordance ---------------------------------------

    /// <summary>
    /// A simple scalar editor plus the hooks the default affordance needs: read the control's current
    /// value, apply a value into the control, and subscribe to its change event (for live styling).
    /// </summary>
    private sealed class SimpleEditor
    {
        public Control Control;
        public Func<object> Read;
        public Action<object> Apply;
        public Action<Action> Subscribe;
    }

    /// <summary>
    /// Build a labeled row for a simple field. When a game default exists it adds a "Default: X" reset
    /// button and colours things live as the value changes:
    /// <list type="bullet">
    /// <item>label <b>yellow</b> when the value differs from the default and won't be stripped on save;</item>
    /// <item>label <b>grey</b> when the value equals the default or will be stripped (null/empty);</item>
    /// <item>reset button de-emphasised (but still clickable) when the value will NOT be stripped -
    /// i.e. it holds a real value that gets written; prominent when the field is empty/unset, inviting
    /// the modder to pull in the game value.</item>
    /// </list>
    /// </summary>
    private Control SimpleFieldRow(FieldInfo field, SimpleEditor se)
    {
        var label = new Label { Text = Humanize(field.Name), Width = LabelWidth, TextAlign = System.Drawing.ContentAlignment.MiddleLeft, AutoSize = false };
        se.Control.Margin = new Padding(3, 1, 3, 1);

        var panel = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            WrapContents = false,
            Margin = new Padding(3, 2, 3, 2),
        };
        panel.Controls.Add(label);
        panel.Controls.Add(se.Control);

        object def = _defaults != null ? field.GetValue(_defaults) : null;
        if (_defaults != null && HasDefaultValue(def))
        {
            var button = new Button
            {
                Text = "Default: " + FormatDefault(def),
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = new Padding(6, 1, 3, 1),
            };

            void Refresh()
            {
                object cur = SafeRead(se);
                bool stripped = WillBeStripped(cur);
                label.ForeColor = (stripped || ValuesEqual(cur, def)) ? SameAsDefaultColor : DiffersFromDefaultColor;
                StyleDefaultButton(button, subdued: !stripped);
            }

            button.Click += (_, _) => { se.Apply(def); Refresh(); };
            se.Subscribe(Refresh);
            Refresh();
            panel.Controls.Add(button);
        }
        return panel;
    }

    private static object SafeRead(SimpleEditor se)
    {
        try { return se.Read(); }
        catch { return null; }
    }

    /// <summary>A default "exists" when it is non-null and, for strings, non-empty.</summary>
    private static bool HasDefaultValue(object def)
    {
        if (def == null)
        {
            return false;
        }
        return def is string s ? !string.IsNullOrEmpty(s) : true;
    }

    /// <summary>
    /// Mirrors the mod's <c>JSONParser.ShouldOmit</c> for scalar values: a field is dropped from the
    /// saved (omitNulls) JSON when it is null (how an unset <c>Nullable&lt;T&gt;</c> boxes) or an empty
    /// string. Concrete values including <c>0</c>/<c>false</c> are written.
    /// </summary>
    internal static bool WillBeStripped(object value)
    {
        if (value == null)
        {
            return true;
        }
        return value is string s && s.Length == 0;
    }

    internal static bool ValuesEqual(object a, object b)
    {
        if (a == null && b == null)
        {
            return true;
        }
        if (a == null || b == null)
        {
            return false;
        }
        return a.Equals(b);
    }

    private static string FormatDefault(object def)
    {
        string s = def is IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : def.ToString();
        return s.Length > 24 ? s.Substring(0, 24) + "…" : s;
    }

    /// <summary>Legible "yellow" for a field whose value differs from (and overrides) the game default.</summary>
    internal static readonly System.Drawing.Color DiffersFromDefaultColor = System.Drawing.Color.Goldenrod;

    /// <summary>Grey for a field that matches the default or won't be written to the file.</summary>
    internal static readonly System.Drawing.Color SameAsDefaultColor = System.Drawing.SystemColors.GrayText;

    /// <summary>
    /// Style a "Default" reset button: <paramref name="subdued"/> makes it look less clickable (flat,
    /// greyed) - it still fires - otherwise it is a normal, prominent button.
    /// </summary>
    internal static void StyleDefaultButton(Button b, bool subdued)
    {
        if (subdued)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderColor = System.Drawing.SystemColors.ControlDark;
            b.FlatAppearance.BorderSize = 1;
            b.ForeColor = System.Drawing.SystemColors.GrayText;
            b.BackColor = System.Drawing.SystemColors.Control;
            b.UseVisualStyleBackColor = false;
        }
        else
        {
            b.FlatStyle = FlatStyle.Standard;
            b.ForeColor = System.Drawing.SystemColors.ControlText;
            b.UseVisualStyleBackColor = true;
        }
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
