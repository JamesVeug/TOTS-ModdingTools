# CLAUDE.md

Guidance for Claude working in this repository.

## What this repo is

Modding tools for **Tales of the Shire (TOTS)**, a Unity game modded via **BepInEx**. Two projects
in `TOTS_ModdingTools.sln`:

1. **`TOTS_ModdingTools/`** — the BepInEx plugin (`ModdingTools.dll`, **net48**). Provides helper
   APIs and a JSON-driven content loader ("JSONLoader") so mods can add/override items, recipes,
   meals, shop stock and customisation data via `*.json` files. Key areas:
   - `Scripts/JSONLoader/` — the loaders and DTOs (`ItemTypeLoader.cs`, `ShopStockLoader.cs`, …) and
     the `TinyJson` serializer (`JSONParser/JSONParser.cs`), `LocalizableField`, and the
     `[GenerateSchema]` attribute → JSON-Schema pipeline.
   - Compiles against the **game's own** Unity/Mono corlib (`FrameworkPathOverride`) and references
     game DLLs by absolute path from `$(TOTSPath)`.

2. **`TOTS_Editor/`** — a standalone **net8.0-windows WinForms** GUI for authoring that content
   without hand-editing JSON. It reuses the mod's DTOs + `JSONParser` at runtime.
   - **See [`TOTS_Editor/TOTS_Editor.md`](TOTS_Editor/TOTS_Editor.md) for the full editor guide**
     (architecture, why net8, assembly resolution, serialization/`omitNulls`, the export gate, code
     map, build/deploy, and gotchas). Read it before touching anything under `TOTS_Editor/`.

## Build

- `dotnet build TOTS_ModdingTools.sln -c Debug` builds both projects.
- `$(TOTSPath)` (game install) and `$(BepInExPath)` are defined in the shared `Directory.Path.props`.
- The **mod's** `Deploy` target copies the plugin into the live `BepInEx/plugins/` **and launches
  `TotS.exe`** after every mod build. Building the editor can trigger a mod rebuild → a game launch;
  close the game afterwards if unwanted. The **editor's** `DeployEditor` target copies it to
  `BepInEx/plugins/ModdingTools/Editor/` and does not launch the game.
- Only commit/push when asked.
