using System.Reflection;
using System.Windows.Forms;
using TinyJson;
using TOTS_Editor.Services;

namespace TOTS_Editor.Forms;

/// <summary>
/// Embeddable editor for a single <c>ItemTypeData</c>: name/display/description plus a collapsible
/// section per aspect. The hosting view owns loading and saving; this panel just binds the DTO to
/// controls and commits control values back via <see cref="Commit"/>.
/// </summary>
public sealed class ItemEditorPanel : UserControl
{
    private readonly ItemCatalog _catalog;
    private readonly ItemTypeData _item;
    private readonly bool _isEdit;
    private readonly ItemTypeData _defaults;
    private readonly string _imageDir;

    private readonly TextBox _nameBox = new() { Width = 360 };
    private LocalizedFieldEditor _displayNameEditor;
    private LocalizedFieldEditor _descriptionEditor;
    private readonly List<AspectSection> _sections = new();
    private string _baseline;

    public ItemTypeData Item => _item;
    public string ItemName => _nameBox.Text.Trim();

    public ItemEditorPanel(ItemCatalog catalog, ItemTypeData item, bool isEdit, ItemTypeData defaults = null, string imageDir = null)
    {
        _catalog = catalog;
        _item = item;
        _isEdit = isEdit;
        _defaults = defaults;
        _imageDir = imageDir;
        Dock = DockStyle.Fill;
        Build();
        _baseline = SnapshotJson();
    }

    /// <summary>The JSON that Save would write right now (control values committed into the DTO).</summary>
    private string SnapshotJson()
    {
        Commit();
        return JSONParser.ToJSON(_item, omitNulls: true);
    }

    /// <summary>True when the current control values would change the file vs. the last load/save.</summary>
    public bool IsDirty => !string.Equals(SnapshotJson(), _baseline, StringComparison.Ordinal);

    /// <summary>Reset the dirty baseline to the current state (call after a successful Save).</summary>
    public void MarkClean() => _baseline = SnapshotJson();

    private void Build()
    {
        var body = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoScroll = true, WrapContents = false, Dock = DockStyle.Fill, Padding = new Padding(8) };

        _displayNameEditor = new LocalizedFieldEditor(_item.DisplayName, "displayName");
        _descriptionEditor = new LocalizedFieldEditor(_item.Description, "description", multiline: true);

        body.Controls.Add(UiHelpers.LabeledRow("Name (unique id)", _nameBox));
        body.Controls.Add(LabeledBlock("Display Name", _displayNameEditor.Control));
        body.Controls.Add(LabeledBlock("Description", _descriptionEditor.Control));

        _nameBox.Text = _item.Name ?? "";

        foreach ((FieldInfo has, FieldInfo data) in GetAspectPairs())
        {
            // The default aspect object (may be null when the item has no exported default, or the
            // default doesn't carry this aspect) - drives the per-field "Default: X" reset buttons.
            object aspectDefaults = _defaults != null ? data.GetValue(_defaults) : null;
            // Whether the exported default has this aspect enabled - drives the "Enable" toggle's
            // default affordance. Null when there is no exported default to compare against.
            bool? defaultEnabled = _defaults == null
                ? (bool?)null
                : (bool?)has.GetValue(_defaults) == true || aspectDefaults != null;
            var section = new AspectSection(_item, has, data, _catalog, _isEdit, aspectDefaults, defaultEnabled, _imageDir);
            _sections.Add(section);
            body.Controls.Add(section.Control);
        }

        Controls.Add(body);
    }

    /// <summary>Write all edited values back onto the bound <see cref="ItemTypeData"/>.</summary>
    public void Commit()
    {
        _item.Name = ItemName;
        _displayNameEditor.Apply(ref _item.DisplayName);
        _descriptionEditor.Apply(ref _item.Description);
        foreach (AspectSection section in _sections)
        {
            section.CommitTo();
        }
    }

    internal static IEnumerable<(FieldInfo has, FieldInfo data)> GetAspectPairs()
    {
        Type t = typeof(ItemTypeData);
        foreach (FieldInfo has in t.GetFields(BindingFlags.Instance | BindingFlags.Public)
                     .Where(f => f.Name.StartsWith("Has") && f.Name.EndsWith("Aspect") && f.FieldType == typeof(bool?)))
        {
            FieldInfo data = t.GetField(has.Name.Substring(3), BindingFlags.Instance | BindingFlags.Public);
            if (data != null)
            {
                yield return (has, data);
            }
        }
    }

    internal static string GetEnglish(LocalizableField field)
    {
        if (field == null)
        {
            return "";
        }
        foreach (var kv in field.GetTranslations())
        {
            if (LocalizableField.LanguageToCode(kv.Key) == "en")
            {
                return kv.Value;
            }
        }
        return "";
    }

    /// <summary>A bold caption above a (possibly multi-row) editor control.</summary>
    private static Control LabeledBlock(string caption, Control editor)
    {
        var panel = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(2, 4, 2, 6) };
        panel.Controls.Add(new Label { Text = caption, AutoSize = true, Font = new System.Drawing.Font(DefaultFont, System.Drawing.FontStyle.Bold) });
        panel.Controls.Add(editor);
        return panel;
    }
}
