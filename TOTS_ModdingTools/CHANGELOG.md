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