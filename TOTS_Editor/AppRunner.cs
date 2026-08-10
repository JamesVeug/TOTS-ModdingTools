using System.Reflection;
using System.Text;
using System.Windows.Forms;
using TinyJson;
using TOTS_Editor.Forms;
using TOTS_Editor.Services;
using TOTS_ModdingTools;

namespace TOTS_Editor;

/// <summary>
/// Runs the app once the assembly resolver is registered. This class (unlike <see cref="Program"/>)
/// is free to reference game/mod types.
/// </summary>
internal static class AppRunner
{
    public static int Run(string[] args)
    {
        // Make the reused JSONLoader code (APILogger/Configs) safe outside the game host.
        EditorSupport.Initialize();

        if (args.Any(a => string.Equals(a, "--selftest", StringComparison.OrdinalIgnoreCase)))
        {
            return SelfTest();
        }

        int shotIdx = Array.FindIndex(args, a => string.Equals(a, "--screenshot", StringComparison.OrdinalIgnoreCase));
        if (shotIdx >= 0 && shotIdx + 1 < args.Length)
        {
            return Screenshot(args[shotIdx + 1]);
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
        return 0;
    }

    /// <summary>
    /// Headless validation of the risky coupling: assembly resolution, loading the Unity /
    /// netstandard-2.1 game assemblies, reading a real item file through JSONParser, and reading
    /// live game enum values. Prints results and returns 0 on success.
    /// </summary>
    private static int SelfTest()
    {
        ApplicationConfiguration.Initialize(); // enable visual styles before building any controls

        var sb = new StringBuilder();
        sb.AppendLine("=== TOTS_Editor self test ===");
        sb.AppendLine("GameRoot     : " + (GamePaths.GameRoot ?? "<not found>"));
        sb.AppendLine("Probe dirs   :");
        foreach (string d in AssemblyResolver.ProbeDirs)
        {
            sb.AppendLine("   " + d);
        }

        try
        {
            // Read a real, minimal (partial-override) item file with the game's own reader.
            string milk = FindExample("Ingredient_Milk_itemType.json");
            string json = File.ReadAllText(milk);
            ItemTypeData item = json.FromJson<ItemTypeData>();
            sb.AppendLine($"Read Milk    : Name={item.Name}, BaseSellValue={item.SellableAspect?.BaseSellValue}");

            // Reach a live game enum via reflection through a DTO field (no hard-coded game namespaces).
            Type prepType = typeof(RecipeAspectData).GetField("PreparationType").FieldType;
            string[] names = Enum.GetNames(prepType);
            sb.AppendLine($"Enum {prepType.Name}: {names.Length} values, e.g. {string.Join(", ", names.Take(4))}");

            Type seasonType = typeof(RecipeAspectData).GetField("ValidSeasons").FieldType.GetElementType();
            sb.AppendLine($"Enum {seasonType.Name}: {string.Join(", ", Enum.GetNames(seasonType))}");

            // Partial-writer round trip: Milk must stay a minimal override file.
            string written = JSONParser.ToJSON(item, omitNulls: true);
            sb.AppendLine("--- ToJSON(Milk, omitNulls) ---");
            sb.AppendLine(written.TrimEnd());
            sb.AppendLine("-------------------------------");
            AssertTrue(sb, "has SellableAspect", written.Contains("SellableAspect"));
            AssertTrue(sb, "has BaseSellValue 160", written.Contains("\"BaseSellValue\": 160"));
            AssertTrue(sb, "NO HasSellableAspect flag", !written.Contains("HasSellableAspect"));
            AssertTrue(sb, "NO HasStorageAspect flag", !written.Contains("HasStorageAspect"));
            AssertTrue(sb, "NO null literals", !written.Contains(": null"));
            AssertTrue(sb, "NO StorageAspect (unset)", !written.Contains("StorageAspect"));

            ItemTypeData reparsed = written.FromJson<ItemTypeData>();
            AssertTrue(sb, "round-trips BaseSellValue", reparsed.SellableAspect?.BaseSellValue == 160);

            // ----- recipe write (Lembas-style) -----
            var recipe = new ItemTypeData();
            recipe.Initialize();
            recipe.Name = "Recipe_Lembas_Bread";
            recipe.DisplayName.SetValueWithLanguageCode("en", "Lembas Bread Recipe");
            recipe.HasRecipeAspect = true;
            recipe.RecipeAspect = new RecipeAspectData
            {
                RecipeTrait = "Bread",
                FixedIngredients = new[] { "Ingredient_Flour", "Seasoning_Butter", "Ingredient_Oil" },
                VariableTraits = new[] { "Bread" },
                FinishedProduct = "LembasBread",
            };
            string recipeJson = JSONParser.ToJSON(recipe, omitNulls: true);
            sb.AppendLine("--- ToJSON(Recipe, omitNulls) ---");
            sb.AppendLine(recipeJson.TrimEnd());
            sb.AppendLine("---------------------------------");
            AssertTrue(sb, "recipe HasRecipeAspect true", recipeJson.Contains("\"HasRecipeAspect\": true"));
            AssertTrue(sb, "recipe FixedIngredients", recipeJson.Contains("Ingredient_Flour"));
            AssertTrue(sb, "recipe displayName_en", recipeJson.Contains("\"displayName_en\": \"Lembas Bread Recipe\""));
            AssertTrue(sb, "recipe reparses", written != null && recipeJson.FromJson<ItemTypeData>().RecipeAspect?.FinishedProduct == "LembasBread");

            // ----- shop stock write + read back an example -----
            string oil = FindExampleShop("Young_Tom_Cotton_Ingredient_Oil_shopStock.json");
            ShopStockData shop = File.ReadAllText(oil).FromJson<ShopStockData>();
            string shopJson = JSONParser.ToJSON(shop, omitNulls: true);
            AssertTrue(sb, "shop OwnerID", shopJson.Contains("\"OwnerID\": \"Young_Tom_Cotton\""));
            AssertTrue(sb, "shop Items array", shopJson.Contains("\"Items\""));
            AssertTrue(sb, "shop SeasonalChances", shopJson.Contains("SeasonalChances"));
            AssertTrue(sb, "shop reparses tiers", shopJson.FromJson<ShopStockData>().Items.Length == shop.Items.Length);

            // ----- panel/view construction smoke tests (exercise the reflection UI over every aspect) -----
            var catalog = Services.ItemCatalog.Build(new[] { Path.GetDirectoryName(Path.GetDirectoryName(milk)) });
            string tmp = Path.Combine(Path.GetTempPath(), "tots_editor_selftest");
            Directory.CreateDirectory(tmp);
            var exported = new Services.ExportedData(GamePaths.PluginsDir);

            var newItem = new ItemTypeData();
            newItem.Initialize();
            using (var p = new Forms.ItemEditorPanel(catalog, newItem, false)) { }
            using (var p = new Forms.ItemEditorPanel(catalog, item, true)) { }

            // ----- exported-defaults ("Default: X" reset buttons) -----
            // Look the edited item up in the real export (matched on Name+Guid) and confirm the field
            // editors render default buttons sourced from it.
            ItemTypeData defaults = exported.GetDefaultItem(item);
            sb.AppendLine($"Milk default : {(defaults == null ? "<none>" : "MaxStacks=" + defaults.StorageAspect?.MaxStacks)}");
            AssertTrue(sb, "found exported default for Milk (Name+Guid match)", defaults != null);
            using (var p = new Forms.ItemEditorPanel(catalog, item, true, defaults))
            {
                AssertTrue(sb, "renders 'Default:' reset buttons", CountDefaultButtons(p) > 0);
            }
            // A record whose Guid does not match the export must NOT resolve a default.
            var mismatch = new ItemTypeData { Name = item.Name, Guid = "no-such-guid" };
            AssertTrue(sb, "Guid mismatch yields no default", exported.GetDefaultItem(mismatch) == null);

            // Deterministic diff/same styling: one aspect field overridden vs the default, one matching.
            var baseItem = new ItemTypeData();
            baseItem.Initialize();
            baseItem.SellableAspect = new SellableAspectData { BaseSellValue = 100f, SellCountMax = 9 };
            var overItem = new ItemTypeData();
            overItem.Initialize();
            overItem.SellableAspect = new SellableAspectData { BaseSellValue = 200f, SellCountMax = 9 };
            using (var p = new Forms.ItemEditorPanel(catalog, overItem, true, baseItem))
            {
                int yellow = CountLabelsWithColor(p, ReflectionFieldEditor.DiffersFromDefaultColor);
                int grey = CountLabelsWithColor(p, ReflectionFieldEditor.SameAsDefaultColor);
                sb.AppendLine($"Styling      : {yellow} differ-labels, {grey} same-labels");
                AssertTrue(sb, "differing field label is yellow", yellow > 0);   // BaseSellValue 200 vs 100
                AssertTrue(sb, "matching field label is grey", grey > 0);        // SellCountMax 9 vs 9
            }
            using (var p = new Forms.ShopStockEditorPanel(catalog, shop)) { }
            using (var v = new Forms.ItemsView(catalog, tmp, exported, () => { })) { }
            using (var v = new Forms.ShopsView(catalog, tmp, () => { })) { }
            using (var v = new Forms.ExportRequiredView(exported, () => { })) { }
            AssertTrue(sb, "panels + views construct without error", true);

            sb.AppendLine("RESULT       : OK");
            Console.WriteLine(sb.ToString());
            return 0;
        }
        catch (Exception ex)
        {
            sb.AppendLine("RESULT       : FAILED");
            sb.AppendLine(ex.ToString());
            Console.WriteLine(sb.ToString());
            return 1;
        }
    }

    /// <summary>Render the UI to PNGs in <paramref name="dir"/> (no window focus needed).</summary>
    private static int Screenshot(string dir)
    {
        ApplicationConfiguration.Initialize();
        Directory.CreateDirectory(dir);

        string milk = FindExample("Ingredient_Milk_itemType.json");
        string examplesItems = Path.GetDirectoryName(milk);
        string oil = FindExampleShop("Young_Tom_Cotton_Ingredient_Oil_shopStock.json");
        var catalog = Services.ItemCatalog.Build(new[] { Path.GetDirectoryName(examplesItems) });
        var exported = new Services.ExportedData(GamePaths.PluginsDir);

        // Populate a temp mod folder with the example files so the list views aren't empty.
        string mod = Path.Combine(Path.GetTempPath(), "tots_editor_shots_mod");
        Directory.CreateDirectory(mod);
        foreach (string f in Directory.GetFiles(examplesItems)) File.Copy(f, Path.Combine(mod, Path.GetFileName(f)), true);
        File.Copy(oil, Path.Combine(mod, Path.GetFileName(oil)), true);

        CaptureForm(new Forms.MainForm(), Path.Combine(dir, "01_main.png"));
        CaptureControl(new Forms.ItemsView(catalog, mod, exported, () => { }), Path.Combine(dir, "02_items_view.png"), 1000, 640);
        CaptureControl(new Forms.ShopsView(catalog, mod, () => { }), Path.Combine(dir, "03_shops_view.png"), 1000, 640);
        CaptureControl(new Forms.ExportRequiredView(new Services.ExportedData(null), () => { }), Path.Combine(dir, "04_export_gate.png"), 900, 420);
        Console.WriteLine("screenshots written to " + dir);
        return 0;
    }

    private static void CaptureForm(Form form, string path)
    {
        using (form)
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new System.Drawing.Point(-3000, -3000);
            form.Show();
            Application.DoEvents();
            Application.DoEvents();
            using var bmp = new System.Drawing.Bitmap(form.Width, form.Height);
            form.DrawToBitmap(bmp, new System.Drawing.Rectangle(0, 0, form.Width, form.Height));
            bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            form.Close();
        }
    }

    private static void CaptureControl(Control control, string path, int width, int height)
    {
        using var host = new Form { StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-3000, -3000), Width = width, Height = height, FormBorderStyle = FormBorderStyle.None };
        control.Dock = DockStyle.Fill;
        host.Controls.Add(control);
        host.Show();
        Application.DoEvents();
        Application.DoEvents();
        using var bmp = new System.Drawing.Bitmap(host.ClientSize.Width, host.ClientSize.Height);
        host.DrawToBitmap(bmp, new System.Drawing.Rectangle(0, 0, bmp.Width, bmp.Height));
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        host.Close();
    }

    /// <summary>Count the "Default: X" reset buttons anywhere in a control's subtree.</summary>
    private static int CountDefaultButtons(Control root)
    {
        int count = root is Button b && b.Text.StartsWith("Default:", StringComparison.Ordinal) ? 1 : 0;
        foreach (Control child in root.Controls)
        {
            count += CountDefaultButtons(child);
        }
        return count;
    }

    /// <summary>Count labels whose foreground is <paramref name="color"/> anywhere in the subtree.</summary>
    private static int CountLabelsWithColor(Control root, System.Drawing.Color color)
    {
        int count = root is Label && root.ForeColor.ToArgb() == color.ToArgb() ? 1 : 0;
        foreach (Control child in root.Controls)
        {
            count += CountLabelsWithColor(child, color);
        }
        return count;
    }

    private static void AssertTrue(StringBuilder sb, string label, bool condition)
    {
        sb.AppendLine($"  [{(condition ? "PASS" : "FAIL")}] {label}");
        if (!condition)
        {
            throw new Exception("Assertion failed: " + label);
        }
    }

    private static string FindExample(string fileName)
    {
        // Search up from the exe for the repo's Examples folder (dev), else the plugin Examples.
        var dir = new DirectoryInfo(GamePaths.ExeDir);
        while (dir != null)
        {
            string candidate = Path.Combine(dir.FullName, "TOTS_ModdingTools", "Examples", "Items", fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
            candidate = Path.Combine(dir.FullName, "Examples", "Items", fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
            dir = dir.Parent;
        }
        throw new FileNotFoundException("Could not locate example " + fileName);
    }

    private static string FindExampleShop(string fileName)
    {
        var dir = new DirectoryInfo(GamePaths.ExeDir);
        while (dir != null)
        {
            string candidate = Path.Combine(dir.FullName, "TOTS_ModdingTools", "Examples", "ShopStock", fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
            candidate = Path.Combine(dir.FullName, "Examples", "ShopStock", fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
            dir = dir.Parent;
        }
        throw new FileNotFoundException("Could not locate example " + fileName);
    }
}
