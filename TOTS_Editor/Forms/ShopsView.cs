using System.Drawing;
using System.Windows.Forms;
using TinyJson;
using TOTS_Editor.Services;

namespace TOTS_Editor.Forms;

/// <summary>
/// Shops category: a vertical list of the shop-stock files in the mod folder with an inline editor,
/// plus "New Shop Stock" to start a fresh entry.
/// </summary>
public sealed class ShopsView : UserControl
{
    private readonly ItemCatalog _catalog;
    private readonly string _modFolder;
    private readonly Action _onChanged;

    private readonly FlowLayoutPanel _list = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
    private readonly Panel _editorHost = new() { Dock = DockStyle.Fill };
    private readonly Label _empty = new() { Dock = DockStyle.Fill, Text = "No shop stock selected.\n\nSelect one on the left, or click \"New Shop Stock\".", TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.Gray };
    private readonly Button _saveButton = new() { Text = "Save shop stock", AutoSize = true, Enabled = false };
    private readonly Label _status = new() { AutoSize = true, ForeColor = Color.Gray, Padding = new Padding(8, 8, 0, 0) };

    private readonly ToolTip _tips = new();
    private ShopStockEditorPanel _current;
    private string _currentPath;
    private Button _selectedButton;

    public ShopsView(ItemCatalog catalog, string modFolder, Action onChanged)
    {
        _catalog = catalog;
        _modFolder = modFolder;
        _onChanged = onChanged;
        Dock = DockStyle.Fill;
        Build();
        RefreshList();
    }

    private void Build()
    {
        var newButton = new Button { Text = "＋  New Shop Stock", Dock = DockStyle.Top, Height = 36 };
        newButton.Click += (_, _) => NewShop();

        var left = new Panel { Dock = DockStyle.Left, Width = 240 };
        left.Controls.Add(_list);
        left.Controls.Add(newButton);

        var saveBar = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
        _saveButton.Click += (_, _) => Save();
        saveBar.Controls.Add(_saveButton);
        saveBar.Controls.Add(_status);

        _editorHost.Controls.Add(_empty);

        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.Add(_editorHost);
        right.Controls.Add(saveBar);

        Controls.Add(right);
        Controls.Add(new Splitter { Dock = DockStyle.Left, Width = 4 });
        Controls.Add(left);
    }

    private void RefreshList()
    {
        _list.SuspendLayout();
        try
        {
            RefreshListCore();
        }
        finally
        {
            _list.ResumeLayout(true);
        }
    }

    private void RefreshListCore()
    {
        _list.Controls.Clear();
        _selectedButton = null;

        if (string.IsNullOrWhiteSpace(_modFolder) || !Directory.Exists(_modFolder))
        {
            _list.Controls.Add(new Label { Text = "Mod folder not set / found.", AutoSize = true, ForeColor = Color.Gray, Margin = new Padding(6) });
            return;
        }

        // Recurse subfolders (so the plugins root shows every mod's shop stock); skip the
        // ModdingTools reference dumps.
        string[] files = Directory.GetFiles(_modFolder, "*_shopStock.json", SearchOption.AllDirectories)
            .Where(f => !UiHelpers.IsReferenceDump(f))
            .OrderBy(f => UiHelpers.RelativeTo(_modFolder, f), StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (files.Length == 0)
        {
            _list.Controls.Add(new Label { Text = "No shop stock yet.\nClick \"New Shop Stock\".", AutoSize = true, ForeColor = Color.Gray, Margin = new Padding(6) });
            return;
        }

        foreach (string file in files)
        {
            string label = Path.GetFileName(file).Replace("_shopStock.json", "");
            var button = new Button
            {
                Text = label,
                Tag = file,
                Width = 214,
                Height = 40,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(2),
            };
            button.Click += (_, _) => SelectShop(button);
            _tips.SetToolTip(button, UiHelpers.RelativeTo(_modFolder, file));
            _list.Controls.Add(button);
        }

        if (_current == null && _list.Controls.Count > 0 && _list.Controls[0] is Button first && first.Tag is string)
        {
            SelectShop(first);
        }
    }

    private void SelectShop(Button button)
    {
        string path = (string)button.Tag;
        try
        {
            ShopStockData data = File.ReadAllText(path).FromJson<ShopStockData>();
            _currentPath = path;
            ShowEditor(data);
            Highlight(button);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Couldn't open shop stock:\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ShowEditor(ShopStockData data)
    {
        // Batch the swap so the AutoSize editor tree lays out once instead of on every control add.
        _editorHost.SuspendLayout();
        try
        {
            _editorHost.Controls.Clear();
            _current = new ShopStockEditorPanel(_catalog, data);
            _editorHost.Controls.Add(_current);
            _saveButton.Enabled = true;
            _status.Text = "";
        }
        finally
        {
            _editorHost.ResumeLayout(true);
        }
    }

    private void Highlight(Button button)
    {
        if (_selectedButton != null)
        {
            _selectedButton.BackColor = SystemColors.Control;
            _selectedButton.Font = new Font(_selectedButton.Font, FontStyle.Regular);
        }
        _selectedButton = button;
        button.BackColor = SystemColors.Highlight;
        button.ForeColor = SystemColors.ControlText;
        button.Font = new Font(button.Font, FontStyle.Bold);
    }

    private void NewShop()
    {
        var data = new ShopStockData();
        data.Initialize();
        _currentPath = null;
        ShowEditor(data);
        if (_selectedButton != null)
        {
            _selectedButton.BackColor = SystemColors.Control;
            _selectedButton = null;
        }
    }

    private void Save()
    {
        if (_current == null)
        {
            return;
        }
        _current.Commit();
        if (_current.OwnerId.Length == 0 || _current.ItemName.Length == 0)
        {
            MessageBox.Show(this, "Shop owner id and item are both required.", "Missing info", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        // Save back to the file's own folder when editing an existing entry; new entries go to the
        // chosen mod-folder root.
        string dir = _currentPath != null ? Path.GetDirectoryName(_currentPath) : _modFolder;
        string path = Path.Combine(dir, $"{_current.OwnerId}_{_current.ItemName}_shopStock.json");
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(path, JSONParser.ToJSON(_current.Data, omitNulls: true));

            if (_currentPath != null && !UiHelpers.PathsEqual(_currentPath, path) && File.Exists(_currentPath))
            {
                try { File.Delete(_currentPath); } catch { /* leave the old file if it's locked */ }
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Failed to save:\n" + ex.Message, "Save error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        _currentPath = path;
        _status.Text = "Saved " + Path.GetFileName(path);
        _onChanged?.Invoke();
        RefreshList();
    }
}
