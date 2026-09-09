using System.Collections.Generic;
using Articy.Unity;
using TOTS_ModdingTools;
using TotS;
using TotS.Character.NPCCharacter;
using TotS.Scenarios;
using UnityEngine;

public static partial class TaleManager
{
    /// <summary>
    /// One &lt;!--WalkTo:Name-&gt;Place--&gt; directive: who goes where, and which passage asked.
    /// </summary>
    public class TaleWalk
    {
        public ulong NodeID;
        public ulong NpcID;
        public string NpcName;
        public string LocationName;
        public string PassageName;
    }

    /// <summary>
    /// Node id -> the walk its quest brackets. The key is always a node that owns a quest - a Root,
    /// a SubQuest or a Prompt - because the walk starts when that quest activates and ends when it
    /// deactivates. Filled in by ArticyPackageLoader while building the package.
    /// </summary>
    public static Dictionary<ulong, TaleWalk> TaleWalks = new Dictionary<ulong, TaleWalk>();

    /// <summary>Walks whose quest is live and whose scenario is registered.</summary>
    private static readonly Dictionary<ulong, TaleWalkScenario> activeWalks =
        new Dictionary<ulong, TaleWalkScenario>();

    /// <summary>
    /// Walks whose quest is live but which could not start yet - the character is still in the pool,
    /// or that part of the map is not streamed in. Retried from Tick().
    /// </summary>
    private static readonly Dictionary<ulong, TaleWalk> pendingWalks = new Dictionary<ulong, TaleWalk>();

    /// <summary>
    /// Binds every &lt;!--WalkTo:--&gt; directive collected while loading tales to its quest. Called
    /// once, after the packages are registered with the database.
    /// </summary>
    public static void ApplyTaleWalks()
    {
        foreach (KeyValuePair<ulong, TaleWalk> pair in TaleWalks)
        {
            TaleWalk walk = pair.Value;
            ArticyObject node = GetArticyObject<ArticyObject>(pair.Key);
            if (node == null)
            {
                continue;
            }

            if (walk.NpcID == Player)
            {
                APILogger.LogError("Passage " + walk.PassageName + " asks the player to walk somewhere. "
                                   + "<!--WalkTo:--> moves a villager; name one of them instead.");
                continue;
            }

            if (!TryFindArticyLocation(walk.LocationName, out ArticyObject _))
            {
                APILogger.LogError("Passage " + walk.PassageName + " sends " + walk.NpcName + " to '"
                                   + walk.LocationName + "', which is not a place. Press F10 in game to "
                                   + "list valid names.");
                continue;
            }

            // Bracketed by the quest of the passage that carries the directive: the game raises
            // Activated as the tale reaches this step and Deactivated once it is done with it, so
            // the character walks over for exactly as long as the step is live.
            TaleWalk bound = walk;
            AddTaleBehaviour(node, () => BeginWalk(bound), () => EndWalk(bound));
        }
    }

    /// <summary>Wants the character at the spot. Retried from Tick() until it takes.</summary>
    private static void BeginWalk(TaleWalk walk)
    {
        if (activeWalks.ContainsKey(walk.NodeID))
        {
            return;
        }

        if (!StartWalk(walk))
        {
            pendingWalks[walk.NodeID] = walk;
        }
    }

    /// <summary>Hands the character back to whatever they would be doing otherwise.</summary>
    private static void EndWalk(TaleWalk walk)
    {
        pendingWalks.Remove(walk.NodeID);

        if (!activeWalks.TryGetValue(walk.NodeID, out TaleWalkScenario scenario))
        {
            return;
        }

        activeWalks.Remove(walk.NodeID);

        NPCManager npcManager = Singleton<NPCManager>.Instance;
        if (npcManager == null)
        {
            return;
        }

        npcManager.TryDeregisterScenario(walk.NpcID, scenario);
        APILogger.LogInfo("Tale walk over: " + walk.NpcName + " goes back to their day.");
    }

    /// <summary>
    /// Registers the scenario that walks the character over. Returns false when the world is not
    /// ready for it yet, which is not an error - Tick() tries again.
    /// </summary>
    private static bool StartWalk(TaleWalk walk)
    {
        NPCManager npcManager = Singleton<NPCManager>.Instance;
        if (npcManager == null)
        {
            return false;
        }

        if (!TryFindMapLocationFor(walk.LocationName, out Transform where))
        {
            return false;
        }

        // A scenario is only accepted on a layer the character's own LayerConfig lists, and that
        // config is a Unity asset a mod cannot add to. Borrowing the layer of whatever they are
        // doing right now sidesteps that: it passed the same test a moment ago. It also means an
        // NPC who has not woken up yet simply has no layer to lend, which is the readiness check.
        IScenario current = npcManager.GetActiveScenario(walk.NpcID);
        if (current == null || current.Layer == null)
        {
            return false;
        }

        TaleWalkScenario scenario = new TaleWalkScenario(
            "TaleWalk_" + walk.PassageName, current.Layer, new Location(where));

        if (!npcManager.TryRegisterScenario(walk.NpcID, scenario))
        {
            return false;
        }

        activeWalks[walk.NodeID] = scenario;
        APILogger.LogInfo("Tale walk: " + walk.NpcName + " is heading to '" + walk.LocationName + "'.");
        return true;
    }

    /// <summary>
    /// Retries any walk whose character or destination was not ready. Called from the same pump as
    /// dialogue staging; stops costing anything once every walk has started.
    /// </summary>
    private static void TickWalks()
    {
        if (pendingWalks.Count == 0)
        {
            return;
        }

        List<ulong> started = null;
        foreach (KeyValuePair<ulong, TaleWalk> pair in pendingWalks)
        {
            if (StartWalk(pair.Value))
            {
                (started ?? (started = new List<ulong>())).Add(pair.Key);
            }
        }

        if (started != null)
        {
            foreach (ulong id in started)
            {
                pendingWalks.Remove(id);
            }
        }
    }
}
