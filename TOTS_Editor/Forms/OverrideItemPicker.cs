using System.Windows.Forms;
using TinyJson;
using TOTS_Editor.Services;

namespace TOTS_Editor.Forms;

/// <summary>
/// Modal picker over the game's exported item defaults (Exported/ItemTypes). Choosing one lets the
/// caller start a partial-override file for that game item (same Name + Guid) so its fields inherit
/// the game values until the modder overrides them.
/// </summary>
internal sealed class OverrideItemPicker : Form
{
    private sealed class Entry
    {
        public string Path;
        public ItemTypeData Data;
        public string Label;
        public string Key;
        public override string ToString() => Label;
    }

    private readonly List<Entry> _all = new();
    private readonly TextBox _search = new() { Dock = DockStyle.Top, PlaceholderText = "Search game items…" };
    private readonly ListBox _list = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    private Entry _selected;

    private OverrideItemPicker(ExportedData exported)
    {
        Text = "Override a game item";
        Width = 460;
        Height = 560;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        MaximizeBox = false;

        LoadEntries(exported);

        var ok = new Button { Text = "Override selected", DialogResult = DialogResult.OK, AutoSize = true, Margin = new Padding(4) };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, AutoSize = true, Margin = new Padding(4) };
        AcceptButton = ok;
        CancelButton = cancel;

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, AutoSize = true, Padding = new Padding(6) };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);

        _search.TextChanged += (_, _) => ApplyFilter();
        _list.DoubleClick += (_, _) => { if (_list.SelectedItem != null) { _selected = (Entry)_list.SelectedItem; DialogResult = DialogResult.OK; } };
        ok.Click += (_, _) => _selected = _list.SelectedItem as Entry;

        var root = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
        root.Controls.Add(_list);
        root.Controls.Add(_search);

        Controls.Add(root);
        Controls.Add(buttons);

        ApplyFilter();
    }

    /// <summary>Show the picker; returns the chosen default item and its file path, or null if cancelled.</summary>
    public static (ItemTypeData data, string path)? Pick(IWin32Window owner, ExportedData exported)
    {
        using var dlg = new OverrideItemPicker(exported);
        if (dlg._all.Count == 0)
        {
            MessageBox.Show(owner, "No exported game items were found to override.\n\nExport the game data first (the editor's start screen explains how).",
                "Nothing to override", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return null;
        }
        if (dlg.ShowDialog(owner) == DialogResult.OK && dlg._selected != null)
        {
            return (dlg._selected.Data, dlg._selected.Path);
        }
        return null;
    }

    private void LoadEntries(ExportedData exported)
    {
        string dir = exported?.ItemsDir;
        if (dir == null || !Directory.Exists(dir))
        {
            return;
        }
        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(dir, "*_itemType.json", SearchOption.AllDirectories);
        }
        catch
        {
            return;
        }

        foreach (string file in files)
        {
            try
            {
                ItemTypeData data = File.ReadAllText(file).FromJson<ItemTypeData>();
                if (data == null || string.IsNullOrWhiteSpace(data.Name))
                {
                    continue;
                }
                string display = ItemEditorPanel.GetEnglish(data.DisplayName);
                string label = string.IsNullOrWhiteSpace(display) ? data.Name : $"{display}  ({data.Name})";
                _all.Add(new Entry { Path = file, Data = data, Label = label, Key = label.ToLowerInvariant() });
            }
            catch
            {
                // skip unparseable exports
            }
        }
        _all.Sort((a, b) => string.Compare(a.Label, b.Label, StringComparison.OrdinalIgnoreCase));
    }

    private void ApplyFilter()
    {
        string q = _search.Text.Trim().ToLowerInvariant();
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (Entry e in _all)
        {
            if (q.Length == 0 || e.Key.Contains(q))
            {
                _list.Items.Add(e);
            }
        }
        if (_list.Items.Count > 0)
        {
            _list.SelectedIndex = 0;
        }
        _list.EndUpdate();
    }
}
