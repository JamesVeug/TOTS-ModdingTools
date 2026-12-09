using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Articy.Unity;
using BepInEx.Logging;
using TotS;
using TotS.Character.NPCCharacter;
using TotS.DateTime;
using TotS.DateTime.Weather;
using TotS.Input;
using TotS.Inventory;
using TotS.Items;
using TotS.Quests;
using TotS.UI;
using TotS.World;
using UnityEngine;
using Object = UnityEngine.Object;
using GameInventoryManager = TotS.Inventory.InventoryManager;

namespace TOTS_ModdingTools;

/// <summary>
/// The commands Modding Tools ships with. Each is a static method with <see cref="ConsoleCommandAttribute"/>;
/// the registry finds them the same way it finds any other mod's.
/// </summary>
internal static class BuiltInCommands
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // ---- console ---------------------------------------------------------------------------

    [ConsoleCommand("help", "Lists commands, or those matching a name: help [name]")]
    private static void Help(ConsoleContext ctx, string name = null)
    {
        if (!string.IsNullOrEmpty(name))
        {
            if (!ConsoleCommandRegistry.TryGet(name, out ConsoleCommand one))
            {
                List<ConsoleCommand> matches = ConsoleCommandRegistry.Commands.Where(c => Contains(c.Name, name)).ToList();
                if (matches.Count == 0)
                {
                    ctx.PrintError($"No command called '{name}'.");
                    return;
                }
                int width = Math.Min(28, matches.Max(c => c.Usage.Length));
                foreach (ConsoleCommand command in matches)
                {
                    string pad = command.Usage.Length < width ? new string(' ', width - command.Usage.Length) : " ";
                    ctx.Print($"  {command.Usage}{pad} {command.Description}");
                }
                return;
            }
            ctx.Print(one.Usage, DeveloperConsole.EchoColor);
            if (!string.IsNullOrEmpty(one.Description)) ctx.Print("  " + one.Description);
            ctx.Print("  from " + one.ModName, DeveloperConsole.HintColor);
            return;
        }

        foreach (IGrouping<string, ConsoleCommand> group in ConsoleCommandRegistry.Commands
                     .GroupBy(c => c.ModName)
                     .OrderBy(g => g.Any(c => c.BuiltIn) ? 0 : 1)
                     .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            ctx.Print(group.Key, DeveloperConsole.EchoColor);
            int width = Math.Min(28, group.Max(c => c.Usage.Length));
            foreach (ConsoleCommand command in group)
            {
                string usage = command.Usage;
                string pad = usage.Length < width ? new string(' ', width - usage.Length) : " ";
                ctx.Print($"  {usage}{pad} {command.Description}");
            }
        }
        ctx.Print("Quote an argument with spaces: item.give \"Crispy Fish Pie\" 2", DeveloperConsole.HintColor);
    }

    [ConsoleCommand("clear", "Clears the console output (also Ctrl+L)")]
    private static void Clear()
    {
        DeveloperConsole.Instance?.Clear();
    }

    [ConsoleCommand("history", "Shows the commands typed this session")]
    private static IEnumerable<string> History()
    {
        return DeveloperConsole.Instance?.History ?? Array.Empty<string>();
    }

    [ConsoleCommand("reload", "Searches loaded mods for commands again")]
    private static string Reload()
    {
        ConsoleCommandRegistry.Discover();
        return $"{ConsoleCommandRegistry.Commands.Count()} commands.";
    }

    [ConsoleCommand("log", "Shows BepInEx log lines in the console: log on|off [Error|Warning|Message|Info|Debug]")]
    private static string Log(bool on, LogLevel level = LogLevel.Warning)
    {
        DeveloperConsole console = DeveloperConsole.Instance;
        if (console == null) return "No console.";
        console.LogTail = on;
        console.LogTailLevel = level;
        return on ? $"Showing log lines at {level} and above." : "Log lines hidden.";
    }

    [ConsoleCommand("echo", "Prints its arguments")]
    private static string Echo(string[] words)
    {
        return string.Join(" ", words);
    }

    // ---- content loading -------------------------------------------------------------------

    [ConsoleCommand("json.reload", "Reloads every mod .json file now, without alt-tabbing")]
    private static string JsonReload()
    {
        ModdingToolsPlugin.LoadAllFiles();
        return "Reloaded all JSON files.";
    }

    [ConsoleCommand("json.items", "Lists the item types added from JSON, with the mod that added each")]
    private static IEnumerable<string> JsonItems(string filter = null)
    {
        IEnumerable<NewItemType> items = ItemTypeManager.NewItemTypes;
        if (!string.IsNullOrEmpty(filter))
        {
            items = items.Where(i => Contains(i.ItemType != null ? i.ItemType.name : "", filter) || Contains(i.modGUID, filter));
        }
        List<string> lines = items.Select(i => $"{(i.ItemType != null ? i.ItemType.name : "?")}  ({i.modGUID})").ToList();
        if (lines.Count == 0) lines.Add("No JSON item types loaded.");
        return lines;
    }

    [ConsoleCommand("export", "Exports the game's data to the Exported folder, like the Export Game to JSON setting")]
    private static string Export()
    {
        ModdingToolsPlugin.ExportAllFiles();
        return "Exported to " + ModdingToolsPlugin.ExportPath;
    }

    // ---- tales -----------------------------------------------------------------------------

    [ConsoleCommand("tale.list", "Lists loaded .twee tales and their root quest state")]
    private static IEnumerable<string> TaleList()
    {
        if (TaleManager.LoadedTales.Count == 0)
        {
            yield return "No tales loaded.";
            yield break;
        }

        QuestManager quests = Singleton<QuestManager>.Exists ? Singleton<QuestManager>.Instance : null;
        foreach (TaleManager.LoadedTale tale in TaleManager.LoadedTales)
        {
            string state = "(quests not built yet)";
            if (quests != null)
            {
                IQuest quest = quests.GetQuest(tale.Root.Id);
                state = quest != null ? quest.State.ToString() : "(no quest)";
            }
            yield return $"{tale.Package.name}  root {tale.Root.Id}  {state}  {Path.GetFileName(tale.FilePath)}";
        }
    }

    [ConsoleCommand("tale.start", "Starts a loaded tale by package name or root id")]
    private static string TaleStart(string tale)
    {
        TaleManager.LoadedTale found = FindTale(tale);
        if (found == null) return $"No loaded tale matches '{tale}'. 'tale.list' shows them.";
        if (!Singleton<QuestManager>.Exists) return "Quests are not built yet; load into the world first.";

        IQuest quest = Singleton<QuestManager>.Instance.GetQuest(found.Root.Id);
        if (quest == null) return $"The quest manager has no quest for root {found.Root.Id}.";
        if (quest.IsActive) return $"{found.Package.name} is already active ({quest.State}).";
        quest.StartQuest();
        return $"Started {found.Package.name}: now {quest.State}.";
    }

    [ConsoleCommand("tale.active", "Lists every active quest, shipped ones included")]
    private static IEnumerable<string> TaleActive()
    {
        if (!Singleton<QuestManager>.Exists)
        {
            yield return "Quests are not built yet.";
            yield break;
        }

        List<IQuest> active = Singleton<QuestManager>.Instance.GetActiveQuests();
        if (active.Count == 0)
        {
            yield return "No active quests.";
            yield break;
        }
        foreach (IQuest quest in active)
        {
            string parent = quest.Parent != null ? "  under " + quest.Parent.Name : "";
            yield return $"{quest.Name}  [{quest.State}] id {quest.ID}{parent}";
        }
    }

    [ConsoleCommand("tale.locations", "Lists every location name a tale can use (same as F10)")]
    private static void TaleLocations()
    {
        TaleManager.LogAllArticyLocations();
    }

    [ConsoleCommand("tale.nearest", "Lists the tale locations nearest the player (same as F9)")]
    private static void TaleNearest()
    {
        TaleManager.LogNearestLocations();
    }

    [ConsoleCommand("tale.goto", "Teleports the player to a tale location name, e.g. tale.goto \"Green Dragon\"")]
    private static string TaleGoto(string[] location)
    {
        string name = string.Join(" ", location);
        if (name.Length == 0) return "Give a location name; 'tale.locations' lists them.";
        if (!TaleManager.TryFindMapLocationFor(name, out Transform where))
        {
            return $"'{name}' is not a known location, or that part of the map is not loaded.";
        }
        return WarpPlayerTo(where);
    }

    [ConsoleCommand("tale.skipintro", "Skip the intro tale on a new game: tale.skipintro on|off")]
    private static string TaleSkipIntro(bool on)
    {
        InputManager.Instance.Options.SkipIntroTale = on;
        return "SkipIntroTale = " + on;
    }

    [ConsoleCommand("tale.disableall", "Turn every tale off: tale.disableall on|off")]
    private static string TaleDisableAll(bool on)
    {
        InputManager.Instance.Options.DisableAllTales = on;
        return "DisableAllTales = " + on;
    }

    [ConsoleCommand("tale.simulate", "The game's 'simulate all tales' debug flag: tale.simulate on|off")]
    private static string TaleSimulate(bool on)
    {
        InputManager.Instance.Options.SimulateAllTales = on;
        return "SimulateAllTales = " + on;
    }

    [ConsoleCommand("articy", "Shows an Articy object's fields by technical name or id")]
    private static IEnumerable<string> Articy(string nameOrId)
    {
        ArticyObject found = null;
        if (ulong.TryParse(nameOrId, NumberStyles.Integer, Inv, out ulong id))
        {
            found = TaleManager.GetArticyObject<ArticyObject>(id);
        }
        if (found == null)
        {
            found = ArticyDatabase.GetObject(nameOrId);
        }
        if (found == null)
        {
            found = ArticyDatabase.Instance.mLiveObjects.FirstOrDefault(o => o != null && Contains(o.TechnicalName, nameOrId));
        }
        if (found == null)
        {
            yield return $"No Articy object matches '{nameOrId}'.";
            yield break;
        }

        yield return $"{found.GetType().Name}  {found.TechnicalName}  id {found.Id}  parent {found.ParentId}";
        foreach (string line in DescribeObject(found, 80))
        {
            yield return line;
        }
    }

    [ConsoleCommand("npcs", "Lists the NPC names a tale can use")]
    private static IEnumerable<string> NpcNames()
    {
        return TaleManager.NPCNameToID.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase);
    }

    [ConsoleCommand("emotes", "Lists the emote names a tale line can carry")]
    private static IEnumerable<string> Emotes()
    {
        return TaleManager.EmoteNameToID.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase);
    }

    [ConsoleCommand("shots", "Lists the camera shot names a tale line can carry")]
    private static IEnumerable<string> Shots()
    {
        return TaleManager.CameraShotNameToID.Keys.OrderBy(k => k, StringComparer.OrdinalIgnoreCase);
    }

    // ---- items and money ---------------------------------------------------------------------

    [ConsoleCommand("item.find", "Searches item types by name, modded ones included")]
    private static IEnumerable<string> ItemFind(string text)
    {
        if (!Singleton<ItemManager>.Exists)
        {
            yield return "Items are not loaded yet.";
            yield break;
        }

        List<ItemType> matches = Singleton<ItemManager>.Instance.m_ItemTypes.Values
            .Where(t => t != null && Contains(t.name, text))
            .OrderBy(t => t.name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (matches.Count == 0)
        {
            yield return $"No item type contains '{text}'.";
            yield break;
        }
        foreach (ItemType type in matches.Take(60))
        {
            yield return type.name;
        }
        if (matches.Count > 60) yield return $"... and {matches.Count - 60} more; narrow the search.";
    }

    [ConsoleCommand("item.give", "Puts items in the backpack: item.give <name> [count=1]")]
    private static string ItemGive(string name, int count = 1)
    {
        if (!Singleton<ItemManager>.Exists || !Singleton<GameInventoryManager>.Exists) return "Load into the world first.";
        if (count < 1 || count > 999) return "Count must be 1 to 999.";

        ItemType type = FindItemType(name);
        if (type == null) return $"No item type called '{name}'; 'item.find {name}' searches.";

        Inventory backpack = Singleton<GameInventoryManager>.Instance.Backpack;
        List<Item> items = Singleton<ItemManager>.Instance.CreateItems(type, count);

        // Same dance as the game's InventoryDebugPanel: widen the backpack so nothing is refused.
        bool infinite = backpack.Capacity.IsInfinite;
        if (!infinite) backpack.UpdateCapacity(backpack.StackCount + items.Count);
        bool added = backpack.AddRange(items, false);
        if (!infinite) backpack.UpdateCapacity(backpack.StackCount);

        return added ? $"Added {count} x {type.name} to the backpack." : $"The backpack refused {type.name}.";
    }

    [ConsoleCommand("item.clear", "Destroys everything in the backpack")]
    private static string ItemClear()
    {
        if (!Singleton<GameInventoryManager>.Exists) return "Load into the world first.";
        Singleton<GameInventoryManager>.Instance.Backpack.DestroyAll();
        return "Backpack emptied.";
    }

    [ConsoleCommand("coins", "Adds coins (negative removes): coins <amount>")]
    private static string Coins(int amount)
    {
        if (!Singleton<GameInventoryManager>.Exists) return "Load into the world first.";
        GameInventoryManager inventory = Singleton<GameInventoryManager>.Instance;
        if (amount >= 0) inventory.AddCurrency(amount);
        else inventory.SubtractCurrency(Math.Min(-amount, inventory.PlayerCurrency));
        return $"Coins: {inventory.PlayerCurrency}";
    }

    // ---- time and weather --------------------------------------------------------------------

    [ConsoleCommand("time", "Shows the date, time, season and weather")]
    private static string TimeNow()
    {
        if (!Singleton<DateTimeManager>.Exists) return "No date/time yet; load into the world first.";
        DateTimeManager dt = Singleton<DateTimeManager>.Instance;
        ShireDateTime now = dt.CurrentDateTime;
        return $"{now.Date.Day} {now.Date}  {now.Time}  {dt.CalculateDayPeriod(now)}  {dt.CurrentSeason}{(dt.IsSeasonOverriden ? " (overridden)" : "")}  " +
               $"{dt.CurrentWeatherCondition}{(dt.IsWeatherConditionOverriden ? " (overridden)" : "")}  {dt.GameHourDurationInRealTimeSeconds:0.#}s per hour";
    }

    [ConsoleCommand("time.set", "Sets the clock without a sleep sequence: time.set <hour 0-23> [minute=0]")]
    private static string TimeSet(int hour, int minute = 0)
    {
        if (!Singleton<DateTimeManager>.Exists) return "Load into the world first.";
        if (hour < 0 || hour > 23 || minute < 0 || minute > 59) return "Hour 0-23, minute 0-59.";
        DateTimeManager dt = Singleton<DateTimeManager>.Instance;
        ShireDateTime target = new ShireDateTime(dt.CurrentDateTime.Date, new ShireTime(hour, minute));
        dt.OverrideTimeWithoutSleepSequence(target);
        return TimeNow();
    }

    [ConsoleCommand("time.add", "Moves the clock forward (negative back): time.add <hours> [minutes=0]")]
    private static string TimeAdd(int hours, int minutes = 0)
    {
        if (!Singleton<DateTimeManager>.Exists) return "Load into the world first.";
        DateTimeManager dt = Singleton<DateTimeManager>.Instance;
        dt.OverrideTimeWithoutSleepSequence(dt.CurrentDateTime.AddHours(hours).AddMinutes(minutes));
        return TimeNow();
    }

    [ConsoleCommand("time.tomorrow", "Runs the day transition to the next morning, like the game's debug panel")]
    private static string TimeTomorrow()
    {
        if (!Singleton<DateTimeManager>.Exists) return "Load into the world first.";
        DateTimeManager dt = Singleton<DateTimeManager>.Instance;
        dt.DoDayTransition(DayTransitionGameState.sDebugSequenceIdentifier, 1);
        return "Day transition started.";
    }

    [ConsoleCommand("time.freeze", "Stops or restarts the clock: time.freeze on|off")]
    private static string TimeFreeze(bool on)
    {
        if (!Singleton<DateTimeManager>.Exists) return "Load into the world first.";
        Singleton<DateTimeManager>.Instance.OverrideEnableTiming(!on);
        return on ? "Clock frozen." : "Clock running.";
    }

    [ConsoleCommand("time.scale", "Real seconds per game hour (the game uses 45): time.scale <seconds>")]
    private static string TimeScale(float secondsPerHour)
    {
        if (!Singleton<DateTimeManager>.Exists) return "Load into the world first.";
        if (secondsPerHour <= 0f) return "Must be above 0.";
        Singleton<DateTimeManager>.Instance.GameHourDurationInRealTimeSeconds = secondsPerHour;
        return $"{secondsPerHour:0.##} real seconds per game hour.";
    }

    [ConsoleCommand("weather", "Overrides the weather: weather <condition>, or weather clear")]
    private static string Weather(string condition)
    {
        if (!Singleton<DateTimeManager>.Exists) return "Load into the world first.";
        DateTimeManager dt = Singleton<DateTimeManager>.Instance;
        if (condition.Equals("clear", StringComparison.OrdinalIgnoreCase) || condition.Equals("off", StringComparison.OrdinalIgnoreCase))
        {
            dt.RemoveWeatherOverride();
            return "Weather override removed: " + dt.CurrentWeatherCondition;
        }
        if (!TryParseEnum(condition, out WeatherCondition weather))
        {
            return "Weather is one of: " + string.Join(", ", Enum.GetNames(typeof(WeatherCondition))) + ", or clear.";
        }
        dt.SetWeatherConditionOverride(weather);
        return "Weather: " + weather;
    }

    [ConsoleCommand("season", "Overrides the season: season Spring|Summer|Autumn|Winter, or season clear")]
    private static string Season(string season)
    {
        if (!Singleton<DateTimeManager>.Exists) return "Load into the world first.";
        DateTimeManager dt = Singleton<DateTimeManager>.Instance;
        if (season.Equals("clear", StringComparison.OrdinalIgnoreCase) || season.Equals("off", StringComparison.OrdinalIgnoreCase))
        {
            dt.RemoveSeasonOverride();
            return "Season override removed: " + dt.CurrentSeason;
        }
        if (!TryParseEnum(season, out ShireDateTimeConstants.Season value))
        {
            return "Season is Spring, Summer, Autumn, Winter, or clear.";
        }
        dt.SetSeasonOverride(value);
        return "Season: " + value;
    }

    // ---- player, camera, places --------------------------------------------------------------

    [ConsoleCommand("player.pos", "Prints the player's position and rotation and copies them to the clipboard")]
    private static string PlayerPos()
    {
        if (!TryGetPlayer(out Player player)) return "No player; load into the world first.";
        string text = FormatPose(player.transform);
        GUIUtility.systemCopyBuffer = text;
        string place = MapLocation.CurrentLocation;
        return $"Player  {text}{(string.IsNullOrEmpty(place) ? "" : "  at " + place)}  (copied)";
    }

    [ConsoleCommand("camera.pos", "Prints the active camera's position and rotation and copies them to the clipboard")]
    private static string CameraPos()
    {
        CameraManager manager = CameraManager.Instance;
        if (manager == null || manager.MainCamera == null) return "No camera yet.";
        Transform camera = manager.MainCamera.transform;
        string text = FormatPose(camera);
        GUIUtility.systemCopyBuffer = text;
        string which = manager.CurrentCamera != null ? manager.CurrentCamera.Name : "main";
        return $"Camera ({which})  {text}  fov {manager.MainCamera.fieldOfView:0.#}  (copied)";
    }

    [ConsoleCommand("tp", "Teleports the player: tp <x> <y> <z> [yaw], or tp <map location name>")]
    private static string Teleport(string[] args)
    {
        if (args.Length == 0) return "tp <x> <y> <z> [yaw], or tp <location name>; 'places' lists names.";
        if (!TryGetPlayer(out Player player)) return "No player; load into the world first.";

        if (args.Length >= 3 && TryFloat(args[0], out float x) && TryFloat(args[1], out float y) && TryFloat(args[2], out float z))
        {
            Quaternion rotation = player.transform.rotation;
            if (args.Length >= 4 && TryFloat(args[3], out float yaw)) rotation = Quaternion.Euler(0f, yaw, 0f);
            Singleton<PlayerManager>.Instance.WarpActivePlayer(new Location(new Vector3(x, y, z), rotation));
            return "Warped to " + FormatPose(player.transform);
        }

        string name = string.Join(" ", args);
        MapLocation place = FindMapLocation(name);
        if (place == null) return $"No map location matches '{name}'; 'places' lists them.";
        return WarpPlayerTo(place.transform);
    }

    [ConsoleCommand("places", "Lists the map locations currently loaded, for tp")]
    private static IEnumerable<string> Places(string filter = null)
    {
        List<MapLocation> places = Object.FindObjectsByType<MapLocation>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(p => p != null)
            .OrderBy(p => MapLocationName(p), StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (!string.IsNullOrEmpty(filter)) places = places.Where(p => Contains(MapLocationName(p), filter)).ToList();
        if (places.Count == 0)
        {
            yield return "No map locations loaded.";
            yield break;
        }
        foreach (MapLocation place in places)
        {
            Vector3 p = place.transform.position;
            yield return $"{MapLocationName(place)}  ({p.x:0.#}, {p.y:0.#}, {p.z:0.#}){(place.IsUnlocked ? "" : "  locked")}";
        }
    }

    [ConsoleCommand("freecam", "Free-roam camera: freecam start|stop, or freecam <x> <y> <z> [pitch yaw] to place it")]
    private static string FreeCam(string[] args)
    {
        if (args.Length == 0) return FreeRoamCamera.IsRunning ? "Free-roam camera is running; 'freecam stop' ends it." : FreeRoamCamera.Start();

        switch (args[0].ToLowerInvariant())
        {
            case "start":
            case "on":
                return FreeRoamCamera.Start();
            case "stop":
            case "off":
                return FreeRoamCamera.Stop();
            case "speed":
                if (!FreeRoamCamera.IsRunning) return "Start the camera first.";
                if (args.Length < 2 || !TryFloat(args[1], out float speed)) return $"Speed is {FreeRoamCamera.Active.Speed:0.##} m/s; freecam speed <value> sets it.";
                FreeRoamCamera.Active.Speed = speed;
                return $"Speed {FreeRoamCamera.Active.Speed:0.##} m/s.";
        }

        if (args.Length >= 3 && TryFloat(args[0], out float x) && TryFloat(args[1], out float y) && TryFloat(args[2], out float z))
        {
            string started = FreeRoamCamera.IsRunning ? "" : FreeRoamCamera.Start() + "\n";
            if (!FreeRoamCamera.IsRunning) return started.Trim();
            Vector3 euler = FreeRoamCamera.Active.Transform.rotation.eulerAngles;
            if (args.Length >= 5 && TryFloat(args[3], out float pitch) && TryFloat(args[4], out float yaw)) euler = new Vector3(pitch, yaw, 0f);
            FreeRoamCamera.Active.SetPose(new Vector3(x, y, z), euler);
            return started + "Camera placed at " + FormatPose(FreeRoamCamera.Active.Transform);
        }

        return "freecam start|stop|speed <m/s>, or freecam <x> <y> <z> [pitch yaw].";
    }

    [ConsoleCommand("hud", "Shows or hides the HUD: hud on|off")]
    private static string Hud(bool on)
    {
        GameUI ui = Object.FindObjectOfType<GameUI>();
        if (ui == null) return "No game UI; load into the world first.";
        if (ui.m_HUDHidden == !on) return on ? "HUD already shown." : "HUD already hidden.";
        ui.ToggleHUD();
        return on ? "HUD shown." : "HUD hidden.";
    }

    [ConsoleCommand("screenshot", "Saves a screenshot without the console into Exported/Screenshots: screenshot [name] [scale=1]")]
    private static string Screenshot(string name = null, int scale = 1)
    {
        string folder = Path.Combine(ModdingToolsPlugin.ExportPath, "Screenshots");
        Directory.CreateDirectory(folder);
        string file = string.IsNullOrEmpty(name) ? DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") : name;
        if (!file.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) file += ".png";
        string path = Path.Combine(folder, file);

        DeveloperConsole.Instance?.HideFor(3);
        ScreenCapture.CaptureScreenshot(path, Mathf.Clamp(scale, 1, 4));
        return "Saving " + path;
    }

    // ---- NPCs and relationships -------------------------------------------------------------

    [ConsoleCommand("npc.list", "Lists NPCs in the loaded world with their position: npc.list [filter]")]
    private static IEnumerable<string> NpcList(string filter = null)
    {
        List<NPCInfo> npcs = Object.FindObjectsByType<NPCInfo>(FindObjectsSortMode.None)
            .Where(n => n != null)
            .OrderBy(n => n.DisplayName ?? n.name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (!string.IsNullOrEmpty(filter)) npcs = npcs.Where(n => Contains(n.DisplayName, filter) || Contains(n.name, filter)).ToList();
        if (npcs.Count == 0)
        {
            yield return "No NPCs loaded.";
            yield break;
        }
        Vector3 player = TryGetPlayer(out Player p) ? p.transform.position : Vector3.zero;
        foreach (NPCInfo npc in npcs)
        {
            Vector3 pos = npc.transform.position;
            string distance = p != null ? $"  {Vector3.Distance(player, pos):0}m away" : "";
            yield return $"{npc.DisplayName ?? npc.name}  ({pos.x:0.#}, {pos.y:0.#}, {pos.z:0.#}){distance}{(npc.HasMetPlayer ? "" : "  not met")}";
        }
    }

    [ConsoleCommand("npc.goto", "Teleports the player next to an NPC: npc.goto <name>")]
    private static string NpcGoto(string[] name)
    {
        string text = string.Join(" ", name);
        if (text.Length == 0) return "npc.goto <name>";
        NPCInfo npc = Object.FindObjectsByType<NPCInfo>(FindObjectsSortMode.None)
            .FirstOrDefault(n => n != null && (Contains(n.DisplayName, text) || Contains(n.name, text)));
        if (npc == null) return $"No loaded NPC matches '{text}'; 'npc.list' shows them.";
        return WarpPlayerTo(npc.transform);
    }

    [ConsoleCommand("rel.met", "Marks a relationship target as met: rel.met <key>")]
    private static string RelMet(string key)
    {
        if (!Singleton<RelationshipManager>.Exists) return "Load into the world first.";
        RelationshipManager rel = Singleton<RelationshipManager>.Instance;
        if (rel.GetRelationshipData(key) == null) return $"No relationship target '{key}'.";
        rel.SetPlayerMetTarget(key);
        return key + " has met the player.";
    }

    [ConsoleCommand("rel.xp", "Adds relationship XP: rel.xp <key> <amount>")]
    private static string RelXp(string key, int amount)
    {
        if (!Singleton<RelationshipManager>.Exists) return "Load into the world first.";
        RelationshipManager rel = Singleton<RelationshipManager>.Instance;
        RelationshipManager.RelationshipData data = rel.GetRelationshipData(key);
        if (data == null) return $"No relationship target '{key}'.";
        rel.AddXPToTarget(key, amount, false);
        return $"{key}: level {data.CurrentRelationshipLevel}, {data.CurrentXP} xp.";
    }

    [ConsoleCommand("rel.max", "Maxes every relationship, like the game's debug panel")]
    private static string RelMax()
    {
        if (!Singleton<RelationshipManager>.Exists) return "Load into the world first.";
        Singleton<RelationshipManager>.Instance.DebugSetMaxRelationship();
        return "All relationships at max.";
    }

    [ConsoleCommand("villagepoints", "Sets the village points: villagepoints <points>")]
    private static string VillagePoints(int points)
    {
        if (!Singleton<RelationshipManager>.Exists) return "Load into the world first.";
        Singleton<RelationshipManager>.Instance.SetVillagePoints(points, "DEBUG");
        return "Village points: " + Singleton<RelationshipManager>.Instance.VillagePoints;
    }

    // ---- game ------------------------------------------------------------------------------

    [ConsoleCommand("pause", "Sets Time.timeScale to 0; 'resume' puts it back")]
    private static string Pause()
    {
        Time.timeScale = 0f;
        return "Paused (timeScale 0).";
    }

    [ConsoleCommand("resume", "Sets Time.timeScale back to 1")]
    private static string Resume()
    {
        Time.timeScale = 1f;
        return "Resumed (timeScale 1).";
    }

    [ConsoleCommand("timescale", "Game speed: timescale <multiplier>")]
    private static string TimescaleCommand(float multiplier)
    {
        if (multiplier < 0f || multiplier > 100f) return "0 to 100.";
        Time.timeScale = multiplier;
        return "timeScale " + multiplier.ToString("0.##", Inv);
    }

    [ConsoleCommand("menu", "Leaves the world for the main menu")]
    private static string Menu()
    {
        if (!Singleton<TotsSystemGameStates>.Exists) return "No system states yet.";
        Singleton<TotsSystemGameStates>.Instance.LoadFrontEnd();
        return "Loading the main menu.";
    }

    [ConsoleCommand("state", "Shows the active game state")]
    private static string State()
    {
        if (!Singleton<GameStateManager>.Exists) return "No game state manager yet.";
        GameStateManager.GameState state = Singleton<GameStateManager>.Instance.CurrentState;
        return state != null ? state.DebugFullName : "(none)";
    }

    [ConsoleCommand("debugui", "Opens the game's own Debug Menu (DateTime, NPC, Quest, Inventory, ...): debugui [on|off]")]
    private static string DebugUi(bool on = true)
    {
        if (!Singleton<TotsGameStates>.Exists) return "Load into the world first.";
        TotsGameStates states = Singleton<TotsGameStates>.Instance;
        if (states.DebugGameState == null) return "This build has no debug game state.";
        if (on && (states.UIPrefabLookUp == null || states.UIPrefabLookUp.DebugUIPrefab == null)) return "This build ships no debug UI prefab.";
        states.DebugGameState.Enabled = on;
        return on ? "Debug Menu opened; its X button or 'debugui off' closes it." : "Debug Menu closed.";
    }

    [ConsoleCommand("find", "Finds loaded GameObjects by name: find <text>")]
    private static IEnumerable<string> Find(string text)
    {
        List<Transform> matches = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(t => t != null && Contains(t.name, text))
            .Take(60)
            .ToList();
        if (matches.Count == 0)
        {
            yield return $"Nothing named like '{text}'.";
            yield break;
        }
        foreach (Transform t in matches)
        {
            yield return $"{HierarchyPath(t)}{(t.gameObject.activeInHierarchy ? "" : "  (inactive)")}";
        }
        if (matches.Count == 60) yield return "... more; narrow the search.";
    }

    [ConsoleCommand("dump", "Shows a GameObject's components and their fields: dump <path or name>")]
    private static IEnumerable<string> Dump(string path)
    {
        GameObject go = GameObject.Find(path);
        if (go == null)
        {
            go = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(t => t != null && string.Equals(t.name, path, StringComparison.OrdinalIgnoreCase))?.gameObject;
        }
        if (go == null)
        {
            yield return $"No GameObject at '{path}'. 'find' can locate it.";
            yield break;
        }

        yield return $"{HierarchyPath(go.transform)}  pos {FormatPose(go.transform)}";
        foreach (Component component in go.GetComponents<Component>())
        {
            if (component == null)
            {
                yield return "  (missing script)";
                continue;
            }
            yield return "  " + component.GetType().FullName;
            foreach (string line in DescribeObject(component, 40))
            {
                yield return "    " + line;
            }
        }
    }

    // ---- helpers ---------------------------------------------------------------------------

    private static bool Contains(string haystack, string needle)
    {
        return !string.IsNullOrEmpty(haystack) && haystack.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static bool TryFloat(string text, out float value)
    {
        return float.TryParse(text, NumberStyles.Float, Inv, out value);
    }

    private static bool TryParseEnum<T>(string text, out T value) where T : struct
    {
        return Enum.TryParse(text, true, out value);
    }

    private static bool TryGetPlayer(out Player player)
    {
        player = null;
        if (!Singleton<PlayerManager>.Exists) return false;
        player = Singleton<PlayerManager>.Instance.ActivePlayer;
        return player != null;
    }

    private static string FormatPose(Transform t)
    {
        Vector3 p = t.position;
        Vector3 e = t.rotation.eulerAngles;
        return string.Format(Inv, "{0:0.##} {1:0.##} {2:0.##}  rot {3:0.#} {4:0.#} {5:0.#}", p.x, p.y, p.z, e.x, e.y, e.z);
    }

    private static string WarpPlayerTo(Transform target)
    {
        if (!TryGetPlayer(out Player player)) return "No player; load into the world first.";
        float halfHeight = player.PlayerHub != null && player.PlayerHub.Collider != null ? player.PlayerHub.Collider.height * 0.5f : 1f;
        Vector3 position = NavMeshUtils.GetTeleportToPosition(target, halfHeight);
        Vector3 look = target.position - position;
        Quaternion rotation = look.sqrMagnitude > 0.001f ? Quaternion.LookRotation(look, Vector3.up) : player.transform.rotation;
        Singleton<PlayerManager>.Instance.WarpActivePlayer(new Location(position, rotation));
        return "Warped to " + FormatPose(player.transform);
    }

    private static string MapLocationName(MapLocation place)
    {
        string name = place.Identifier != null ? place.Identifier.DisplayNameLocalized : null;
        // An unlocalised identifier comes back as its key, e.g. "WCN_Doorway.DisplayName".
        if (!string.IsNullOrEmpty(name) && name.EndsWith(".DisplayName", StringComparison.Ordinal))
            name = name.Substring(0, name.Length - ".DisplayName".Length);
        return string.IsNullOrEmpty(name) ? place.name : name;
    }

    private static MapLocation FindMapLocation(string name)
    {
        MapLocation[] all = Object.FindObjectsByType<MapLocation>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        return all.FirstOrDefault(p => p != null && string.Equals(MapLocationName(p), name, StringComparison.OrdinalIgnoreCase))
               ?? all.FirstOrDefault(p => p != null && string.Equals(p.name, name, StringComparison.OrdinalIgnoreCase))
               ?? all.FirstOrDefault(p => p != null && (Contains(MapLocationName(p), name) || Contains(p.name, name)));
    }

    private static ItemType FindItemType(string name)
    {
        if (ItemTypeManager.TryGetItemType(name, out ItemType modded) && modded != null) return modded;
        ItemManager items = Singleton<ItemManager>.Instance;
        return items.GetItemType(t => string.Equals(t.name, name, StringComparison.OrdinalIgnoreCase))
               ?? items.GetItemType(t => Contains(t.name, name));
    }

    private static TaleManager.LoadedTale FindTale(string nameOrId)
    {
        if (ulong.TryParse(nameOrId, NumberStyles.Integer, Inv, out ulong id))
        {
            TaleManager.LoadedTale byId = TaleManager.LoadedTales.FirstOrDefault(t => t.Root.Id == id);
            if (byId != null) return byId;
        }
        return TaleManager.LoadedTales.FirstOrDefault(t => string.Equals(t.Package.name, nameOrId, StringComparison.OrdinalIgnoreCase))
               ?? TaleManager.LoadedTales.FirstOrDefault(t => Contains(t.Package.name, nameOrId) || Contains(Path.GetFileNameWithoutExtension(t.FilePath), nameOrId));
    }

    private static string HierarchyPath(Transform t)
    {
        StringBuilder sb = new StringBuilder(t.name);
        while (t.parent != null)
        {
            t = t.parent;
            sb.Insert(0, t.name + "/");
        }
        return sb.ToString();
    }

    /// <summary>Fields and simple properties of any object, one per line, capped.</summary>
    private static IEnumerable<string> DescribeObject(object target, int max)
    {
        int shown = 0;
        Type type = target.GetType();
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        for (Type t = type; t != null && t != typeof(object) && t != typeof(MonoBehaviour) && t != typeof(Component); t = t.BaseType)
        {
            foreach (FieldInfo field in t.GetFields(flags | BindingFlags.DeclaredOnly))
            {
                if (shown++ >= max) { yield return "..."; yield break; }
                yield return $"{field.Name} = {SafeValue(() => field.GetValue(target))}";
            }
            foreach (PropertyInfo property in t.GetProperties(flags | BindingFlags.DeclaredOnly))
            {
                if (!property.CanRead || property.GetIndexParameters().Length > 0) continue;
                if (shown++ >= max) { yield return "..."; yield break; }
                yield return $"{property.Name} => {SafeValue(() => property.GetValue(target))}";
            }
        }
    }

    private static string SafeValue(Func<object> read)
    {
        try
        {
            object value = read();
            switch (value)
            {
                case null: return "null";
                case string s: return "\"" + s + "\"";
                case Object unityObject: return unityObject ? unityObject.name + " (" + value.GetType().Name + ")" : "null (destroyed)";
                case System.Collections.ICollection collection: return $"{value.GetType().Name}[{collection.Count}]";
                default: return value.ToString();
            }
        }
        catch (Exception e)
        {
            return "<" + (e.InnerException ?? e).GetType().Name + ">";
        }
    }
}
