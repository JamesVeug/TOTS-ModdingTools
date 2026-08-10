using System.Drawing;
using System.Windows.Forms;

namespace TOTS_Editor.Forms;

internal static class UiHelpers
{
    public static Control LabeledRow(string label, Control editor, int labelWidth = 150)
    {
        var p = new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = new Padding(2) };
        p.Controls.Add(new Label { Text = label, Width = labelWidth, TextAlign = ContentAlignment.MiddleLeft, AutoSize = false });
        p.Controls.Add(editor);
        return p;
    }

    /// <summary>True for files under the ModdingTools Exported/Examples reference dumps (not user mod content).</summary>
    public static bool IsReferenceDump(string file)
    {
        string p = file.Replace('/', '\\');
        return p.IndexOf("\\ModdingTools\\Exported\\", StringComparison.OrdinalIgnoreCase) >= 0
            || p.IndexOf("\\ModdingTools\\Examples\\", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    public static string RelativeTo(string root, string file)
    {
        try
        {
            return Path.GetRelativePath(root, file);
        }
        catch
        {
            return Path.GetFileName(file);
        }
    }

    public static bool PathsEqual(string a, string b)
    {
        try
        {
            return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Load a small icon image without keeping a lock on the file.</summary>
    public static Image LoadIconUnlocked(string path, int size = 28)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }
            using var src = Image.FromStream(new MemoryStream(File.ReadAllBytes(path)));
            var bmp = new Bitmap(size, size);
            using var g = Graphics.FromImage(bmp);
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.DrawImage(src, 0, 0, size, size);
            return bmp;
        }
        catch
        {
            return null;
        }
    }
}
