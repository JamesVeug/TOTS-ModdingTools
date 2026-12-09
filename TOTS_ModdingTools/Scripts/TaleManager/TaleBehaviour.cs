using System;
using System.Collections.Generic;
using Articy.Unity;
using TOTS_ModdingTools;
using TotS;
using TotS.Quests;
using UnityEngine;

/// <summary>
/// Runs a tale's effects at the moment one of its nodes becomes active, and undoes them when the
/// flow is done with it.
///
/// This is the game's own extension point: QuestBehaviour binds to any Articy node carrying a
/// QuestElement feature (every node a .twee file produces has one), registers itself as an
/// IQuestClient on enable, and calls DoActivated when that node's quest activates. Being
/// virtual, it needs no Harmony patch - a subclass is enough, and the effect runs inside
/// the quest flow rather than beside it.
/// </summary>
public class TaleBehaviour : QuestBehaviour
{
    /// <summary>Runs when this node's quest activates. May fire more than once across a session.</summary>
    public Action Activate;

    /// <summary>
    /// Runs when this node's quest deactivates, for effects that should not outlive the step that
    /// started them. Pairs with <see cref="Activate"/>, and like it may fire more than once.
    /// </summary>
    public Action Deactivate;

    /// <summary>The technical name of the node this is bound to, for logging.</summary>
    public string NodeName;

    // QuestBehaviour.OnEnable resolves its quest once and gives up if QuestManager has not built it
    // yet. Tales are loaded long before that happens - the quest objects for their nodes are
    // constructed as the flow first reaches them - so without this the behaviour registers against
    // nothing and never hears about activation.
    private float nextRetry;

    private void Update()
    {
        if (m_RegisteredClient || Time.unscaledTime < nextRetry)
        {
            return;
        }

        nextRetry = Time.unscaledTime + 1f;
        OnEnable();
        if (m_RegisteredClient)
        {
            APILogger.LogVerbose("Tale node bound: " + NodeName);
        }
    }

    public override void DoActivated()
    {
        base.DoActivated();

        APILogger.LogInfo("Tale node activated: " + NodeName);
        Run(Activate, "effect");
    }

    public override void DoDeactivated()
    {
        base.DoDeactivated();

        APILogger.LogVerbose("Tale node deactivated: " + NodeName);
        Run(Deactivate, "clean-up");
    }

    /// <summary>
    /// A tale's effect must never take the quest flow down with it: a throw here would propagate
    /// into the game's own client list and stop every other node hearing about the same quest.
    /// </summary>
    private void Run(Action action, string what)
    {
        try
        {
            action?.Invoke();
        }
        catch (Exception e)
        {
            APILogger.LogError("Tale " + what + " on '" + NodeName + "' failed: " + e);
        }
    }
}

public static partial class TaleManager
{
    /// <summary>
    /// Keeps every created behaviour alive for the session. Also stops a second call to
    /// LoadAllTales from binding the same node twice.
    /// </summary>
    private static readonly Dictionary<ulong, TaleBehaviour> taleBehaviours =
        new Dictionary<ulong, TaleBehaviour>();

    private static Transform taleBehaviourContainer;

    /// <summary>
    /// The hidden object every tale's runtime scenery hangs off, so none of it is destroyed on a
    /// scene change. Both the quest behaviours and the staging markers live under it, and either
    /// can be the first to need it.
    /// </summary>
    private static Transform EnsureTaleBehaviourContainer()
    {
        if (taleBehaviourContainer == null)
        {
            GameObject container = new GameObject("ModdingTools_TaleBehaviours");
            UnityEngine.Object.DontDestroyOnLoad(container);
            container.hideFlags = HideFlags.HideAndDontSave;
            taleBehaviourContainer = container.transform;
        }

        return taleBehaviourContainer;
    }

    /// <summary>
    /// Binds an action to a tale node, to run when the quest flow reaches it.
    /// </summary>
    /// <param name="node">Any node built from a .twee passage - it carries a QuestElement feature.</param>
    /// <param name="activate">Runs as the flow reaches the node.</param>
    /// <param name="deactivate">Runs as the flow leaves it, for effects that should not outlive the step.</param>
    public static TaleBehaviour AddTaleBehaviour(ArticyObject node, Action activate, Action deactivate = null)
    {
        if (node == null || activate == null)
        {
            return null;
        }

        if (taleBehaviours.TryGetValue(node.id, out TaleBehaviour existing))
        {
            existing.Activate = activate;
            existing.Deactivate = deactivate;
            return existing;
        }

        GameObject go = new GameObject("Tale_" + node.technicalName);
        go.transform.SetParent(EnsureTaleBehaviourContainer());
        // QuestBehaviour resolves its quest in OnEnable, so keep the object inactive until the
        // ref is set - otherwise it registers against nothing and never hears about activation.
        go.SetActive(false);

        TaleBehaviour behaviour = go.AddComponent<TaleBehaviour>();
        behaviour.NodeName = node.technicalName;
        behaviour.Activate = activate;
        behaviour.Deactivate = deactivate;
        // The explicit operator fills in id and instanceId and leaves referencingMode at
        // ReferenceBaseObject, which resolves through ArticyDatabase.GetObject(id).
        behaviour.m_QuestRef = (ArticyRef)node;

        go.SetActive(true);

        taleBehaviours[node.id] = behaviour;
        return behaviour;
    }
}
