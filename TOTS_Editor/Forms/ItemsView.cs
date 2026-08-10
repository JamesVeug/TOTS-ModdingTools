using System.Drawing;
using System.Windows.Forms;
using TinyJson;
using TOTS_Editor.Services;

namespace TOTS_Editor.Forms;

/// <summary>
/// Items category: a vertical list of the items in the mod folder (icon + name, single selection)
/// with their editor shown inline on the right, plus "New Item" which clones an existing .json
/// template and renames it.
/// </summary>
public sealed class ItemsView : UserControl
{
    private readonly ItemCatalog _catalog;
    private readonly string _modFolder;
    private readonly ExportedData _exported;
    private readonly Action _onChanged;

    private readonly FlowLayoutPanel _list = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
    private readonly Panel _editorHost = new() { Dock = DockStyle.Fill };
    private readonly Label _empty = new() { Dock = DockStyle.Fill, Text = "No item selected.\n\nSelect an item on the left, or click \"New Item\".", TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.Gray };
    private readonly Button _saveButton = new() { Text = "Save item", AutoSize = true, Enabled = false };
    private readonly Label _status = new() { AutoSize = true, ForeColor = Color.Gray, Padding = new Padding(8, 8, 0, 0) };

    private readonly ToolTip _tips = new();
    private ItemEditorPanel _current;
    private string _currentPath;
    private Button _selectedButton;

    public ItemsView(ItemCatalog catalog, string modFolder, ExportedData exported, Action onChanged)
    {
        _catalog = catalog;
        _modFolder = modFolder;
        _exported = exported;
        _onChanged = onChanged;
        Dock = DockStyle.Fill;
        Build();
        RefreshList();
    }

    private void Build()
    {
        var newButton = new Button { Text = "＋  New Item", Dock = DockStyle.Top, Height = 36 };
        newButton.Click += (_, _) => NewItem();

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

        var splitter = new Splitter { Dock = DockStyle.Left, Width = 4 };

        Controls.Add(right);
        Controls.Add(splitter);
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

        // Recurse subfolders so choosing the plugins root shows items across every mod. Skip the
        // ModdingTools reference dumps (Exported/Examples) - those are read-only source material,
        // not the user's editable mod content (use "New Item" to clone from them).
        string[] files = Directory.GetFiles(_modFolder, "*_itemType.json", SearchOption.AllDirectories)
            .Where(f => !UiHelpers.IsReferenceDump(f))
            .OrderBy(f => UiHelpers.RelativeTo(_modFolder, f), StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (files.Length == 0)
        {
            _list.Controls.Add(new Label { Text = "No items yet.\nClick \"New Item\".", AutoSize = true, ForeColor = Color.Gray, Margin = new Padding(6) });
            return;
        }

        foreach (string file in files)
        {
            _list.Controls.Add(BuildItemButton(file));
        }

        // Auto-select the first item so the editor isn't empty on open.
        if (_current == null && _list.Controls.Count > 0 && _list.Controls[0] is Button first && first.Tag is string)
        {
            SelectItem(first);
        }
    }

    private Button BuildItemButton(string file)
    {
        string display = Path.GetFileName(file);
        Image icon = null;
        try
        {
            ItemTypeData data = File.ReadAllText(file).FromJson<ItemTypeData>();
            string dn = ItemEditorPanel.GetEnglish(data?.DisplayName);
            display = !string.IsNullOrWhiteSpace(dn) ? dn : (data?.Name ?? display);
            icon = LoadItemIcon(file, data);
        }
        catch
        {
            // Fall back to the file name.
        }

        var button = new Button
        {
            Text = "  " + display,
            Tag = file,
            Width = 214,
            Height = 44,
            TextAlign = ContentAlignment.MiddleLeft,
            ImageAlign = ContentAlignment.MiddleLeft,
            TextImageRelation = TextImageRelation.ImageBeforeText,
            Image = icon,
            FlatStyle = FlatStyle.Standard,
            Margin = new Padding(2),
        };
        button.Click += (_, _) => SelectItem(button);
        _tips.SetToolTip(button, UiHelpers.RelativeTo(_modFolder, file));
        return button;
    }

    private Image LoadItemIcon(string jsonPath, ItemTypeData data)
    {
        string iconName = data?.PreviewAspect?.AutoGeneratedIcon;
        if (string.IsNullOrWhiteSpace(iconName))
        {
            iconName = data?.PreviewAspect?.Icon;
        }
        if (string.IsNullOrWhiteSpace(iconName))
        {
            return null;
        }

        foreach (string dir in new[] { Path.GetDirectoryName(jsonPath), _exported?.ItemsDir })
        {
            if (dir == null)
            {
                continue;
            }
            Image img = UiHelpers.LoadIconUnlocked(Path.Combine(dir, iconName));
            if (img != null)
            {
                return img;
            }
        }
        return null;
    }

    private void SelectItem(Button button)
    {
        string path = (string)button.Tag;
        try
        {
            // FromJson already ran Initialize() (IInitializable) and then populated localized fields
            // from the file - do NOT call Initialize() again or it wipes DisplayName/Description.
            ItemTypeData item = File.ReadAllText(path).FromJson<ItemTypeData>();
            // The game's exported item (matched on Name+Guid) supplies the per-field default values.
            ItemTypeData defaults = _exported?.GetDefaultItem(item);
            ShowEditor(item, path, isEdit: true, defaults);
            Highlight(button);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Couldn't open item:\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ShowEditor(ItemTypeData item, string path, bool isEdit, ItemTypeData defaults = null)
    {
        // The item editor is a deep tree of AutoSize panels; adding it while layout is live makes
        // every ancestor re-layout repeatedly. Batch the swap into a single layout pass.
        _editorHost.SuspendLayout();
        try
        {
            _editorHost.Controls.Clear();
            _current = new ItemEditorPanel(_catalog, item, isEdit, defaults);
            _currentPath = path;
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

    private void Save()
    {
        if (_current == null)
        {
            return;
        }
        _current.Commit();
        string name = _current.ItemName;
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show(this, "Name is required.", "Missing name", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        // Save back to the item's own folder (it may live in a mod subfolder); only brand-new
        // items with no source file go to the chosen mod-folder root.
        string dir = _currentPath != null ? Path.GetDirectoryName(_currentPath) : _modFolder;
        string path = Path.Combine(dir, name + "_itemType.json");
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(path, JSONParser.ToJSON(_current.Item, omitNulls: true));

            // If the item was renamed, remove the old file so the game doesn't load both.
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
        ReselectByPath(path);
    }

    private void NewItem()
    {
        string templatesDir = _exported?.ItemsDir != null && Directory.Exists(_exported.ItemsDir) ? _exported.ItemsDir : _modFolder;
        using var dlg = new OpenFileDialog
        {
            Title = "Choose an existing item to clone as a template",
            Filter = "Item files (*_itemType.json)|*_itemType.json",
            InitialDirectory = Directory.Exists(templatesDir) ? templatesDir : GamePaths.PluginsDir,
        };
        if (dlg.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        ItemTypeData template;
        try
        {
            template = File.ReadAllText(dlg.FileName).FromJson<ItemTypeData>();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Couldn't read the template:\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        string suggested = (template.Name ?? "New_Item") + "_Copy";
        string name = Prompt.Text(this, "New item", "Name for the new item (unique id):", suggested);
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        template.Name = name.Trim();
        string path = Path.Combine(_modFolder, template.Name + "_itemType.json");
        if (File.Exists(path) &&
            MessageBox.Show(this, "An item named that already exists. Overwrite?", "Exists", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(_modFolder);
            CopyReferencedIcons(template, Path.GetDirectoryName(dlg.FileName), _modFolder);
            File.WriteAllText(path, JSONParser.ToJSON(template, omitNulls: true));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Failed to create the item:\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        _onChanged?.Invoke();
        RefreshList();
        ReselectByPath(path);
    }

    private void ReselectByPath(string path)
    {
        foreach (Control c in _list.Controls)
        {
            if (c is Button b && (string)b.Tag == path)
            {
                SelectItem(b);
                return;
            }
        }
    }

    private static void CopyReferencedIcons(ItemTypeData item, string fromDir, string toDir)
    {
        if (fromDir == null || item.PreviewAspect == null || string.Equals(Path.GetFullPath(fromDir), Path.GetFullPath(toDir), StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        foreach (string name in new[] { item.PreviewAspect.Icon, item.PreviewAspect.HighResIcon, item.PreviewAspect.AutoGeneratedIcon })
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }
            string src = Path.Combine(fromDir, name);
            string dst = Path.Combine(toDir, name);
            if (File.Exists(src) && !File.Exists(dst))
            {
                try { File.Copy(src, dst); } catch { /* best effort */ }
            }
        }
    }
}
