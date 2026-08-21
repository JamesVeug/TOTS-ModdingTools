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
public sealed class ItemsView : UserControl, IEditorHostView
{
    private readonly ItemCatalog _catalog;
    private readonly string _modFolder;
    private readonly ExportedData _exported;
    private readonly Action _onChanged;

    private readonly TextBox _search = new() { Dock = DockStyle.Fill, PlaceholderText = "Search items…" };
    private readonly FlowLayoutPanel _list = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
    private readonly Panel _editorHost = new() { Dock = DockStyle.Fill };
    private readonly Label _empty = new() { Dock = DockStyle.Fill, Text = "No item selected.\n\nSelect an item on the left, or click \"New Item\".", TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.Gray };
    private readonly Button _saveButton = new() { Text = "Save item", AutoSize = true, Enabled = false };
    private readonly Button _duplicateButton = new() { Text = "Duplicate", AutoSize = true, Enabled = false };
    private readonly Button _resetButton = new() { Text = "Reset to default", AutoSize = true, Enabled = false };
    private readonly Button _deleteButton = new() { Text = "Delete", AutoSize = true, Enabled = false };
    private readonly Label _status = new() { AutoSize = true, ForeColor = Color.Gray, Padding = new Padding(8, 8, 0, 0) };
    private readonly Label _warnings = new() { AutoSize = true, ForeColor = Color.Firebrick, Padding = new Padding(8, 4, 8, 2), Visible = false };

    private readonly List<(Button button, string key)> _rows = new();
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
        var newButton = new Button { Text = "＋  New Item", Dock = DockStyle.Fill, Height = 34 };
        newButton.Click += (_, _) => NewItem();
        var overrideButton = new Button { Text = "Override game item…", Dock = DockStyle.Fill, Height = 30 };
        overrideButton.Click += (_, _) => OverrideItem();
        _search.TextChanged += (_, _) => ApplyFilter();

        // New / Override / search / list stacked unambiguously (docking order in a plain Panel is fiddly).
        var left = new TableLayoutPanel { Dock = DockStyle.Left, Width = 240, ColumnCount = 1, RowCount = 4 };
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.Controls.Add(newButton, 0, 0);
        left.Controls.Add(overrideButton, 0, 1);
        left.Controls.Add(_search, 0, 2);
        left.Controls.Add(_list, 0, 3);

        var saveBar = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        _saveButton.Click += (_, _) => Save();
        _duplicateButton.Click += (_, _) => DuplicateCurrent();
        _resetButton.Click += (_, _) => ResetToDefault();
        _deleteButton.Click += (_, _) => DeleteCurrent();
        saveBar.Controls.Add(_saveButton);
        saveBar.Controls.Add(_duplicateButton);
        saveBar.Controls.Add(_resetButton);
        saveBar.Controls.Add(_deleteButton);
        saveBar.Controls.Add(_status);

        // Warnings sit just above the save bar; both stacked at the bottom of the right pane.
        var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        bottom.Controls.Add(_warnings);
        bottom.Controls.Add(saveBar);

        _editorHost.Controls.Add(_empty);

        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.Add(_editorHost);
        right.Controls.Add(bottom);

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
        _rows.Clear();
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
            Button b = BuildItemButton(file);
            string key = (b.Text + " " + UiHelpers.RelativeTo(_modFolder, file)).ToLowerInvariant();
            _rows.Add((b, key));
            _list.Controls.Add(b);
        }

        ApplyFilter();

        // Auto-select the first visible item so the editor isn't empty on open.
        if (_current == null)
        {
            Button first = _rows.FirstOrDefault(r => r.button.Visible).button;
            if (first != null)
            {
                SelectItem(first);
            }
        }
    }

    /// <summary>Show only the items whose name or path matches the search box (visibility only - no re-parse).</summary>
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
        // Not beside the JSON or in the export dir - fall back to the recursive plugins-tree search the
        // game itself uses (e.g. Milk's AutoGeneratedIcon lives elsewhere under plugins).
        return SpriteResolver.ResolveThumbnail(iconName, 28);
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
                return Save();        // stay put if the save fails (e.g. missing name)
            case DialogResult.No:
                _current.MarkClean(); // discard: drop the baseline so a later reselect won't re-prompt
                return true;
            default:
                return false;         // Cancel - keep editing
        }
    }

    private void SelectItem(Button button)
    {
        if (!ConfirmClose())
        {
            return;
        }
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
            // Imported images are copied next to the item's file (new items -> the mod-folder root).
            string imageDir = path != null ? Path.GetDirectoryName(path) : _modFolder;
            _current = new ItemEditorPanel(_catalog, item, isEdit, defaults, imageDir);
            _currentPath = path;
            _editorHost.Controls.Add(_current);
            _saveButton.Enabled = true;
            _duplicateButton.Enabled = true;
            _resetButton.Enabled = defaults != null; // only meaningful when the item has a game default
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

    private bool Save()
    {
        if (_current == null)
        {
            return true;
        }
        _current.Commit();
        string name = _current.ItemName;
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show(this, "Name is required.", "Missing name", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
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
            return false;
        }

        _currentPath = path;
        _current.MarkClean(); // baseline is now the saved state - the reselect below won't re-prompt
        _status.Text = "Saved " + Path.GetFileName(path);
        List<string> warnings = Validation.ValidateItem(_current.Item, _catalog, path, _modFolder);
        _onChanged?.Invoke();
        RefreshList();
        ReselectByPath(path);
        ShowWarnings(warnings); // after reselect - ShowEditor clears warnings, so set them last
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

    /// <summary>Save the current (edited) item under a new name as an independent copy and open it.</summary>
    private void DuplicateCurrent()
    {
        if (_current == null)
        {
            return;
        }
        _current.Commit();
        string baseName = string.IsNullOrWhiteSpace(_current.ItemName) ? "New_Item" : _current.ItemName;
        string name = Prompt.Text(this, "Duplicate item", "Name for the copy (unique id):", baseName + "_Copy");
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }
        name = name.Trim();

        // Round-trip through JSON so the copy is a fully independent object graph.
        ItemTypeData clone = JSONParser.ToJSON(_current.Item, omitNulls: true).FromJson<ItemTypeData>();
        clone.Name = name;

        string dir = _currentPath != null ? Path.GetDirectoryName(_currentPath) : _modFolder;
        string path = ResolveItemPath(name, dir);
        if (path == null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JSONParser.ToJSON(clone, omitNulls: true));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Failed to duplicate:\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        // The original's unsaved edits now live in the copy; drop them so switching doesn't re-prompt.
        _current.MarkClean();
        _status.Text = "Duplicated to " + Path.GetFileName(path);
        _onChanged?.Invoke();
        RefreshList();
        ReselectByPath(path);
    }

    /// <summary>Permanently delete the selected item's file after confirmation.</summary>
    private void DeleteCurrent()
    {
        if (_current == null)
        {
            return;
        }
        string name = _current.ItemName;
        string label = string.IsNullOrWhiteSpace(name) ? "this item" : "\"" + name + "\"";
        string detail = _currentPath != null ? "\n\nThis permanently deletes:\n" + Path.GetFileName(_currentPath) : "";
        if (MessageBox.Show(this, "Delete " + label + "?" + detail, "Delete item",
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

        // Drop the editor without a save prompt - deletion is intentional.
        _current = null;
        _currentPath = null;
        _editorHost.Controls.Clear();
        _editorHost.Controls.Add(_empty);
        _saveButton.Enabled = false;
        _duplicateButton.Enabled = false;
        _resetButton.Enabled = false;
        _deleteButton.Enabled = false;
        ShowWarnings(null);
        _onChanged?.Invoke();
        RefreshList();
        _status.Text = "Deleted " + label;
    }

    private void NewItem()
    {
        if (!ConfirmClose())
        {
            return;
        }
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
        string path = ResolveItemPath(template.Name, _modFolder);
        if (path == null)
        {
            return;
        }

        try
        {
            string targetDir = Path.GetDirectoryName(path);
            Directory.CreateDirectory(targetDir);
            CopyReferencedIcons(template, Path.GetDirectoryName(dlg.FileName), targetDir);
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

    /// <summary>
    /// Pick a game item from the exported defaults and start a partial-override for it: a minimal file
    /// carrying only Name + Guid so every field inherits the game value until the modder overrides it.
    /// If an override for that item already exists in the mod folder, open it instead.
    /// </summary>
    private void OverrideItem()
    {
        if (!ConfirmClose())
        {
            return;
        }
        (ItemTypeData data, string path)? pick = OverrideItemPicker.Pick(this, _exported);
        if (pick == null)
        {
            return;
        }
        ItemTypeData def = pick.Value.data;

        string existing = FindItemFileByName(def.Name);
        if (existing != null)
        {
            RefreshList();
            ReselectByPath(existing);
            _status.Text = "Editing existing override of " + def.Name;
            return;
        }

        // Start from a full copy of the game item's data so its aspects show enabled (an empty stub
        // would look as if the item has no aspects). def stays as the read-only "Default:" source.
        ItemTypeData item = CloneItem(def);

        ShowEditor(item, null, isEdit: false, def);
        ClearListSelection();
        _status.Text = "New override of " + def.Name + " — Save to write it into your mod folder.";
    }

    /// <summary>
    /// Clear every override on the current item, resetting it to the game default. Writes a minimal
    /// Name + Guid file (so it overrides nothing) when the item has an exported default.
    /// </summary>
    private void ResetToDefault()
    {
        if (_current == null)
        {
            return;
        }
        _current.Commit();
        ItemTypeData def = _exported?.GetDefaultItem(_current.Item);
        if (def == null)
        {
            MessageBox.Show(this, "This item has no game default to reset to.", "No default", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string name = _current.Item.Name;
        if (MessageBox.Show(this, $"Clear all overrides for \"{name}\" and reset it to the game default?",
                "Reset to default", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
        {
            return;
        }

        // Replace the current overrides with a full copy of the game item's data (aspects populated),
        // not an empty stub - "reset to default" should look like the default, not an empty item.
        ItemTypeData item = CloneItem(def);

        ShowEditor(item, _currentPath, isEdit: true, def);
        if (Save())
        {
            _status.Text = "Reset " + name + " to the game default.";
        }
    }

    /// <summary>Deep-copy an item via a JSON round-trip so editing it never mutates the cached default.</summary>
    private static ItemTypeData CloneItem(ItemTypeData source)
    {
        ItemTypeData clone = JSONParser.ToJSON(source, omitNulls: false).FromJson<ItemTypeData>();
        // A full dump writes HasXAspect:false for aspects the game item doesn't actually have. Normalise
        // those (no aspect data) back to "untouched" (null) so their Override toggles start OFF instead
        // of writing spurious removals.
        foreach (var pair in ItemEditorPanel.GetAspectPairs())
        {
            if (pair.data.GetValue(clone) == null)
            {
                pair.has.SetValue(clone, (bool?)null);
            }
        }
        return clone;
    }

    private void ClearListSelection()
    {
        if (_selectedButton != null)
        {
            _selectedButton.BackColor = SystemColors.Control;
            _selectedButton.Font = new Font(_selectedButton.Font, FontStyle.Regular);
            _selectedButton = null;
        }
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

    /// <summary>
    /// Decide where to write a new/duplicated item, checking the WHOLE mod folder (not just the root)
    /// for an existing file of that name so we never silently create a second item the game would also
    /// load. If one exists anywhere the user is asked to overwrite it in place; returns the chosen path,
    /// or null if they declined.
    /// </summary>
    private string ResolveItemPath(string name, string defaultDir)
    {
        string existing = FindItemFileByName(name);
        if (existing != null)
        {
            string where = UiHelpers.RelativeTo(_modFolder, existing);
            if (MessageBox.Show(this, $"An item named \"{name}\" already exists at:\n{where}\n\nOverwrite it?",
                    "Item exists", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return null;
            }
            return existing; // overwrite in place rather than create a duplicate elsewhere
        }
        return Path.Combine(defaultDir, name + "_itemType.json");
    }

    /// <summary>An authored item file with this name anywhere in the mod folder (skips reference dumps), or null.</summary>
    private string FindItemFileByName(string name)
    {
        string wanted = name + "_itemType.json";
        try
        {
            foreach (string f in Directory.EnumerateFiles(_modFolder, "*_itemType.json", SearchOption.AllDirectories))
            {
                if (!UiHelpers.IsReferenceDump(f) && string.Equals(Path.GetFileName(f), wanted, StringComparison.OrdinalIgnoreCase))
                {
                    return f;
                }
            }
        }
        catch
        {
            // best-effort - if we can't scan, fall back to a root path
        }
        return null;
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
