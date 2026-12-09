# Developer Console

A text console inside the game for testing mods: teleport, change the time and weather, hand
yourself items, start a tale, reload your JSON, place a free camera, and anything a mod adds of
its own.

It is **off by default**. Nothing is drawn and no key is watched until you turn it on.

## Turning it on

Main menu → Settings → **Mods** tab → *TOTS Modding Tools* → tick **Enable Developer Console**.
The same section has **Open Console Key**, which defaults to `Backquote`: the key under Esc, with
`` ` `` and `~` on it. Both are also in `BepInEx/config/TOTS.ModdingTools.cfg`.

Press the key to open the console; press it again, or Esc, to close it. It works on the main menu
and in the world, though most commands need a save loaded.

While the console is open the game does not see the keyboard, so typing `wasd` does not walk the
hobbit. The mouse wheel scrolls the output.

| Key | Does |
|---|---|
| Enter | Runs the line |
| Up / Down | Walks through earlier commands |
| Tab | Completes a command name; lists the matches when there are several |
| PgUp / PgDn | Scrolls the output; Ctrl+Home / Ctrl+End jump to the ends |
| Ctrl+V | Pastes |
| Ctrl+Backspace | Deletes a word |
| Ctrl+L | Clears the output |

Put an argument with spaces in double quotes: `item.give "Crispy Fish Pie" 3`.

Everything typed is also written to `BepInEx/LogOutput.log`, and errors from the log show up in
the console as they happen (`log off` hides them, `log on Warning` or `log on Info` shows more).
While a command runs, everything it logs is shown too, whatever the level.

## Commands

`help` lists every command with its arguments, grouped by the mod that added it; `help <name>`
shows one, and `help tale` lists every command with `tale` in its name. `<angle brackets>` are
required, `[square brackets]` optional with their default.

### Console

| Command | Does |
|---|---|
| `help [name]` | Lists commands, or those matching a name |
| `clear` | Clears the output |
| `history` | The commands typed this session |
| `reload` | Searches loaded mods for commands again |
| `log on\|off [level]` | Show BepInEx log lines in the console (default: errors only; `log on Warning` or `log on Info` for more) |
| `echo <words...>` | Prints its arguments |

### Content

| Command | Does |
|---|---|
| `json.reload` | Reloads every mod `.json` file now, without alt-tabbing |
| `json.items [filter]` | Item types added from JSON, with the mod that added each |
| `export` | Exports the game's data to the `Exported` folder, like the *Export Game to JSON* setting |

### Tales

| Command | Does |
|---|---|
| `tale.list` | Loaded `.twee` tales with their root quest's state |
| `tale.start <name or id>` | Starts a loaded tale |
| `tale.active` | Every active quest, shipped ones included |
| `tale.locations` | Every location name a tale can use (same as F10) |
| `tale.nearest` | The tale locations nearest the player (same as F9) |
| `tale.goto <location>` | Teleports the player to a tale location, e.g. `tale.goto "Green Dragon"` |
| `tale.skipintro on\|off` | Skip the intro tale on a new game |
| `tale.disableall on\|off` | Turn every tale off |
| `tale.simulate on\|off` | The game's "simulate all tales" debug flag |
| `articy <technical name or id>` | An Articy object's fields, for checking a generated node |
| `npcs`, `emotes`, `shots` | The names a tale can use for characters, emotes and camera shots |

### Items and money

| Command | Does |
|---|---|
| `item.find <text>` | Searches item types by name, modded ones included |
| `item.give <name> [count=1]` | Puts items in the backpack |
| `item.clear` | Destroys everything in the backpack |
| `coins <amount>` | Adds coins; a negative amount removes them |

### Time and weather

| Command | Does |
|---|---|
| `time` | Date, time, period, season and weather |
| `time.set <hour> [minute=0]` | Sets the clock with no sleep sequence |
| `time.add <hours> [minutes=0]` | Moves the clock; negative goes back |
| `time.tomorrow` | Runs the day transition to the next morning |
| `time.freeze on\|off` | Stops or restarts the clock |
| `time.scale <seconds>` | Real seconds per game hour (the game uses 45) |
| `weather <condition>` / `weather clear` | Overrides the weather; a wrong name lists the conditions |
| `season <name>` / `season clear` | Overrides the season |

### Player, camera and places

| Command | Does |
|---|---|
| `player.pos` | The player's position and rotation; also copied to the clipboard |
| `camera.pos` | The active camera's position and rotation; also copied to the clipboard |
| `tp <x> <y> <z> [yaw]` | Teleports the player to coordinates |
| `tp <place>` | Teleports the player to a map location by name |
| `places [filter]` | Map locations currently loaded, with coordinates |
| `freecam` / `freecam start` | Free-roam camera: mouse looks, WASD moves, Q/E down and up, Shift fast, Ctrl slow, wheel changes speed |
| `freecam stop` | Back to the game's camera |
| `freecam speed <m/s>` | Sets the base speed |
| `freecam <x> <y> <z> [pitch yaw]` | Places the free camera (starts it if needed) |
| `hud on\|off` | Shows or hides the HUD |
| `screenshot [name] [scale=1]` | Saves a PNG without the console to `Exported/Screenshots` |

The free camera stops moving while the console is open, so you can type with it placed.
`freecam` and `player.pos` are a quick way to find coordinates for a tale's `<!--Location:-->`.

### NPCs and relationships

| Command | Does |
|---|---|
| `npc.list [filter]` | NPCs in the loaded world, with position and distance |
| `npc.goto <name>` | Teleports the player next to an NPC |
| `rel.met <key>` | Marks a relationship target as met |
| `rel.xp <key> <amount>` | Adds relationship XP |
| `rel.max` | Maxes every relationship |
| `villagepoints <points>` | Sets the village points |

### Game

| Command | Does |
|---|---|
| `pause` / `resume` / `timescale <x>` | Unity time scale |
| `menu` | Leaves the world for the main menu |
| `state` | The active game state |
| `debugui [on\|off]` | Opens the game's own **Debug Menu**: DateTime, NPC, Quest, Inventory, Audio, Relationship, Graphics, Achievements, Gardening, Tools, Room Progression, Club, Capture Tools, Miscellaneous and Benchmark panels. Its X button, or `debugui off`, closes it |
| `find <text>` | Loaded GameObjects whose name contains the text |
| `dump <path or name>` | A GameObject's components and their fields |

The shipped build still contains the game's own Debug Menu, and `debugui` opens it. It is the
quickest way to add items, set relationships, start shipped quests, change the date or run the
benchmark: fifteen panels of what the developers used. The console draws over it, so both can be
used together.

## Adding commands from your mod

Put `[ConsoleCommand]` on a static method anywhere in your plugin's assembly, or on an instance
method of your `BaseUnityPlugin` class. The console finds it when it opens; `reload` finds it
again after a hot reload.

```csharp
using TOTS_ModdingTools;

public static class MyModCommands
{
    [ConsoleCommand("mymod.spawn", "Spawns one of my things: mymod.spawn <name> [count=1]")]
    private static string Spawn(string name, int count = 1)
    {
        // ... do it ...
        return $"Spawned {count} x {name}";
    }

    [ConsoleCommand("mymod.status", "Prints what my mod is up to")]
    private static IEnumerable<string> Status(ConsoleContext console)
    {
        console.PrintWarning("Still warming up.");
        yield return "Line one";
        yield return "Line two";
    }
}
```

- **Arguments** come from the typed words, in order. Supported types: `string`, `int`, `long`,
  `ulong`, `float`, `double`, `bool` (`on`/`off`/`true`/`false`/`1`/`0`), any `enum` (by name,
  case-insensitive) and a last `string[]` that takes the rest of the line. A parameter with a
  default value may be left out. Anything else makes the command skip with a warning in the log.
- **`ConsoleContext`** as the first parameter gives `Print`, `PrintWarning`, `PrintError` and
  the raw text after the command name, for commands that want to print as they go.
- **The return value** is printed: `void` prints nothing, a `string` prints as is, any other
  `IEnumerable` prints one line per element, anything else prints its `ToString()`.
- **Exceptions** are caught: the message shows in red in the console and the full stack goes to
  the log.
- **Names** are case-insensitive. Dots are only a convention. A name another mod also uses is
  registered under `YourModName.name` instead, with a warning in the log, so both stay reachable.
  Built-in commands keep the bare name.
- A long-running thing (a recording, a benchmark) is best started by one command and stopped by
  another that clears a static flag; the console does not run commands over several frames.

<details>
<summary>Under the hood</summary>

- `Scripts/DeveloperConsole/`: `ConsoleCommandAttribute` and `ConsoleContext` are the public
  surface; `ConsoleCommandRegistry` scans `Chainloader.PluginInfos` (every plugin assembly once),
  tokenises lines and binds parameters; `DeveloperConsole` is the IMGUI panel; `BuiltInCommands`
  holds the commands above; `FreeRoamCamera` is an `IVirtualCamera` registered with the game's
  `CameraManager`; `GameInputBlocker` keeps the game's action maps disabled while the console or
  the free camera owns the keyboard.
- Keys are read from the Input System (`Keyboard.current`, `onTextInput`), not from IMGUI
  events, so typing works whatever input handling the game was built with.
- The game's `DebugFreeCamera` only reads a second gamepad, which is why there is a separate one.
- The hotkey is read directly from `Keyboard.current[key]`, outside the game's action asset, so
  it keeps working while that asset is held disabled.
</details>
