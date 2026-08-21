using System.Drawing;
using System.Windows.Forms;
using TOTS_Editor.Services;

namespace TOTS_Editor.Forms;

/// <summary>
/// Single-window shell: game/mod settings, a horizontal category toggle bar (Items, Shops, ...),
/// and a content area that swaps the selected category's view inline. Gates on the mod having
/// exported its data.
/// </summary>
public sealed class MainForm : Form
{
    private static readonly string[] Categories = { "Items", "Shops" };

    private readonly AppSettings _settings;
    private ItemCatalog _catalog;
    private ExportedData _exported;

    private readonly TextBox _modFolderBox = new() { Width = 380 };
    private readonly Label _gameLabel = new() { AutoSize = true, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(0, 6, 8, 0) };
    private readonly FlowLayoutPanel _categoryBar = new() { FlowDirection = FlowDirection.LeftToRight, Dock = DockStyle.Fill, WrapContents = false, AutoSize = true, Padding = new Padding(6, 4, 6, 4) };
    private readonly Panel _content = new() { Dock = DockStyle.Fill };
    private readonly Dictionary<string, Button> _categoryButtons = new();

    private string _activeCategory = Categories[0];
    private string _appliedModFolder;
    private IEditorHostView _currentView;

    public MainForm()
    {
        _settings = AppSettings.Load();
        if (!string.IsNullOrEmpty(_settings.GameRootOverride) && GamePaths.IsGameRoot(_settings.GameRootOverride))
        {
            GamePaths.SetGameRoot(_settings.GameRootOverride);
        }

        Text = "TOTS Editor";
        Width = 1040;
        Height = 720;
        StartPosition = FormStartPosition.CenterScreen;

        BuildShell();
        _appliedModFolder = ModFolder();
        RebuildCatalog();
        Render();
    }

    private void BuildShell()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // Header: game + mod folder.
        var header = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Dock = DockStyle.Top, Padding = new Padding(10, 8, 10, 4) };

        _gameLabel.Text = "Game: " + (GamePaths.GameRoot ?? "NOT FOUND");
        var changeGame = new Button { Text = "Change...", AutoSize = true, Margin = new Padding(0, 2, 0, 2) };
        changeGame.Click += (_, _) => ChangeGameFolder();
        header.Controls.Add(Line(_gameLabel, changeGame));

        _modFolderBox.Text = _settings.ModFolder ?? DefaultModFolder();
        _modFolderBox.Leave += (_, _) => OnModFolderChanged();
        var browseMod = new Button { Text = "Browse...", AutoSize = true, Margin = new Padding(0, 2, 0, 2) };
        browseMod.Click += (_, _) => BrowseModFolder();
        var openMod = new Button { Text = "Open in Explorer", AutoSize = true, Margin = new Padding(0, 2, 0, 2) };
        openMod.Click += (_, _) => OpenModFolder();
        header.Controls.Add(Line(new Label { Text = "Mod folder:", AutoSize = true, Margin = new Padding(0, 6, 6, 0) }, _modFolderBox, browseMod, openMod));

        root.Controls.Add(header, 0, 0);

        // Category toggle bar.
        var barHost = new Panel { Dock = DockStyle.Top, AutoSize = true, BackColor = SystemColors.ControlLight };
        foreach (string cat in Categories)
        {
            var btn = new Button
            {
                Text = cat,
                AutoSize = false,
                Width = 120,
                Height = 34,
                FlatStyle = FlatStyle.Flat,
                Margin = new Padding(0, 0, 2, 0),
            };
            btn.Click += (_, _) => SetCategory(cat);
            _categoryButtons[cat] = btn;
            _categoryBar.Controls.Add(btn);
        }
        barHost.Controls.Add(_categoryBar);
        root.Controls.Add(barHost, 0, 1);

        root.Controls.Add(_content, 0, 2);
        Controls.Add(root);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_currentView != null && !_currentView.ConfirmClose())
        {
            e.Cancel = true;
            return;
        }
        base.OnFormClosing(e);
    }

    private void SetCategory(string category)
    {
        if (_currentView != null && !_currentView.ConfirmClose())
        {
            return;
        }
        _activeCategory = category;
        Render();
    }

    private void Render()
    {
        _exported = new ExportedData(GamePaths.PluginsDir);
        bool exportsReady = _exported.IsComplete;

        foreach ((string cat, Button btn) in _categoryButtons)
        {
            btn.Enabled = exportsReady;
            bool active = exportsReady && cat == _activeCategory;
            btn.BackColor = active ? SystemColors.Highlight : SystemColors.Control;
            btn.ForeColor = active ? Color.White : SystemColors.ControlText;
            btn.Font = new Font(btn.Font, active ? FontStyle.Bold : FontStyle.Regular);
        }

        _content.Controls.Clear();
        if (!exportsReady)
        {
            _currentView = null;
            _content.Controls.Add(new ExportRequiredView(_exported, OnRechecked));
            return;
        }

        Control view = _activeCategory switch
        {
            "Shops" => new ShopsView(_catalog, ModFolder(), RebuildCatalog),
            _ => new ItemsView(_catalog, ModFolder(), _exported, RebuildCatalog),
        };
        _currentView = view as IEditorHostView;
        _content.Controls.Add(view);
    }

    private void OnRechecked()
    {
        RebuildCatalog();
        Render();
    }

    // ----- settings / paths -----------------------------------------------------------------

    private void ChangeGameFolder()
    {
        if (_currentView != null && !_currentView.ConfirmClose())
        {
            return;
        }
        using var dlg = new FolderBrowserDialog { Description = "Select the Tales of the Shire install folder (contains TotS.exe)" };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            if (GamePaths.IsGameRoot(dlg.SelectedPath))
            {
                GamePaths.SetGameRoot(dlg.SelectedPath);
                _settings.GameRootOverride = dlg.SelectedPath;
                _settings.Save();
                _gameLabel.Text = "Game: " + GamePaths.GameRoot;
                OnRechecked();
            }
            else
            {
                MessageBox.Show(this, "That folder does not look like a Tales of the Shire install (no TotS.exe / TotS_Data).", "Not the game folder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }

    private void BrowseModFolder()
    {
        using var dlg = new FolderBrowserDialog { Description = "Select the folder to save your mod's JSON files into" };
        if (Directory.Exists(ModFolder()))
        {
            dlg.SelectedPath = ModFolder();
        }
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _modFolderBox.Text = dlg.SelectedPath;
            OnModFolderChanged();
        }
    }

    private void OpenModFolder()
    {
        string folder = ModFolder();
        if (string.IsNullOrWhiteSpace(folder))
        {
            return;
        }
        try
        {
            Directory.CreateDirectory(folder); // make sure there's something to open
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = folder, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Couldn't open the folder:\n" + ex.Message, "Open in Explorer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OnModFolderChanged()
    {
        // Leave fires whenever focus moves off the textbox - including re-activating the app after
        // an alt-tab. Rebuilding the catalog + re-rendering here is expensive (it re-parses the
        // whole exported game dump), so only do it when the path actually changed.
        string folder = ModFolder();
        if (string.Equals(folder, _appliedModFolder, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }
        // Changing the mod folder rebuilds the whole view, discarding the open editor - guard it.
        if (_currentView != null && !_currentView.ConfirmClose())
        {
            _modFolderBox.Text = _appliedModFolder;
            return;
        }
        _appliedModFolder = folder;
        _settings.ModFolder = folder;
        _settings.Save();
        RebuildCatalog();
        Render();
    }

    private string ModFolder() => _modFolderBox.Text.Trim();

    private string DefaultModFolder()
    {
        string plugins = GamePaths.PluginsDir;
        return plugins == null ? "" : Path.Combine(plugins, "MyTOTSMod");
    }

    private void RebuildCatalog()
    {
        var dirs = new List<string> { GamePaths.PluginsDir, ModFolder() };
        if (GamePaths.PluginsDir != null)
        {
            dirs.Add(Path.Combine(GamePaths.PluginsDir, "ModdingTools", "Exported"));
            dirs.Add(Path.Combine(GamePaths.PluginsDir, "ModdingTools", "Examples"));
        }
        _catalog = ItemCatalog.Build(dirs.Where(d => !string.IsNullOrEmpty(d)));
    }

    private static Control Line(params Control[] controls)
    {
        var p = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 2) };
        foreach (Control c in controls)
        {
            c.Margin = new Padding(0, 2, 6, 2);
            p.Controls.Add(c);
        }
        return p;
    }
}
