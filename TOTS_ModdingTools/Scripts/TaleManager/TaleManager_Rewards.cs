using System;
using System.Collections.Generic;
using System.Linq;
using Articy.Tots;
using Articy.Unity;
using TOTS_ModdingTools;
using TotS;
using TotS.Cooking;
using TotS.Data;
using TotS.Items;
using UnityEngine;
using WW;

public static partial class TaleManager
{
    /// <summary>One line of a Reward passage: how many of which item.</summary>
    public struct TaleRewardItem
    {
        public readonly string ItemName;
        public readonly int Count;

        public TaleRewardItem(string itemName, int count)
        {
            ItemName = itemName;
            Count = count;
        }
    }

    /// <summary>
    /// What a <c>Reward</c> passage hands over, and who hands it over.
    ///
    /// The game has no "give the player an item" call - every hand-over goes through a key into its
    /// RewardsDatabase, and the ceremony reads that key back out of four Articy global variables as
    /// the flow reaches the node. So a tale's reward needs an entry adding to that database
    /// (<see cref="EnsureTaleRewardsRegistered"/>) and queueing just before the node is reached
    /// (<see cref="PrepareTaleReward"/>).
    /// </summary>
    private class TaleReward
    {
        public string RewardKey;
        public List<TaleRewardItem> Items;
        public ulong GiverNpcId;
        public bool Registered;
    }

    /// <summary>Reward node id -> what it gives. Filled in while a tale is being built.</summary>
    private static readonly Dictionary<ulong, TaleReward> taleRewards = new Dictionary<ulong, TaleReward>();

    /// <summary>
    /// Records a Reward node built from a .twee file. The database entry is not made here: the
    /// RewardsManager is a scene object that may not exist yet when tales load.
    /// </summary>
    public static void RegisterTaleReward(ulong nodeId, string technicalName, List<TaleRewardItem> items, ulong giverNpcId)
    {
        taleRewards[nodeId] = new TaleReward()
        {
            // Prefixed the way the game's own keys are, and unique per node because a technical
            // name already carries the story title and the passage name.
            RewardKey = "Reward_" + technicalName,
            Items = items,
            GiverNpcId = giverNpcId
        };
    }

    /// <summary>
    /// Adds an entry to the game's RewardsDatabase for every tale reward that does not have one
    /// yet. Cheap to call repeatedly - it does nothing once every reward is in - and safe to call
    /// before the RewardsManager exists, which is why it is retried from Tick().
    /// </summary>
    public static void EnsureTaleRewardsRegistered()
    {
        if (taleRewards.Count == 0 || !Singleton<RewardsManager>.Exists)
        {
            return;
        }

        RewardsDatabase database = Singleton<RewardsManager>.Instance.m_Database;
        if (database == null || database.Entries == null)
        {
            return;
        }

        List<RewardsDatabase.RewardsLevel> added = null;
        foreach (TaleReward reward in taleRewards.Values)
        {
            if (reward.Registered)
            {
                continue;
            }

            RewardsDatabase.RewardsLevel level = BuildRewardsLevel(reward);
            if (level == null)
            {
                // Already logged. Mark it done so the failure is reported once, not every Tick.
                reward.Registered = true;
                continue;
            }

            (added ?? (added = new List<RewardsDatabase.RewardsLevel>())).Add(level);
            reward.Registered = true;
            APILogger.LogInfo("Tale reward '" + reward.RewardKey + "' registered: "
                              + string.Join(", ", reward.Items.Select(a => a.Count + "x " + a.ItemName).ToArray()));
        }

        if (added != null)
        {
            database.Replace(database.Entries.Concat(added));
        }
    }

    /// <summary>
    /// Builds one database entry, or null if the tale asked for an item the game does not have.
    /// Several of RewardsLevel's own members read these fields without a null check, so the empty
    /// ones still have to be filled in.
    /// </summary>
    private static RewardsDatabase.RewardsLevel BuildRewardsLevel(TaleReward reward)
    {
        List<RewardsDatabase.ItemReward> itemRewards = new List<RewardsDatabase.ItemReward>();
        foreach (TaleRewardItem item in reward.Items)
        {
            if (!ItemTypeManager.TryGetItemType(item.ItemName, out ItemType itemType) || itemType == null)
            {
                APILogger.LogError("Tale reward '" + reward.RewardKey + "' asks for an item called '" + item.ItemName
                                   + "' which does not exist. Check the spelling against the item's name in its "
                                   + "*_itemType.json.");
                return null;
            }

            // Where the item ends up is read off the item itself; one without a StorageAspect
            // throws mid-ceremony, with the conversation already under way.
            if (itemType.GetAspect<StorageAspect>() == null)
            {
                APILogger.LogError("Tale reward '" + reward.RewardKey + "' asks for '" + item.ItemName
                                   + "', which has no StorageAspect, so the game has nowhere to put it.");
                return null;
            }

            itemRewards.Add(new RewardsDatabase.ItemReward(
                new VariationConfig(itemType, QualityAspect.DefaultQuality, FlavourProfile.FlavourType.None),
                item.Count));
        }

        if (itemRewards.Count == 0)
        {
            return null;
        }

        RewardsDatabase.RewardsLevel level = new RewardsDatabase.RewardsLevel();
        level.m_RewardID = reward.RewardKey;
        level.m_RewardItems = itemRewards.ToArray();
        level.m_ChoiceOfItem = false;
        // Not optional: HasLootTable and GivesClubReward read these without checking for null, so
        // an entry left bare throws the moment the game looks at it.
        level.m_LootTableIDs = new string[0];
        level.m_UnlockIDs = new string[0];
        level.m_ClubReward = new RewardsDatabase.ClubReward("", 0);
        return level;
    }

    /// <summary>
    /// Queues a tale's reward and points the Reward.* globals at it, so the ceremony the game is
    /// about to run finds something to hand over. Called from the DialoguePlayer patch the instant
    /// the flow pauses on the node, which is early enough - the game reads these variables inside
    /// the same call.
    /// </summary>
    public static void PrepareTaleReward(ulong nodeId)
    {
        if (!taleRewards.TryGetValue(nodeId, out TaleReward reward))
        {
            return;
        }

        EnsureTaleRewardsRegistered();

        if (!Singleton<RewardsManager>.Exists)
        {
            APILogger.LogError("Cannot hand over '" + reward.RewardKey + "': the game's RewardsManager is not loaded.");
            return;
        }

        if (Singleton<RewardsManager>.Instance.GetReward(reward.RewardKey) == null)
        {
            APILogger.LogError("Cannot hand over '" + reward.RewardKey + "': it never made it into the game's reward "
                               + "list. There should be an earlier error saying why.");
            return;
        }

        string relationshipKey = GetRelationshipTargetKey(reward.GiverNpcId);
        if (string.IsNullOrEmpty(relationshipKey))
        {
            APILogger.LogError("Cannot hand over '" + reward.RewardKey + "': could not work out who is giving it.");
            return;
        }

        Singleton<RewardsManager>.Instance.QueueReward(reward.RewardKey, relationshipKey,
            allowOverrideShowPrompt: true, showPrompt: true, out RewardsManager.UnclaimedReward unclaimed);
        if (unclaimed == null)
        {
            APILogger.LogError("Cannot hand over '" + reward.RewardKey + "': the game refused to queue it.");
            return;
        }

        // All three of key, target and copy index are matched exactly when the ceremony looks the
        // reward back up, so the copy index has to be the one the game just handed us rather than
        // an assumed zero - the same reward given twice is a second copy.
        if (ArticyScriptManager.Instance == null)
        {
            APILogger.LogError("Cannot hand over an item: the game script manager is not loaded.");
            return;
        }

        Articy.Tots.GlobalVariables.Reward globals = ArticyScriptManager.Instance.GlobalVariables.Reward;
        globals.RewardKey = reward.RewardKey;
        globals.RelationshipTargetKey = relationshipKey;
        globals.RewardCopyIndex = unclaimed.RewardInstanceIndex;
        globals.RewardItemQuantity = reward.Items.Count > 0 ? reward.Items[0].Count : 0;

        APILogger.LogInfo("Handing over '" + reward.RewardKey + "' from " + relationshipKey);
    }

    /// <summary>True if this node is a Reward built from a tale.</summary>
    public static bool IsTaleReward(ulong nodeId)
    {
        return taleRewards.ContainsKey(nodeId);
    }

    /// <summary>
    /// The relationship key the reward system knows an NPC by ("Orlo_Proudfoot"), which is not the
    /// Articy technical name ("NPC_Orlo") and not the id a tale writes.
    /// </summary>
    private static string GetRelationshipTargetKey(ulong npcId)
    {
        ArticyObject npc = ArticyDatabase.GetObject(npcId);
        if (npc is IObjectWithFeatureRelationshipTarget target)
        {
            return target.GetFeatureRelationshipTarget().RelationshipTargetKey;
        }

        APILogger.LogError("Articy character " + npcId + " has no relationship target, so the game cannot record who "
                           + "gave the reward.");
        return "";
    }
}
