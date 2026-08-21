using System.Drawing;
using System.Windows.Forms;
using TinyJson;
using TOTS_Editor.Services;

namespace TOTS_Editor.Forms;

/// <summary>
/// Shops category: a vertical list of the shop-stock files in the mod folder with an inline editor,
/// plus "New Shop Stock" to start a fresh entry.
/// </summary>
public sealed class ShopsView : UserControl, IEditorHostView
{
    private readonly ItemCatalog _catalog;
    private readonly string _modFolder;
    private readonly Action _onChanged;

    private readonly TextBox _search = new() { Dock = DockStyle.Fill, PlaceholderText = "Search shops…" };
    private readonly FlowLayoutPanel _list = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
    private readonly Panel _editorHost = new() { Dock = DockStyle.Fill };
    private readonly Label _empty = new() { Dock = DockStyle.Fill, Text = "No shop stock selected.\n\nSelect one on the left, or click \"New Shop Stock\".", TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.Gray };
    private readonly Button _saveButton = new() { Text = "Save shop stock", AutoSize = true, Enabled = false };
    private readonly Button _deleteButton = new() { Text = "Delete", AutoSize = true, Enabled = false };
    private readonly Label _status = new() { AutoSize = true, ForeColor = Color.Gray, Padding = new Padding(8, 8, 0, 0) };
    private readonly Label _warnings = new() { AutoSize = true, ForeColor = Color.Firebrick, Padding = new Padding(8, 4, 8, 2), Visible = false };

    private readonly List<(Button button, string key)> _rows = new();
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
        var newButton = new Button { Text = "＋  New Shop Stock", Dock = DockStyle.Fill, Height = 36 };
        newButton.Click += (_, _) => NewShop();
        _search.TextChanged += (_, _) => ApplyFilter();

        var left = new TableLayoutPanel { Dock = DockStyle.Left, Width = 240, ColumnCount = 1, RowCount = 3 };
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.Controls.Add(newButton, 0, 0);
        left.Controls.Add(_search, 0, 1);
        left.Controls.Add(_list, 0, 2);

        var saveBar = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        _saveButton.Click += (_, _) => Save();
        _deleteButton.Click += (_, _) => DeleteCurrent();
        saveBar.Controls.Add(_saveButton);
        saveBar.Controls.Add(_deleteButton);
        saveBar.Controls.Add(_status);

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        bottom.Controls.Add(_warnings);
        bottom.Controls.Add(saveBar);

        _editorHost.Controls.Add(_empty);

        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.Add(_editorHost);
        right.Controls.Add(bottom);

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
        _rows.Clear();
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
            _rows.Add((button, (label + " " + UiHelpers.RelativeTo(_modFolder, file)).ToLowerInvariant()));
            _list.Controls.Add(button);
        }

        ApplyFilter();

        if (_current == null)
        {
            Button first = _rows.FirstOrDefault(r => r.button.Visible).button;
            if (first != null)
            {
                SelectShop(first);
            }
        }
    }

    /// <summary>Show only the shop-stock files matching the search box (visibility only - no re-parse).</summary>
    private void ApplyFilter()
    {
        string q = _search.Text.Trim().ToLowerInvariant();
        _list.SuspendLayout();
        try
        {
            foreach ((Button button, string key) in _rows)
            {
                button.Visible = q.Length == 0 || key.Contains(q);
            }
        }
        finally
        {
            _list.ResumeLayout(true);
        }
    }

    /// <summary>Guard navigating away from a dirty editor. See <see cref="IEditorHostView"/>.</summary>
    public bool ConfirmClose()
    {
        if (_current == null || !_current.IsDirty)
        {
            return true;
        }
        switch (UiHelpers.AskSaveDiscardCancel(this))
        {
            case DialogResult.Yes:
                return Save();
            case DialogResult.No:
                _current.MarkClean(); // discard: drop the baseline so a later reselect won't re-prompt
                return true;
            default:
                return false;
        }
    }

    private void SelectShop(Button button)
    {
        if (!ConfirmClose())
        {
            return;
        }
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
            _deleteButton.Enabled = true;
            _status.Text = "";
            ShowWarnings(null);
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

    /// <summary>Permanently delete the selected shop-stock file after confirmation.</summary>
    private void DeleteCurrent()
    {
        if (_current == null)
        {
            return;
        }
        string label = _currentPath != null ? "\"" + Path.GetFileName(_currentPath).Replace("_shopStock.json", "") + "\"" : "this shop stock";
        string detail = _currentPath != null ? "\n\nThis permanently deletes:\n" + Path.GetFileName(_currentPath) : "";
        if (MessageBox.Show(this, "Delete " + label + "?" + detail, "Delete shop stock",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
        {
            return;
        }

        if (_currentPath != null && File.Exists(_currentPath))
        {
            try
            {
                File.Delete(_currentPath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Couldn't delete the file:\n" + ex.Message, "Delete error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
        }

        _current = null;
        _currentPath = null;
        _editorHost.Controls.Clear();
        _editorHost.Controls.Add(_empty);
        _saveButton.Enabled = false;
        _deleteButton.Enabled = false;
        ShowWarnings(null);
        _onChanged?.Invoke();
        RefreshList();
        _status.Text = "Deleted " + label;
    }

    private void NewShop()
    {
        if (!ConfirmClose())
        {
            return;
        }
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

    private bool Save()
    {
        if (_current == null)
        {
            return true;
        }
        _current.Commit();
        if (_current.OwnerId.Length == 0 || _current.ItemName.Length == 0)
        {
            MessageBox.Show(this, "Shop owner id and item are both required.", "Missing info", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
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
            return false;
        }

        _currentPath = path;
        _current.MarkClean();
        _status.Text = "Saved " + Path.GetFileName(path);
        _onChanged?.Invoke();
        RefreshList();
        ShowWarnings(Validation.ValidateShop(_current.Data, _catalog));
        return true;
    }

    private void ShowWarnings(List<string> warnings)
    {
        if (warnings == null || warnings.Count == 0)
        {
            _warnings.Visible = false;
            _warnings.Text = "";
            return;
        }
        _warnings.Text = "⚠ " + string.Join(Environment.NewLine + "⚠ ", warnings);
        _warnings.Visible = true;
    }
}
