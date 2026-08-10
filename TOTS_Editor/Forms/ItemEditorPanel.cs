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

    private readonly TextBox _nameBox = new() { Width = 360 };
    private readonly TextBox _displayNameBox = new() { Width = 360 };
    private readonly TextBox _descriptionBox = new() { Width = 360, Multiline = true, Height = 48, ScrollBars = ScrollBars.Vertical };
    private readonly List<AspectSection> _sections = new();

    public ItemTypeData Item => _item;
    public string ItemName => _nameBox.Text.Trim();

    public ItemEditorPanel(ItemCatalog catalog, ItemTypeData item, bool isEdit, ItemTypeData defaults = null)
    {
        _catalog = catalog;
        _item = item;
        _isEdit = isEdit;
        _defaults = defaults;
        Dock = DockStyle.Fill;
        Build();
    }

    private void Build()
    {
        var body = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoScroll = true, WrapContents = false, Dock = DockStyle.Fill, Padding = new Padding(8) };

        body.Controls.Add(UiHelpers.LabeledRow("Name (unique id)", _nameBox));
        body.Controls.Add(UiHelpers.LabeledRow("Display Name (EN)", _displayNameBox));
        body.Controls.Add(UiHelpers.LabeledRow("Description (EN)", _descriptionBox));

        _nameBox.Text = _item.Name ?? "";
        _displayNameBox.Text = GetEnglish(_item.DisplayName);
        _descriptionBox.Text = GetEnglish(_item.Description);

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
            var section = new AspectSection(_item, has, data, _catalog, _isEdit, aspectDefaults, defaultEnabled);
            _sections.Add(section);
            body.Controls.Add(section.Control);
        }

        Controls.Add(body);
    }

    /// <summary>Write all edited values back onto the bound <see cref="ItemTypeData"/>.</summary>
    public void Commit()
    {
        _item.Name = ItemName;
        SetEnglish(ref _item.DisplayName, "displayName", _displayNameBox.Text);
        SetEnglish(ref _item.Description, "description", _descriptionBox.Text);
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

    internal static void SetEnglish(ref LocalizableField field, string englishFieldName, string value)
    {
        field ??= new LocalizableField(englishFieldName);
        if (!string.IsNullOrEmpty(value))
        {
            field.SetValueWithLanguageCode("en", value);
        }
    }
}
