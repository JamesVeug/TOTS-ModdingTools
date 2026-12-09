# 0.5.0
**New:**
- Added a developer console for testing mods, off by default: turn on `Enable Developer Console` in the Mods tab and press ` (the key under Esc). `help` lists the commands: teleport, time and weather, items and coins, starting tales, reloading JSON, a free-roam camera, copying the player's or camera's coordinates, opening the game's own Debug Menu (`debugui`), and more. See `Docs/DeveloperConsole.md`
- Mods add their own console commands with `[ConsoleCommand("name", "description")]` on a static method

**Fixes:**
- Fixed custom sliders in the Mods tab showing "Camera Sensitivity" instead of the setting's name and value
- Fixed some rows in the mods tab overlapping
- Fixed custom tales breaking apart when `::` appears in its text (a passage starts with `::` only at the start of a line)
- Fixed custom Tales now read Twine's `[[Target<-Text]]` and `[[Text|Target]]` links, not only `[[Text->Target]]`
- Fixed crash when custom tale's choice leads back to an earlier passage: the link is left out and logged
- Fixed logs getting too large due to tales


# 0.4.0
**New:**
- Added support for custom tales (See Examples folder for tale examples)
- Added support for Config buttons (ConfigButtonAttribute)
- Added 'Download TOTS Editor' button to Mods tab
- Added config to auto load most recent save when starting the game
- Added docs to help create content

**Changes:**
- Modding tools no longer include Editor.exe since nexus mods think it's a virus. [Download from github instead!](https://github.com/JamesVeug/TOTS-ModdingTools/releases)

**Fixes:**
- Fixed some config options not working when added by other mods


# 0.3.0
**New:**
- Added TOTS Editor executable to the game. Found in `BepInEx/plugins/ModdingTools/Editor/TOTS_Editor.exe`
- Added Hot Reload settings toggle to auto-import changed .json files when focusing the TOTS game window. On by default
- Added example .json files. Found in `BepInEx/plugins/ModdingTools/Examples`

**Changes:**
- ModdingTools now requires TOTS-BepInExPack mod to work. Found on nexus Mods
- Removed ExtraFiles .dlls
- Exported and Example folders now have a `FILES_HERE_WONT_WORK.txt` to help users know not to put files in these folders

**Fixes:**
- Fixed exporting sometimes crashing
- Fixed sometimes Items not loading from .json
- Fixed line numbers not showing for errors


# 0.2.0
- Added support to add new eye colors via JSON
- Added support to add new hair colors via JSON
- Added support to add custom save data
- Can now play audio during dialogue by putting .wav files with the name of the dialogues technical name
- Exporting now exports string tables


# 0.1.2
- Fixed Exporting only exporting Articy and nothing else


# 0.1.1
- Fixed BepInEx not loading the mod correctly due to incorrect `doorstop_config.ini`
- Changed `CookingAspect.m_IsSeasoning` to CookingAspect.IsSeasoning
- Nexus Mods now includes Source Code files in the download package


# 0.1.0
Initial Release