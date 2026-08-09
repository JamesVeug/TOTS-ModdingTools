using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using TOTS_Editor.Services;

namespace TOTS_Editor.Forms;

/// <summary>
/// Shown when the ModdingTools mod has not exported the game data the editor needs. Explains how to
/// produce it and offers one-click helpers.
/// </summary>
public sealed class ExportRequiredView : UserControl
{
    public ExportRequiredView(ExportedData exported, Action onRechecked)
    {
        Dock = DockStyle.Fill;

        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(18) };

        flow.Controls.Add(new Label
        {
            Text = "⚠  The mod hasn't exported the game data yet",
            AutoSize = true,
            ForeColor = Color.FromArgb(180, 90, 0),
            Font = new Font(Font.FontFamily, 13, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 8),
        });

        string missing = exported.Root == null
            ? "The Tales of the Shire install could not be found."
            : "Missing:\n   - " + string.Join("\n   - ", exported.MissingParts());

        flow.Controls.Add(new Label
        {
            Text = "The editor needs the data that TOTS Modding Tools exports from the game (item templates, " +
                   "shop owners and schemas).\n\n" + missing +
                   (exported.Root != null ? "\n\nExpected under:\n   " + exported.Root : ""),
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 12),
        });

        flow.Controls.Add(new Label
        {
            Text = "How to export it:\n" +
                   "   1. Click \"Enable export in config\" below (or set [Exporting] \"Export Game to JSON\" = true).\n" +
                   "   2. Launch Tales of the Shire once and load into a game, then quit.\n" +
                   "   3. Come back here and click \"Re-check\".",
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 14),
        });

        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false };

        var enable = new Button { Text = "Enable export in config", AutoSize = true, Height = 30 };
        enable.Click += (_, _) =>
        {
            bool ok = GameConfig.TryEnableExport(out string message);
            MessageBox.Show(this, message, ok ? "Export enabled" : "Couldn't enable automatically",
                MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        };

        var openExported = new Button { Text = "Open Exported folder", AutoSize = true, Height = 30 };
        openExported.Click += (_, _) => OpenFolder(exported.Root);

        var openConfig = new Button { Text = "Open config folder", AutoSize = true, Height = 30 };
        openConfig.Click += (_, _) => OpenFolder(GameConfig.ConfigPath == null ? null : Path.GetDirectoryName(GameConfig.ConfigPath));

        var recheck = new Button { Text = "Re-check", AutoSize = true, Height = 30 };
        recheck.Click += (_, _) => onRechecked();

        buttons.Controls.Add(enable);
        buttons.Controls.Add(openExported);
        buttons.Controls.Add(openConfig);
        buttons.Controls.Add(recheck);
        flow.Controls.Add(buttons);

        Controls.Add(flow);
    }

    private void OpenFolder(string path)
    {
        try
        {
            if (path == null)
            {
                return;
            }
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + path + "\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
