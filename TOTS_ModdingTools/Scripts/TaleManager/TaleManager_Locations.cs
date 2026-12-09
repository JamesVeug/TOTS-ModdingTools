using System.Collections.Generic;
using System.Linq;
using Articy.Tots;
using Articy.Unity;
using TOTS_ModdingTools;
using TotS;
using TotS.Speech;
using TotS.World;
using UnityEngine;

public static partial class TaleManager
{
    /// <summary>
    /// The Articy "Locations" entities a Scene passage can be staged at, keyed by the name an author
    /// writes in a .twee file. Built once on first use.
    /// </summary>
    private static Dictionary<string, ArticyObject> articyLocations;

    /// <summary>The display names as authored, for listing. Excludes the simplified aliases.</summary>
    private static readonly List<string> articyLocationNames = new List<string>();

    /// <summary>
    /// Locations entities have meaningless technical names (Ntt_0293A560), so the usable name is the
    /// display name inside their LocationProperties feature - "Orlo Proudfoot's Home". Both are
    /// registered, along with a spaces-and-punctuation-stripped form, so an author can write the
    /// name however reads best.
    /// </summary>
    private static Dictionary<string, ArticyObject> GetArticyLocations()
    {
        if (articyLocations != null)
        {
            return articyLocations;
        }

        articyLocations = new Dictionary<string, ArticyObject>(System.StringComparer.OrdinalIgnoreCase);

        ArticyDatabase database = ArticyDatabase.Instance;
        if (database == null || database.mPackages == null)
        {
            APILogger.LogError("Cannot list locations: the Articy database is not loaded yet.");
            return articyLocations;
        }

        // mLiveObjects is empty at this point (see ExportArticy.cs), so walk the packages instead.
        foreach (ArticyPackageDefinition definition in database.mPackages)
        {
            ArticyPackage package = Resources.Load(definition.PackagePath, typeof(ArticyPackage)) as ArticyPackage;
            if (package == null || package.mObjects == null)
            {
                continue;
            }

            foreach (ArticyObject articyObject in package.mObjects)
            {
                if (!(articyObject is Locations location))
                {
                    continue;
                }

                Register(location.technicalName, location);
                Register(location.Template?.LocationProperties?.LocationDisplayNameValue, location);
            }
        }

        APILogger.LogInfo("Found " + articyLocations.Count + " location names for tales to use.");
        return articyLocations;

        void Register(string name, ArticyObject articyObject)
        {
            if (string.IsNullOrEmpty(name))
            {
                return;
            }

            name = name.Trim();
            // "DoNotDisplay" is the game's own placeholder on locations with no real name.
            if (name.Length == 0 || name.StartsWith("DoNotDisplay", System.StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (!articyLocations.ContainsKey(name))
            {
                articyLocationNames.Add(name);
            }

            articyLocations[name] = articyObject;
            string stripped = Simplify(name);
            if (!articyLocations.ContainsKey(stripped))
            {
                articyLocations[stripped] = articyObject;
            }
        }
    }

    /// <summary>
    /// Reduces a name to just its letters and digits, so "Orlo Proudfoot's Home",
    /// "OrloProudfootsHome" and "orlo_proudfoots_home" all match the same location.
    /// </summary>
    private static string Simplify(string name)
    {
        return new string(name.Where(char.IsLetterOrDigit).ToArray());
    }

    /// <summary>
    /// Resolves a name written in a .twee file to the Articy Locations entity the game uses to stage
    /// a conversation.
    /// </summary>
    public static bool TryFindArticyLocation(string locationName, out ArticyObject result)
    {
        result = null;
        if (string.IsNullOrEmpty(locationName))
        {
            return false;
        }

        Dictionary<string, ArticyObject> locations = GetArticyLocations();
        return locations.TryGetValue(locationName.Trim(), out result)
               || locations.TryGetValue(Simplify(locationName), out result);
    }

    /// <summary>
    /// Writes every name a Scene passage can be staged at to the log. Bound to F10.
    /// </summary>
    public static void LogAllArticyLocations()
    {
        GetArticyLocations();
        List<string> names = articyLocationNames
            .OrderBy(a => a, System.StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (names.Count == 0)
        {
            APILogger.LogInfo("No locations found. The Articy database may not be loaded yet.");
            return;
        }

        APILogger.LogInfo("=== " + names.Count + " locations a Scene passage can use ===\n"
                          + string.Join("\n", names));
    }

    /// <summary>
    /// Logs the nearest named locations to where the player is standing, so an author can find the
    /// right name for the spot they are looking at. Bound to F9.
    /// </summary>
    public static void LogNearestLocations()
    {
        PlayerManager playerManager = Singleton<PlayerManager>.Instance;
        if (playerManager == null || !playerManager.HasPlayer)
        {
            APILogger.LogInfo("No active player. Load a save first.");
            return;
        }

        MapLocationManager mapLocationManager = Singleton<MapLocationManager>.Instance;
        if (mapLocationManager == null || mapLocationManager.ActiveMapLocations == null)
        {
            APILogger.LogInfo("No map locations are loaded yet.");
            return;
        }

        Vector3 position = playerManager.ActivePlayer.Transform.position;

        // MapLocations are the things actually placed in the world; each points back at the Articy
        // entity a tale names through its identifier's ArticyRef.
        List<string> lines = mapLocationManager.ActiveMapLocations
            .Where(a => a != null && a.Identifier != null)
            .Select(a => new
            {
                Distance = Vector3.Distance(position, a.transform.position),
                Name = ArticyNameFor(a.Identifier)
            })
            .Where(a => a.Name != null)
            .OrderBy(a => a.Distance)
            .Take(8)
            .Select(a => "  " + a.Distance.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)
                         + "m  <!--Location:" + a.Name + "-->")
            .ToList();

        if (lines.Count == 0)
        {
            APILogger.LogInfo("Nothing nearby is usable in a tale. Press F10 for the full list.");
            return;
        }

        APILogger.LogInfo("=== Nearest locations ===\n" + string.Join("\n", lines));
    }

    /// <summary>
    /// A world location is only usable from a tale if its identifier was linked to an Articy entity;
    /// that link is optional, so this returns null for locations a tale cannot name.
    /// </summary>
    private static string ArticyNameFor(WorldSystemIdentifier identifier)
    {
        if (identifier.ArticyRef == null || identifier.ArticyRef.id == 0UL)
        {
            return null;
        }

        Locations location = GetArticyObject<Locations>(identifier.ArticyRef.id);
        if (location == null)
        {
            return null;
        }

        string displayName = location.Template?.LocationProperties?.LocationDisplayNameValue;
        return string.IsNullOrEmpty(displayName) ? location.technicalName : displayName;
    }

    /// <summary>
    /// Conversation node id -> the location it should be staged at, from
    /// &lt;!--Location:X--&gt;. The key is always a dialogue *container* - a Prompt, or the scene
    /// container built for a Dialogue that names a location of its own - because a container is the
    /// only thing the game will stage. Filled in by ArticyPackageLoader while building the package.
    /// </summary>
    public static Dictionary<ulong, string> DialogueLocations = new Dictionary<ulong, string>();

    /// <summary>
    /// Hooks up every &lt;!--Location:--&gt; directive collected while loading tales. Called once,
    /// after the packages are registered with the database.
    /// </summary>
    public static void ApplyDialogueLocations()
    {
        foreach (KeyValuePair<ulong, string> pair in DialogueLocations)
        {
            ulong promptId = pair.Key;
            string locationName = pair.Value;

            ArticyObject prompt = GetArticyObject<ArticyObject>(promptId);
            if (prompt == null)
            {
                continue;
            }

            if (!TryFindArticyLocation(locationName, out ArticyObject _))
            {
                APILogger.LogError("Tale '" + prompt.technicalName + "' asks for location '" + locationName
                                   + "' which does not exist. Press F10 in game to list valid names.");
                continue;
            }

            // Staging is not hung off quest activation: a prompt's quest may only activate as the
            // player picks it, which is already too late - the game reads the locator when the
            // conversation starts. Registering it early is harmless, so it is retried from Tick()
            // as soon as the location's part of the map is loaded.
            pendingStaging[promptId] = locationName;
        }
    }

    /// <summary>
    /// Tells the game to hold this conversation somewhere. This is the same route the game's own
    /// tales use - a DialogueLocation registered against a dialogue id - so the player and every
    /// NPC speaker are moved, the shot is framed, and nobody is left mid-sentence in the road.
    /// </summary>
    private static bool StageDialogueAt(ArticyObject dialogue, string locationName)
    {
        ulong dialogueId = dialogue.id;
        string technicalName = dialogue.technicalName;

        if (stagedDialogues.Contains(dialogueId))
        {
            return true;
        }

        // Not an error - that part of the map simply is not streamed in yet. Tick() tries again.
        if (!TryFindMapLocationFor(locationName, out Transform where))
        {
            return false;
        }

        GameObject go = new GameObject("TaleLocation_" + technicalName);
        go.transform.SetParent(EnsureTaleBehaviourContainer());
        go.transform.SetPositionAndRotation(where.position, where.rotation);
        go.SetActive(false);

        DialogueLocation location = go.AddComponent<DialogueLocation>();
        // Leaving this false is what makes the move stick; the game returns the player afterwards
        // when it is set.
        location.m_ReturnToPreviousLocationOnCompleted = false;

        Singleton<DialogueManager>.Instance.AddLocator(dialogueId, location);
        stagedDialogues.Add(dialogueId);
        APILogger.LogInfo("Staged '" + technicalName + "' at '" + locationName + "' (" + where.position + ")");
        WarnIfTooManyToSeat(dialogue);
        return true;
    }

    /// <summary>
    /// How many NPCs the game's default blocking rig has somewhere to stand. Read once; the rig is a
    /// prefab on the DialogueManager and never changes.
    /// </summary>
    private static int npcSeats = -1;

    private static int NpcSeats()
    {
        if (npcSeats >= 0)
        {
            return npcSeats;
        }

        DialogueManager manager = Singleton<DialogueManager>.Instance;
        // A conversation we stage never carries a blocking rig of its own, so this is the one the
        // game will use: DecideWhatDialogueBlockingToUse falls through to it when the locator has no
        // DefaultBlocking, which ours never does.
        DialogueBlocking blocking = manager == null ? null : manager.m_DefaultBlocking;
        npcSeats = blocking == null || blocking.m_NPCs == null ? 0 : blocking.m_NPCs.Length;

        // Where those places actually are, relative to the middle of the conversation. An empty slot
        // is not skipped - GetNPCLocal hands back the identity matrix for it, which drops that
        // character on the middle of the scene - so a null here is as interesting as a distant one.
        if (blocking != null)
        {
            System.Text.StringBuilder layout = new System.Text.StringBuilder();
            layout.Append("Dialogue blocking rig '").Append(blocking.name).Append("': ")
                  .Append(npcSeats).Append(" NPC place(s). Player at ")
                  .Append(Local(blocking, blocking.m_Player));

            for (int i = 0; i < npcSeats; i++)
            {
                layout.Append(", NPC ").Append(i).Append(" at ").Append(Local(blocking, blocking.m_NPCs[i]));
            }

            APILogger.LogVerbose(layout.ToString());
        }

        return npcSeats;

        string Local(DialogueBlocking rig, Transform slot)
        {
            if (slot == null)
            {
                return "(empty - lands on the middle of the scene)";
            }

            Vector3 offset = rig.transform.InverseTransformPoint(slot.position);
            return offset.ToString("0.##") + " " + offset.magnitude.ToString("0.##") + "m out";
        }
    }

    /// <summary>
    /// A conversation with more NPCs than the rig has places to put them is the one failure here that
    /// looks like nothing at all: DialogueBlocking.GetNPCLocal returns the identity matrix for a slot
    /// that does not exist, so the extra character is warped onto the middle of the scene rather than
    /// to either side, and every camera shot then frames a spot they are not standing in.
    /// </summary>
    private static void WarnIfTooManyToSeat(ArticyObject dialogue)
    {
        if (!(dialogue is IObjectWithFeatureDialogueSpeakers withSpeakers))
        {
            return;
        }

        int npcs = 0;
        foreach (ArticyObject speaker in withSpeakers.GetFeatureDialogueSpeakers().Speakers)
        {
            if (speaker != null && speaker.id != Player)
            {
                npcs++;
            }
        }

        int seats = NpcSeats();
        if (npcs > seats)
        {
            APILogger.LogWarning("Tale '" + dialogue.technicalName + "' has " + npcs + " NPCs speaking in one "
                                 + "conversation, but the game only has somewhere to stand for " + seats
                                 + ". The rest are put in the middle of the scene, where no camera shot is "
                                 + "looking. Use <!--Standing:--> to choose who gets a place, or split the "
                                 + "conversation so fewer of them are in it at once.");
        }
    }

    private static readonly HashSet<ulong> stagedDialogues = new HashSet<ulong>();

    /// <summary>Conversation id -> location name, for conversations not yet staged.</summary>
    private static readonly Dictionary<ulong, string> pendingStaging = new Dictionary<ulong, string>();

    private static float nextStagingAttempt;

    /// <summary>
    /// Retries staging for any prompt whose location is not loaded yet. Called from the plugin's
    /// LateUpdate; cheap, and stops entirely once every prompt is staged.
    /// </summary>
    public static void Tick()
    {
        if (Time.unscaledTime < nextStagingAttempt)
        {
            return;
        }

        nextStagingAttempt = Time.unscaledTime + 2f;

        // Same story as staging: the RewardsManager is a scene object that does not exist when
        // tales load, so a tale's rewards go into the game's list as soon as it turns up.
        EnsureTaleRewardsRegistered();
        TickWalks();

        if (pendingStaging.Count == 0)
        {
            return;
        }

        List<ulong> staged = null;
        foreach (KeyValuePair<ulong, string> pair in pendingStaging)
        {
            ArticyObject prompt = GetArticyObject<ArticyObject>(pair.Key);
            if (prompt != null && StageDialogueAt(prompt, pair.Value))
            {
                (staged ?? (staged = new List<ulong>())).Add(pair.Key);
            }
        }

        if (staged != null)
        {
            foreach (ulong id in staged)
            {
                pendingStaging.Remove(id);
            }
        }
    }

    /// <summary>
    /// The world object for a location name, or null if that part of the map is not loaded.
    /// </summary>
    internal static bool TryFindMapLocationFor(string locationName, out Transform result)
    {
        result = null;
        if (!TryFindArticyLocation(locationName, out ArticyObject articyLocation))
        {
            return false;
        }

        MapLocationManager manager = Singleton<MapLocationManager>.Instance;
        if (manager == null || manager.ActiveMapLocations == null)
        {
            return false;
        }

        foreach (MapLocation mapLocation in manager.ActiveMapLocations)
        {
            if (mapLocation != null && mapLocation.Identifier != null
                && mapLocation.Identifier.IsMatch(articyLocation.id))
            {
                result = mapLocation.transform;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Registers the authoring hotkeys. Called once from the plugin's Awake.
    /// </summary>
    public static void RegisterLocationHotkeys()
    {
        Hotkeys.New(ModdingToolsPlugin.PLUGIN_GUID, "LogNearestLocations", "Log nearest tale locations",
            new List<KeyCode> { KeyCode.F9 }, LogNearestLocations);

        Hotkeys.New(ModdingToolsPlugin.PLUGIN_GUID, "LogAllLocations", "Log all tale locations",
            new List<KeyCode> { KeyCode.F10 }, LogAllArticyLocations);
    }
}
