# TOTS_Editor — guide for Claude

A standalone Windows GUI that lets non-technical modders create/edit Tales of the Shire (TOTS)
mod content — items, recipes/meals, and shop stock — without hand-editing JSON. It reuses the
mod's own JSONLoader code so the files it produces are byte-compatible with what the game loads.

This document is the source of truth for how the editor is built and wired. Read it before
changing anything under `TOTS_Editor/`. The mod it depends on is documented by the repo root
`CLAUDE.md` and the code under `TOTS_ModdingTools/`.

---

## 1. What it does (three workflows)

- **Items** — create a new `ItemType` or edit an existing one (partial-override files like
  `Ingredient_Milk`). An item is a `Name` + localised `DisplayName`/`Description` + a set of
  optional **aspects** (Storage, Sellable, Cooking, Meal, Recipe, …). A "recipe" and a "meal" are
  just items carrying `RecipeAspect` / `MealAspect`.
- **Shops** — edit a shop's stock (`ShopStockData`): one owner + item, with an array of tiers
  (`ItemData`) covering relationship ranges, seasonal chances, quality weightings, stock counts and
  pricing.
- **New Item** clones an existing `*_itemType.json` template (default: the mod's exported game
  items) and renames it, copying referenced icon PNGs alongside.

The UI is a **single window**: header (game + mod folder), a horizontal category **toggle bar**
(Items / Shops), and a content area that swaps the selected view inline (no child dialogs). It is
**gated** on the mod having exported its game data (see §5).

---

## 2. Why net8.0-windows (critical constraint)

The mod (`ModdingTools.dll`) and the game assemblies (`Assembly-CSharp.dll`, `UnityEngine.*`) are
compiled against Unity Mono / **netstandard 2.1**. **.NET Framework 4.8 cannot load netstandard 2.1
assemblies**, so the editor CANNOT be net48. It targets **`net8.0-windows`, x64** (WinForms), which
*can* load those assemblies for both reflection and live enum values. Do not change the TFM to
net48.

`TOTS_Editor.csproj` highlights:
- `OutputType=WinExe`, `UseWindowsForms=true`, `PlatformTarget=x64`, `Nullable=disable`,
  `ImplicitUsings=enable`, `CopyLocalLockFileAssemblies=false`.
- References `ModdingTools.dll` (the DTOs + `JSONParser` + `LocalizableField` + `EditorSupport`)
  and the game DLLs (`Assembly-CSharp`, `UnityEngine`, `UnityEngine.CoreModule`, `Newtonsoft.Json`,
  `BepInEx`) — all with **`Private=false`** so the game's DLLs are never copied/redistributed; they
  are resolved at runtime from the game install.
- Cross-TFM to the net48 mod: a `ProjectReference` with `ReferenceOutputAssembly=false`
  (build-order only) plus a `<Reference HintPath="…/net48/ModdingTools.dll">`.
- Bakes `AssemblyMetadata` `TOTSPath` and `ModdingToolsDir` so the editor can find dependencies when
  run from its own `bin/` during development.

`$(TOTSPath)` and `$(BepInExPath)` come from the repo-shared `Directory.Path.props`.

---

## 3. Startup & runtime dependency resolution

Order matters — the assembly resolver must be registered **before** any game/mod type is touched:

1. `Program.Main` (`Program.cs`) — registers `AssemblyResolver`, then calls `AppRunner.Run`.
   Keep `Program` free of references to game/mod types (JIT resolves a method's types when it runs,
   so `AppRunner` is compiled only after the resolver is in place).
2. `Services/AssemblyResolver.cs` — an `AppDomain.AssemblyResolve` handler that probes, in order:
   the exe dir, its parent (prod: `plugins/ModdingTools/` which holds `ModdingTools.dll`), the baked
   `ModdingToolsDir` (dev), then `TotS_Data/Managed`, `unstripped_corlib`, `BepInEx/core`.
3. `Services/GamePaths.cs` — locates the game install via `TOTS_PATH` env var → walk up from the exe
   → baked `TOTSPath`. Exposes `ManagedDir`, `CorlibDir`, `BepInExCoreDir`, `PluginsDir`.
4. `AppRunner.Run` calls **`EditorSupport.Initialize()`** (in the mod:
   `TOTS_ModdingTools/Scripts/JSONLoader/EditorSupport.cs`). This is required because the reused
   JSONLoader code uses `APILogger`/`Configs`, which are normally wired up by the plugin's `Awake`
   (never runs standalone). `EditorSupport` sets `APILogger.logger` to a silent `ManualLogSource`
   and binds `Configs` to a throwaway config file so logging calls don't NRE. Both are `internal`,
   so only code compiled into the mod can initialise them — hence the mod-side helper.

---

## 4. Serialization (read with, write with, the mod's JSONParser)

The editor uses **one** serializer: the mod's `TinyJson.JSONParser`.

- **Read:** `File.ReadAllText(path).FromJson<ItemTypeData>()` (and `ShopStockData`). This is the
  exact reader the game uses, so files are interpreted identically. (Do NOT use
  `JSONParser.FromFilePath` — it dereferences `Paths.PluginPath`, which is null standalone.)
- **Write:** `JSONParser.ToJSON(obj, omitNulls: true)`.
  - `ToJSON(t, bool omitNulls = false)` lives in
    `TOTS_ModdingTools/Scripts/JSONLoader/JSONParser/JSONParser.cs`.
  - **`omitNulls = false` (default)** = full dump: every field written, unset nullables become
    `0`/`false`, null objects become `null`. This is what the mod's `ExportAll` wants — do not
    change that default.
  - **`omitNulls = true`** (what the editor uses) omits "unset" fields: null / unset `Nullable<T>`
    / empty string / empty array / empty `LocalizableField` / an object whose fields all got
    omitted. This produces minimal **partial-override** files.
  - **Why this matters:** `ItemTypeData` uses a tri-state `Has<X>Aspect` (`bool?`) + `<X>Aspect`
    data. A full dump of an authored override like Milk would emit `"HasSellableAspect": false`
    (the loader treats `false` as **remove the aspect**) and `0` for every unset field (clobbering
    game defaults). `omitNulls` avoids both — a null `Has` flag is dropped, a present aspect object
    is written, which reproduces both the "new item" and "partial-override" styles.
  - Two correctness fixes were added to `ToJSON` (apply to both modes; only change previously-broken
    output): **strings are escaped** on write, and **floats use InvariantCulture** (matching the
    invariant reader in `ParseValue`).

There is intentionally **no** separate writer in the editor (an earlier `PartialJsonWriter` was
folded into `JSONParser.ToJSON`).

---

## 5. Export gate

The editor needs the data the mod exports from the game (item templates, shop owners, schemas),
under `BepInEx/plugins/ModdingTools/Exported/{ItemTypes,ShopStock,Schemas}`.

- `Services/ExportedData.cs` checks completeness (`IsComplete` = has ItemTypes + ShopStock +
  Schemas; scans recursively). If incomplete, `MainForm` shows `Forms/ExportRequiredView` instead of
  the categories and **disables the toggle buttons**.
- `ExportRequiredView` explains what's missing and offers: **Enable export in config**
  (`Services/GameConfig.cs` flips `[Exporting] "Export Game to JSON" = true` in
  `BepInEx/config/TOTS.ModdingTools.cfg` via BepInEx's own `ConfigFile`), **Open Exported/config
  folders**, and **Re-check**. After enabling, the user launches the game once (the mod exports on
  `GameManager.InstantiateManagers` when the config flag is set), then re-checks.

---

## 6. Code map

`Services/`
- `GamePaths` — locate the game install + dependency dirs. No game/mod type refs (safe pre-resolver).
- `AssemblyResolver` — runtime resolution of game/mod DLLs. Register first, keep type-ref-free.
- `ExportedData` — validates the mod's `Exported/` output, and serves it as the editor's **default
  data**. Generic `GetDefault<T>(subDir, fileStem, fileSuffix, isMatch)` finds the exported record of
  a category (narrows by file-name stem, then confirms the match predicate on the parsed DTO; result
  cached). `GetDefaultItem(item)` is the item wrapper — matches on **both `Name` and `Guid`** (game
  key is Guid+Name; empty/absent Guid on both sides counts as a match). New categories add a wrapper
  only.
- `GameConfig` — read/enable the mod's export config.
- `ItemCatalog` — scans directories (recursively) for item names + shop owners to power pickers.
- `AppSettings` — persists `ModFolder` / `GameRootOverride` next to the exe.

`Forms/`
- `MainForm` — shell: header, category toggle bar, content swap, export gate.
- `ItemsView` / `ShopsView` — master-detail. List (icon + name) recurses subfolders via
  `SearchOption.AllDirectories`, **excluding** `ModdingTools/Exported` & `ModdingTools/Examples`
  (read-only reference dumps). Auto-selects the first entry. Tooltip shows each file's relative
  path. **Save writes back to the file's own folder** (in place); a rename moves the file (old
  deleted); brand-new items go to the chosen mod-folder root.
- `ItemEditorPanel` / `ShopStockEditorPanel` — embeddable editors bound to a DTO; `Commit()` writes
  control values back. Hosting view owns load/save.
- `AspectSection` — one collapsible aspect: an "Enable" checkbox mapped to `Has<X>Aspect` + a
  reflected editor for `<X>Aspect`. Encapsulates the flag semantics (preserves minimal style on
  edit; explicit `false` only when the user disables a previously-present aspect).
- `ReflectionFieldEditor` — builds friendly controls for a DTO's fields by reflection: strings,
  localised text, nullable/non-nullable numerics & bools, enums, enum arrays, primitive arrays,
  nested objects, and arrays of nested objects (via `ArrayGridEditor`). Uses live game enum values.
  Two field kinds get richer controls, keyed by field **name**: *reference* strings (`ShopOwnerID`,
  `TraderID`, `CategoryTrait`, `DefaultInventory`, item-name fields like `SeedItem`/`FinishedProduct`
  and `ValidInventories`) become editable dropdowns/checklists seeded from the `ItemCatalog`; *image*
  strings (`Icon`, `HighResIcon`, `AutoGeneratedIcon`, `Image`) get a live thumbnail beside the
  filename via `Services/SpriteResolver`. When constructed with a `defaults` object (same shape as the
  edited DTO, sourced from the export via `ExportedData.GetDefaultItem`), each **simple scalar** field
  (numeric, bool, enum, single string) gets a **`Default: X`** button to its right that resets the
  control to the game's value; `defaults` is threaded down through `AspectSection` →
  `ItemEditorPanel` and into nested objects. Only Items wire this up today, but the mechanism is
  type-agnostic (Shops etc. can adopt it via a `defaults` arg + their own `GetDefault<T>` wrapper).
  The field label and reset button are **styled live** (updated on every value change) via
  `SimpleFieldRow`: the label is **yellow** (`DiffersFromDefaultColor`) when the value differs from the
  default and will be written, **grey** (`SameAsDefaultColor`) when it equals the default or will be
  stripped on save; the reset button is de-emphasised (flat/grey, still clickable) when the value will
  NOT be stripped, and prominent when the field is empty/unset (inviting a fill-with-default).
  "Will be stripped" mirrors the serializer's `ShouldOmit` (null / empty string) via
  `WillBeStripped` - concrete `0`/`false` are written, not stripped. `AspectSection` reuses these
  helpers (`SameAsDefaultColor`/`DiffersFromDefaultColor`/`StyleDefaultButton`) to give the
  **"Enable X Aspect"** toggle the same default affordance (a `Default: On/Off` reset + live colour),
  driven by a `defaultEnabled` flag `ItemEditorPanel` computes from the exported default's aspect.
- `ArrayGridEditor` — `DataGridView` for arrays of simple DTOs (e.g. seasonal chances, fondnesses).
- `Prompt` — small modal text input. `UiHelpers` — labeled rows, unlocked icon loading, and shared
  path helpers (`IsReferenceDump`, `RelativeTo`, `PathsEqual`).
- `Services/SpriteResolver` — resolves an image field's value to a preview bitmap using the **same
  lookup the mod's JSONLoader uses** (`ImportExportUtils.GetTextureFromString` +
  `TextureHelper.ReadArtworkFileAsBytes`): `base64:` inline, else a relative filename searched
  recursively under `PluginsDir` (first match wins), else a rooted path read directly. So the preview
  finds a file exactly when the game will.

DTO/aspect model (defined in the mod): `ItemTypeData` + `*AspectData` in
`TOTS_ModdingTools/Scripts/JSONLoader/ItemTypeLoader.cs`; `ShopStockData`/`ItemData` in
`ShopStockLoader.cs`. Cross-item references (ingredients, finished product, recipe↔meal, seed↔plant)
are **by name string**. The editor never calls the loaders' `Apply/LoadAll/ExportAll` — those drive
live game managers and only work inside the running game.

---

## 7. Build, deploy, run

- Build: `dotnet build TOTS_Editor/TOTS_Editor.csproj -c Debug`. Building the solution also builds
  the mod first (dependency).
- `DeployEditor` target (`AfterTargets=Build`) copies the editor to the separate
  `bin/<Configuration>/GitHub/TOTS_Editor/BepInEx/plugins/ModdingTools/Editor/` staging tree
  and to the live `BepInEx/plugins/ModdingTools/Editor/`. Zip `GitHub/TOTS_Editor/` for a
  GitHub release and extract into the game folder. Never bundle the editor in Nexus Mods uploads. It does **not** copy game DLLs
  (`Private=false`) and does **not** launch the game.
- Note: the **mod's** own `Deploy` target launches `TotS.exe` after every mod build — building the
  editor can trigger a mod rebuild and thus a game launch. Close the game after if you don't want it.
- Dev/verification modes (WinExe; redirect stdout to see output):
  - `TOTS_Editor.exe --selftest` — headless: resolves the game, reads Milk via `JSONParser`, reads
    live enums, round-trips through `ToJSON(omitNulls:true)`, and constructs every panel/view.
  - `TOTS_Editor.exe --screenshot <dir>` — renders `MainForm` and the views to PNGs.

---

## 8. Gotchas / known issues

- **Must stay net8** — see §2. net48 cannot load the game's netstandard 2.1 assemblies.
- **Running the deployed editor locks `ModdingTools.dll`** (it loads it from `plugins/ModdingTools/`)
  → the mod's deploy copy fails on the next mod build. Close the editor before rebuilding the mod.
- **Never `Dock` a reflected editor inside an `AutoSize` container.** A `Dock=Top` child inside an
  `AutoSize` panel/groupbox collapses to zero width, so the fields lay out but never become visible
  (the aspect shows only its "Enable" checkbox over an empty box). `AspectSection._body` and
  `ReflectionFieldEditor.BuildNested` therefore add the editor **un-docked** and let the flow layout
  size to its preferred size. The `ShopStockEditorPanel` docks its editor into a `Dock=Fill` host
  (real width), which is fine — the rule is only about docking into an *AutoSize* parent.
- **`DrawToBitmap` doesn't paint deeply nested panels** — the `--screenshot` output can still show an
  enabled aspect body as empty even when it renders correctly live. To verify aspect/field rendering,
  capture the real window (launch the exe and `CopyFromScreen`) rather than trusting `--screenshot`.
- **Distribution** — the deploy is framework-dependent, so end users need the **.NET 8 Desktop
  Runtime**. For a self-contained GitHub editor release, publish separately: `dotnet publish -c Release -r win-x64
  --self-contained`.
- **Export required** — with no exported data the editor is gated (see §5) and "New Item" has no
  templates.
- **Catalog rebuilds are expensive; they're cached.** `ItemCatalog.Build` scans the whole plugins
  tree recursively (including the full `Exported/` game dump) and JSON-parses every item/shop file.
  It runs on startup, on every **Save** (the `onChanged` callback) and on mod-folder change, so
  `ItemCatalog` keeps a static per-file cache keyed on write-time+length — unchanged files skip the
  parse. Don't remove the cache or call `RebuildCatalog` in a hot path expecting it to be cheap on
  the first pass. Relatedly, `MainForm._modFolderBox.Leave` guards against no-op changes: `Leave`
  fires on app re-activation (alt-tab back), and without the guard every refocus rebuilt the catalog
  and re-rendered the view — the old "long wait on focus".
- **Batch AutoSize subtree swaps.** The reflected editor tree is many nested `AutoSize` panels;
  adding it live re-lays-out every ancestor per control. The views wrap editor-host swaps and list
  rebuilds in `SuspendLayout`/`ResumeLayout`. Keep that when touching `ShowEditor`/`RefreshList`.
- **Icons** are filename fields with a live thumbnail (`SpriteResolver`). Like the game, the PNG is
  found by a recursive search of the whole plugins tree (not just next to the JSON), or supplied
  inline as `base64:…`, or given as a rooted path. The preview refreshes on the field's `Leave` (the
  lookup recurses the plugins tree, so it's too costly per keystroke). "New Item" still copies a
  template's sibling icons; otherwise the modder places PNGs anywhere under `plugins/`.

### Ready-to-upload archives

Building the editor also builds the mod and automatically overwrites both upload archives:
`bin/<Configuration>/GitHub/TOTS_Editor.zip` (GitHub) and
`../TOTS_ModdingTools/bin/<Configuration>/net48/NexusMods/TOTS_ModdingTools.zip` (Nexus Mods).
Both preserve the `BepInEx/` install layout. No manual zipping is needed.
