using System.Windows.Forms;
using TinyJson;
using TOTS_Editor.Services;

namespace TOTS_Editor.Forms;

/// <summary>
/// Embeddable editor for one shop's stock (owner + item + tiers). The hosting view owns loading and
/// saving; call <see cref="Commit"/> to write control values back into <see cref="Data"/>.
/// </summary>
public sealed class ShopStockEditorPanel : UserControl
{
    private readonly ItemCatalog _catalog;
    private readonly ShopStockData _data;

    private readonly ComboBox _ownerBox = new() { Width = 300, DropDownStyle = ComboBoxStyle.DropDown };
    private readonly ComboBox _itemBox = new() { Width = 300, DropDownStyle = ComboBoxStyle.DropDown };
    private readonly Label _itemDisplayLabel = new() { AutoSize = true, ForeColor = System.Drawing.Color.Gray, Padding = new System.Windows.Forms.Padding(6, 6, 0, 0) };
    private readonly ListBox _tierList = new() { Width = 130, Dock = DockStyle.Left };
    private readonly Panel _host = new() { Dock = DockStyle.Fill, AutoScroll = true };

    private readonly List<ItemData> _tiers = new();
    private readonly List<ReflectionFieldEditor> _editors = new();
    private string _baseline;

    public ShopStockData Data => _data;
    public string OwnerId => _ownerBox.Text.Trim();
    public string ItemName => _itemBox.Text.Trim();

    public ShopStockEditorPanel(ItemCatalog catalog, ShopStockData data)
    {
        _catalog = catalog;
        _data = data;
        Dock = DockStyle.Fill;
        Build();
        _baseline = SnapshotJson();
    }

    /// <summary>The JSON that Save would write right now (control values committed into the DTO).</summary>
    private string SnapshotJson()
    {
        Commit();
        return JSONParser.ToJSON(_data, omitNulls: true);
    }

    /// <summary>True when the current control values would change the file vs. the last load/save.</summary>
    public bool IsDirty => !string.Equals(SnapshotJson(), _baseline, StringComparison.Ordinal);

    /// <summary>Reset the dirty baseline to the current state (call after a successful Save).</summary>
    public void MarkClean() => _baseline = SnapshotJson();

    private void Build()
    {
        foreach (string o in _catalog.ShopOwnerIds)
        {
            _ownerBox.Items.Add(o);
        }
        foreach (string i in _catalog.ItemNames)
        {
            _itemBox.Items.Add(i);
        }
        _ownerBox.Text = _data.OwnerID ?? "";
        _itemBox.Text = _data.ItemName ?? "";

        var header = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Top, Padding = new Padding(8) };
        header.Controls.Add(UiHelpers.LabeledRow("Shop owner id", _ownerBox, 120));

        var itemRow = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = new Padding(2) };
        itemRow.Controls.Add(new Label { Text = "Item sold", Width = 120, TextAlign = System.Drawing.ContentAlignment.MiddleLeft, AutoSize = false });
        itemRow.Controls.Add(_itemBox);
        itemRow.Controls.Add(_itemDisplayLabel);
        header.Controls.Add(itemRow);

        _itemBox.TextChanged += (_, _) => UpdateItemDisplay();
        UpdateItemDisplay();

        var tierButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true };
        var addTier = new Button { Text = "Add tier", AutoSize = true };
        addTier.Click += (_, _) => { AddTier(NewTier()); _tierList.SelectedIndex = _tiers.Count - 1; };
        var removeTier = new Button { Text = "Remove tier", AutoSize = true };
        removeTier.Click += (_, _) => RemoveSelectedTier();
        tierButtons.Controls.Add(addTier);
        tierButtons.Controls.Add(removeTier);

        var left = new Panel { Dock = DockStyle.Left, Width = 130 };
        left.Controls.Add(_tierList);
        left.Controls.Add(tierButtons);

        var split = new Panel { Dock = DockStyle.Fill };
        split.Controls.Add(_host);
        split.Controls.Add(left);

        _tierList.SelectedIndexChanged += (_, _) => ShowTier(_tierList.SelectedIndex);

        Controls.Add(split);
        Controls.Add(header);
        split.BringToFront();

        ItemData[] initial = _data.Items ?? Array.Empty<ItemData>();
        if (initial.Length == 0)
        {
            initial = new[] { NewTier() };
        }
        foreach (ItemData tier in initial)
        {
            AddTier(tier);
        }
        if (_tiers.Count > 0)
        {
            _tierList.SelectedIndex = 0;
        }
    }

    public void Commit()
    {
        foreach (ReflectionFieldEditor editor in _editors)
        {
            editor.Commit();
        }
        _data.OwnerID = OwnerId;
        _data.ItemName = ItemName;
        _data.Items = _tiers.ToArray();
    }

    private void UpdateItemDisplay()
    {
        string name = _itemBox.Text.Trim();
        _itemDisplayLabel.Text = name.Length > 0 && _catalog.ItemDisplayNames.TryGetValue(name, out string dn) && !string.IsNullOrWhiteSpace(dn)
            ? "→ " + dn
            : "";
    }

    private static ItemData NewTier() => new()
    {
        MinRelationshipLevel = 0,
        MaxRelationshipLevel = 10,
        MinStockCount = 1,
        MaxStockCount = 5,
        BaseCost = 10,
    };

    private void AddTier(ItemData tier)
    {
        _tiers.Add(tier);
        var editor = new ReflectionFieldEditor(tier, _catalog);
        editor.Control.Dock = DockStyle.Top;
        editor.Control.Visible = false;
        _editors.Add(editor);
        _host.Controls.Add(editor.Control);
        RefreshTierLabels();
    }

    private void RemoveSelectedTier()
    {
        int idx = _tierList.SelectedIndex;
        if (idx < 0 || idx >= _tiers.Count)
        {
            return;
        }
        _host.Controls.Remove(_editors[idx].Control);
        _editors.RemoveAt(idx);
        _tiers.RemoveAt(idx);
        RefreshTierLabels();
        if (_tiers.Count > 0)
        {
            _tierList.SelectedIndex = Math.Min(idx, _tiers.Count - 1);
        }
    }

    private void RefreshTierLabels()
    {
        _tierList.BeginUpdate();
        _tierList.Items.Clear();
        for (int i = 0; i < _tiers.Count; i++)
        {
            _tierList.Items.Add($"Tier {i + 1}");
        }
        _tierList.EndUpdate();
    }

    private void ShowTier(int idx)
    {
        for (int i = 0; i < _editors.Count; i++)
        {
            _editors[i].Control.Visible = i == idx;
        }
    }
}
