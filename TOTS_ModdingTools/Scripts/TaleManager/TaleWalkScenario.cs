using System.Collections.Generic;
using TOTS_ModdingTools;
using TotS.Activities;
using TotS.Character;
using TotS.Character.NPCCharacter;
using TotS.Scenarios;
using TotS.Utils;
using TotS.World;
using Object = UnityEngine.Object;

/// <summary>
/// Walks one NPC to one spot and keeps them there, for as long as a tale step is live.
///
/// Where an NPC stands is decided by the game's scenario pipeline: NPCScenarioEvaluator picks the
/// highest-valued IScenario registered against a character and calls Start on it, and that scenario
/// runs travel activities on the character's NPCActivityRunner. A daily schedule is simply the
/// lowest-valued participant in that contest, so outranking one needs no patch - just a scenario
/// worth more, registered through NPCManager.TryRegisterScenario.
/// </summary>
public class TaleWalkScenario : IScenario
{
    private readonly string debugName;
    private readonly LayerIdentifier layer;
    private readonly Location destination;
    private readonly IScenario.ScenarioCallbacks callbacks;

    private NPCActivityRunner runner;

    /// <param name="layer">
    /// Must be a layer the NPC's own LayerConfig already lists - NPCScenarioEvaluator rejects any
    /// scenario whose layer it does not recognise, so this is borrowed rather than invented.
    /// </param>
    public TaleWalkScenario(string debugName, LayerIdentifier layer, Location destination)
    {
        this.debugName = debugName;
        this.layer = layer;
        this.destination = destination;
        callbacks = new IScenario.ScenarioCallbacks(this);
    }

    public string DebugName => debugName;

    public LayerIdentifier Layer => layer;

    public Object Context => null;

    public bool IsActive { get; private set; }

    public string DisplayNameKey => debugName;

    /// <summary>
    /// Null on purpose. This is only what the map and lorebook claim about the character; a tale
    /// should not rewrite that for a detour lasting one conversation.
    /// </summary>
    public WorldSystemIdentifier DisplayLocation => null;

    /// <summary>An NPC sitting in the pool has no NavMeshAgent to walk with, so ask for them.</summary>
    public bool ShouldSpawnNPC()
    {
        return true;
    }

    public bool WillDespawnNPC()
    {
        return false;
    }

    /// <summary>
    /// Quest band: above the character's schedule, below dialogue (4000), shared meals and hiding.
    /// Staying under dialogue is what lets a &lt;!--Location:--&gt; on the same passage still stage the
    /// conversation once it starts.
    /// </summary>
    public int GetValue()
    {
        return ScenarioConstants.kMinQuestScenarioValue;
    }

    public void RegisterScenarioCallbackReceiver(IScenario.IScenarioCallbackReceiver receiver)
    {
        callbacks.RegisterCallbackReceiver(receiver);
    }

    public void DeregisterScenarioCallbackReceiver(IScenario.IScenarioCallbackReceiver receiver)
    {
        callbacks.DeregisterCallbackReceiver(receiver);
    }

    public void Start(NPCActivityRunner activityRunner)
    {
        IsActive = true;
        callbacks.DoScenarioStarted();

        if (activityRunner == null)
        {
            return;
        }

        runner = activityRunner;

        IPathfindingCharacterMovement movement = activityRunner.NPC?.NPCHub?.NPCMovement;
        if (movement == null)
        {
            APILogger.LogError("Tale walk '" + debugName + "' has no one to move: the character has no NPCMovement.");
            return;
        }

        // Walk, but do not let the player's absence strand them: the two timeouts are the game's own
        // answer to a character pathing across the map with nobody watching. -1 leaves their normal
        // speed alone.
        List<ICharacterActivity> activities = new List<ICharacterActivity>
        {
            new TravelToLocationActivity(destination, movement, MoveToLocation.TravelMode.Walk,
                -1f, 5f, 60f)
        };

        activityRunner.Run(activities, RetrieveOrder.Sequential,
            () => APILogger.LogInfo("Tale walk '" + debugName + "' arrived."),
            null, null, ActivityRunner.FailBehaviour.Reset);
    }

    public void Update()
    {
        callbacks.DoScenarioUpdated();
    }

    public void Cancel()
    {
        runner?.Cancel();
        runner = null;
        IsActive = false;
        callbacks.DoScenarioCancelled();
    }

    public void AddDebugClient(IScenario.IDebugClient client)
    {
        callbacks.AddDebugClient(client);
    }

    public void RemoveDebugClient(IScenario.IDebugClient client)
    {
        callbacks.RemoveDebugClient(client);
    }
}
