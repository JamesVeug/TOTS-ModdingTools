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
   - `Scripts/TaleManager/` — the "tales" pipeline: `*.twee` files (Twine) become Articy quest and
     dialogue nodes. See **Tales** below.
   - Compiles against the **game's own** Unity/Mono corlib (`FrameworkPathOverride`) and references
     game DLLs by absolute path from `$(TOTSPath)`.

2. **`TOTS_Editor/`** — a standalone **net8.0-windows WinForms** GUI for authoring that content
   without hand-editing JSON. It reuses the mod's DTOs + `JSONParser` at runtime.
   - **See [`TOTS_Editor/TOTS_Editor.md`](TOTS_Editor/TOTS_Editor.md) for the full editor guide**
     (architecture, why net8, assembly resolution, serialization/`omitNulls`, the export gate, code
     map, build/deploy, and gotchas). Read it before touching anything under `TOTS_Editor/`.

## Tales (`.twee` → Articy)

`TweeFile.Parse` → `ArticyPackageLoader` → `ArticyFactory` → `TaleManager.LoadAllTales`, which wires
each tale's root to `Global_StartTales` and registers it with `ArticyDatabase`.

Six passage types: `Root` → `QuestRoot`, `SubQuest` → `MainSubQuest`, `Prompt` →
`QuestDialoguePrompt`, `Dialogue` → `NPCDialogue`, `Exit` → `NPCDialogueGoodbye`, `Reward` →
`RewardSequence`. A `Dialogue` carrying a `<!--Location:-->` additionally gets a
`QuestDialogueForced` container built around it — that is what relocates a tale partway through.

- **[`TOTS_ModdingTools/Scripts/TaleManager/TwineSupport.md`](TOTS_ModdingTools/Scripts/TaleManager/TwineSupport.md)**
  — dev-facing: what the loader supports, where it diverges from the Twee 3 spec, what to fix next.
  Read it before changing the loader.
- **[`TOTS_ModdingTools/Docs/Tales/`](TOTS_ModdingTools/Docs/Tales/)** — the modder-facing manual
  (passage types, NPC names, emotes, camera shots, locations). Written for non-programmers; keep
  implementation detail in the collapsed "Under the hood" blocks. Update it with any behaviour change.
- `Docs/Tales/Twine.md` is a **pure Twine reference** with no TOTS specifics — keep it that way.

Working on this area:

- **Authors edit in Twine.** Anything that affects the graph must be a real `[[link]]`; a directive
  in an HTML comment draws no arrow and Twine reports the passage as orphaned. Comments are for
  properties of a passage, not for connections between them.
- **Extend through the game's own hooks, not Harmony patches.** `TotS.Quests.QuestBehaviour` binds to
  any node with a `QuestElement` feature and raises `Activated`; `TaleBehaviour.cs` subclasses it.
  Note its `OnEnable` resolves the quest once and gives up, so it needs a retry — quests are built
  long after tales load.
- **Check the shipped data before designing against a feature.** The exported Articy dump at
  `$(BepInExPath)plugins/ModdingTools/Exported/Articy/` shows how real tales are shaped. That's how
  we found prompt-to-prompt sequencing, and that the Articy `DialogueLocation` feature is present on
  219 shipped dialogues and populated on **none** — conversation staging really goes through
  `DialogueManager.AddLocator`.
- **Decompile rather than guess**: `ilspycmd -t <Type> "$(TOTSPath)/TotS_Data/Managed/Assembly-CSharp.dll"`.
- **The flow decides what the player is offered, not conditions.** A `QuestDialoguePrompt` is
  offered only once its own quest activates (`QuestManager.PumpStartObject` →
  `QuestDialogueManager.QuestActivated` → `NPCInfo.AvailableQuests`). So sequencing between
  conversations is wiring, not scripting: a line pointing at a container ends its own conversation
  through its container's output pin, and that pin starts the next one. Each hand-off gets its own
  output pin (`ArticyFactory.AddOutputPin`), because a quest completes through the single pin the
  flow left by and only that pin's connections are followed — which is what makes unlocking work
  branch by branch.
- **Pin scripts never run.** `ArticyScriptInstruction.CallScript` ignores `mRawScript` and dispatches
  on a numeric `handlerId` into a table Articy generates at build time; an unknown id is a no-op for
  instructions and returns **true** for conditions. The `IsQuestComplete(...)` condition the loader
  emits on prompts has therefore never been evaluated. Don't build gating on a hand-written script
  without registering a handler first — see `TwineSupport.md` §5.
- **The node after a `Reward` must have empty menu text.** `RewardSequenceNode.DoDefaultResponse`
  advances only when exactly one response is waiting *and* `IsEffectivelyEmpty(MenuText)`; with any
  wording the items land and the conversation locks up for good, with nothing in the log. The loader
  drops the wording of the link out of a `Reward` for this reason.
- **A line the player speaks cannot be followed by a choice.** `DialoguePanel.InitDialogue` builds a
  player-spoken line as the "option you just picked" chip, not a dialogue box, and holds
  `m_CanProceed` false around it; a menu on top of that hard-locks with nothing in the log. All 509
  shipped player lines with menu text are followed by a line with none. Same handling as the
  `Reward` case above - `MustBeFollowedByAPlainContinue` in `ArticyPackageLoader.cs` covers both.
- **Verify in game.** Building deploys and launches; read `$(BepInExPath)LogOutput.log` — and check
  its timestamp is *newer* than the DLL before drawing conclusions from it. A second `TotS.exe`
  exits immediately, so a build started while the game is running leaves the **old** session up:
  `taskkill /F /IM TotS.exe` first when you actually want to test the new DLL.
- `*.twee` under `Examples/` and `Exported/` are deliberately **not** loaded
  (`ModdingToolsPlugin.GetFilesInPluginsFolder`); `$(BepInExPath)plugins/ModdingTools/TestTales/` is
  where copies for testing go.
- Worth checking before shipping a tale: every emote / camera shot / location name resolves, every
  link target exists, and every passage is reachable from `StoryData`'s `"start"` — unreachable
  passages are silently dropped.

## Players' setup

Every Tales of the Shire mod's README recommends installing the [BepInEx Pack for Tales of the Shire](https://www.nexusmods.com/talesoftheshirealordoftheringsgame/mods/6) from Nexus Mods to play mods (the user, 2026-11-30); keep it in any README or install step written here.

## Build

- `dotnet build TOTS_ModdingTools.sln -c Debug` builds both projects.
- `$(TOTSPath)` (game install) and `$(BepInExPath)` are defined in the shared `Directory.Path.props`.
- The **mod's** `Deploy` target copies the plugin into the live `BepInEx/plugins/` **and launches
  `TotS.exe`** after every mod build. Building the editor can trigger a mod rebuild → a game launch;
  close the game afterwards if unwanted. The **editor's** `DeployEditor` target stages a separate
  download in `TOTS_Editor/bin/<Configuration>/GitHub/TOTS_Editor/` and copies it to the live
  `BepInEx/plugins/ModdingTools/Editor/` for testing.
- **Never include the editor or its executable in Nexus Mods uploads.** Zip the separate
  `GitHub/TOTS_Editor/` folder for a GitHub release; preserve its `BepInEx/` installation layout.
  Users download it from https://github.com/JamesVeug/TOTS-ModdingTools/releases and extract it
  into their game folder after installing the mod. Build exports the files; upload only when asked.
- Only commit/push when asked.

### Upload archives

Each build overwrites its ready-to-upload ZIP (no manual compression):
- Mod: `TOTS_ModdingTools/bin/<Configuration>/net48/NexusMods/TOTS_ModdingTools.zip` for Nexus Mods.
- Editor: `TOTS_Editor/bin/<Configuration>/GitHub/TOTS_Editor.zip` for GitHub releases.

Build `TOTS_Editor/TOTS_Editor.csproj` to generate both archives (it builds the mod first).
Both archives start with `BepInEx/`, ready to extract into the game folder. The Nexus ZIP contains
only the installable mod, not the source-code staging tree or editor. Upload only when asked.
