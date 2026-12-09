using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Articy.Tots;
using Articy.Tots.Features;
using Articy.Unity;
using Articy.Unity.Interfaces;
using HarmonyLib;
using TOTS_ModdingTools;
using TotS;
using TotS.Character.NPCCharacter;
using TotS.Quests;
using TotS.Speech;
using UnityEngine;

public static partial class TaleManager
{
    // Quest/dialogue tracing patches (quest pump queue, input pins, quest completion, response
    // branches, every dialogue line) used to live here. They logged on every quest pump and every
    // line of every conversation - tens of thousands of lines a session on Verbose - so they were
    // removed. Bring one back temporarily when debugging the flow rather than shipping it.

    [HarmonyPatch(typeof(DialoguePlayer), nameof(DialoguePlayer.OnFlowPlayerPaused))]
    [HarmonyPrefix]
    public static void DialoguePlayer_OnFlowPlayerPaused(DialoguePlayer __instance, IFlowObject aObject)
    {
        // A tale's Reward node hands over items using the game's own ceremony, which reads what to
        // give out of the Reward.* globals. This method is where the game decides it has landed on
        // a reward node, so setting them from a prefix is early enough - and late enough that the
        // giver is on stage. Being here also means a reward is only ever prepared when the flow
        // genuinely reaches it, so a branch the player never takes gives nothing.
        if (aObject is ArticyObject articyObject && TaleManager.IsTaleReward(articyObject.id))
        {
            try
            {
                TaleManager.PrepareTaleReward(articyObject.id);
            }
            catch (Exception e)
            {
                APILogger.LogError("Could not prepare the reward on '" + articyObject.technicalName + "': " + e);
            }
        }
    }

    [HarmonyPatch(typeof(DialoguePlayer), nameof(DialoguePlayer.PausedOnDialogueFragment))]
    [HarmonyPrefix]
    public static bool DialoguePlayer_PausedOnDialogueFragment(DialoguePlayer __instance, IFlowObject aObject)
    {
        ArticyObject articyObject = aObject as ArticyObject;

        IObjectWithText text = aObject as IObjectWithText;
        IObjectWithLocalizableText key = aObject as IObjectWithLocalizableText;
        ArticyObject speaker = (ArticyObject)null;
        if (aObject is IObjectWithSpeaker objectWithSpeaker)
        {
            speaker = objectWithSpeaker.Speaker;
            if ((long)speaker.Id == (long)__instance.m_Manager.PlayerArticyRef.id)
            {
                Singleton<PlayerManager>.Instance.ActivePlayer.PlayerHub.PlayerLookable.SetDialoguePriority();
            }
            else
            {
                NPCHub npc = Singleton<NPCManager>.Instance.GetNPC(speaker.Id);
                if ((UnityEngine.Object)npc != (UnityEngine.Object)null)
                {
                    npc.NPCLookable.SetDialoguePriority();
                }
            }
        }

        DialogueBlocking blocking = __instance.m_Handle.GetBlocking();
        CameraShot defaultCameraShot = __instance.m_Manager.DefaultCameraShot;
        
        IObjectWithFeatureCameraDirection withFeatureInParent1 =
            __instance.GetObjectWithFeatureInParent<IObjectWithFeatureCameraDirection>(articyObject);
        CameraShot cameraShot = (CameraShot)null;
        if (withFeatureInParent1 != null)
            cameraShot = withFeatureInParent1.GetFeatureCameraDirection().Shot as CameraShot;
        if ((UnityEngine.Object)cameraShot == (UnityEngine.Object)null)
            cameraShot = defaultCameraShot;
        bool autoSkip = aObject is IObjectWithFeatureNPCDialogueQuestPlaceholder;
        ArticyObject emote1 = (ArticyObject)null;
        bool exitEmoteLoop1 = false;
        ArticyObject emote2 = (ArticyObject)null;
        bool exitEmoteLoop2 = false;
        ArticyObject pose = (ArticyObject)null;
        IObjectWithFeatureDialogueEmote withFeatureInParent2 =
            __instance.GetObjectWithFeatureInParent<IObjectWithFeatureDialogueEmote>(articyObject);
        if (withFeatureInParent2 != null)
        {
            DialogueEmoteFeature featureDialogueEmote = withFeatureInParent2.GetFeatureDialogueEmote();
            emote1 = featureDialogueEmote.StartingEmote;
            exitEmoteLoop1 = featureDialogueEmote.ExitStartEmoteLoop;
            emote2 = featureDialogueEmote.EndingEmote;
            exitEmoteLoop2 = featureDialogueEmote.ExitEndEmoteLoop;
            pose = featureDialogueEmote.EmotePose;
        }

        List<DialoguePlayer.DialogueNode.ReactionEmoteData> reactionDataSet1 =
            new List<DialoguePlayer.DialogueNode.ReactionEmoteData>();
        List<DialoguePlayer.DialogueNode.ReactionEmoteData> reactionDataSet2 =
            new List<DialoguePlayer.DialogueNode.ReactionEmoteData>();
        IObjectWithFeatureDialogueReactions withFeatureInParent3 =
            __instance.GetObjectWithFeatureInParent<IObjectWithFeatureDialogueReactions>(articyObject);
        if (withFeatureInParent3 != null)
        {
            DialogueReactionsFeature dialogueReactions = withFeatureInParent3.GetFeatureDialogueReactions();
            if (dialogueReactions.DialogueStartReactionPairs != null &&
                dialogueReactions.DialogueStartReactionPairs.Count > 0)
            {
                for (int index = 0; index <= dialogueReactions.DialogueStartReactionPairs.Count - 2; index += 2)
                {
                    DialoguePlayer.DialogueNode.ReactionEmoteData reactionEmoteData =
                        new DialoguePlayer.DialogueNode.ReactionEmoteData();
                    reactionEmoteData.SetReactionData(dialogueReactions.DialogueStartReactionPairs[index],
                        dialogueReactions.DialogueStartReactionPairs[index + 1]);
                    reactionDataSet1.Add(reactionEmoteData);
                }
            }

            if (dialogueReactions.DialogueEndReactionPairs != null &&
                dialogueReactions.DialogueEndReactionPairs.Count > 0)
            {
                for (int index = 0; index <= dialogueReactions.DialogueEndReactionPairs.Count - 2; index += 2)
                {
                    DialoguePlayer.DialogueNode.ReactionEmoteData reactionEmoteData =
                        new DialoguePlayer.DialogueNode.ReactionEmoteData();
                    reactionEmoteData.SetReactionData(dialogueReactions.DialogueEndReactionPairs[index],
                        dialogueReactions.DialogueEndReactionPairs[index + 1]);
                    reactionDataSet2.Add(reactionEmoteData);
                }
            }
        }

        DialoguePlayer.DialogueNode.EmoteData startEmoteData = new DialoguePlayer.DialogueNode.EmoteData();
        DialoguePlayer.DialogueNode.EmoteData endEmoteData = new DialoguePlayer.DialogueNode.EmoteData();
        IObjectWithFeatureDialogueEmoteSpeakerAiming withFeatureInParent4 =
            __instance.GetObjectWithFeatureInParent<IObjectWithFeatureDialogueEmoteSpeakerAiming>(
                articyObject);
        if (withFeatureInParent4 != null)
        {
            DialogueEmoteSpeakerAimingFeature emoteSpeakerAiming =
                withFeatureInParent4.GetFeatureDialogueEmoteSpeakerAiming();
            startEmoteData.SetData(emote1, exitEmoteLoop1, emoteSpeakerAiming.StartingEyeAndHeadAimer,
                emoteSpeakerAiming.StartingGesturingAimer, emoteSpeakerAiming.StartingEyeAimingActive,
                emoteSpeakerAiming.StartingHeadAimingActive, emoteSpeakerAiming.StartingAwkwardEyeMovementActive,
                reactionDataSet1);
            endEmoteData.SetData(emote2, exitEmoteLoop2, emoteSpeakerAiming.EndingEyeAndHeadAimer,
                emoteSpeakerAiming.EndingGesturingAimer, emoteSpeakerAiming.EndingEyeAimingActive,
                emoteSpeakerAiming.EndingHeadAimingActive, emoteSpeakerAiming.EndingAwkwardEyeMovementActive,
                reactionDataSet2);
        }

        ArticyObject audioClip = (ArticyObject)null;
        IObjectWithFeatureDialogueAudio iDialogueAudioFeature = __instance.GetObjectWithFeatureInParent<IObjectWithFeatureDialogueAudio>(articyObject);
        if (iDialogueAudioFeature != null)
        {
            audioClip = iDialogueAudioFeature.GetFeatureDialogueAudio().AudioClipEntity;
            if (audioClip == null)
            {
                SystemLanguage language = TOTS_ModdingTools.Localization.LocalizationManager.CurrentLanguage;
                if (voiceLines.TryGetValue(language, articyObject.technicalName, out var audioClipWrapper)
                    || voiceLines.TryGetValue(SystemLanguage.English, articyObject.technicalName, out audioClipWrapper))
                {
                    audioClip = audioClipWrapper;
                    APILogger.LogVerbose("Playing modded voice line " + audioClipWrapper.name + " for " + articyObject.technicalName);
                }
            }
        }

        __instance.m_CurrentNode = (DialoguePlayer.Node)new DialoguePlayer.DialogueNode(__instance, speaker, text, key,
            startEmoteData, endEmoteData, pose, audioClip, cameraShot, blocking, autoSkip);

        return false;
    }

    /// <summary>
    /// Why a character in a staged conversation did not move to their place. The game decides that
    /// in TryTeleportNPCAsync, which is async and gives no account of itself: an NPC that is neither
    /// instantiated nor pooled fails IsNPCValid and is never warped at all, and one that is pooled
    /// skips the warp and is left to a scenario that may not run. Either way they stay where they
    /// were, which reads in game as a character standing a long way off. This logs the state those
    /// decisions are made from, just before they are made.
    /// </summary>
    [HarmonyPatch(typeof(DialogueManager.BaseDialogueHandle), "SwitchParticipantsIntoDialogueMode")]
    [HarmonyPostfix]
    public static void LogDialogueCastPlacement(DialogueManager.BaseDialogueHandle __instance)
    {
        // Runs for every conversation in the game, tale or not, so only on Verbose.
        if (APILogger.LogLevel < APILogger.APILogLevel.Verbose)
        {
            return;
        }

        try
        {
            const string NewCastLine = "\n  [";
            NPCManager npcManager = Singleton<NPCManager>.Instance;
            if (npcManager == null || __instance.m_CharacterIDs == null)
            {
                return;
            }

            Vector3 middle = __instance.m_BlockingLocation.Position;
            StringBuilder report = new StringBuilder("Conversation cast at " + middle.ToString("0.#") + ":");

            for (int i = 0; i < __instance.m_CharacterIDs.Count; i++)
            {
                ulong id = __instance.m_CharacterIDs[i];
                report.Append(NewCastLine).Append(i).Append("] ").Append(id);

                if (id == Player)
                {
                    report.Append(" player");
                    continue;
                }

                bool instantiated = npcManager.IsInstantiated(id);
                bool pooled = npcManager.IsInPool(id);
                report.Append(instantiated ? " instantiated" : " NOT instantiated")
                      .Append(pooled ? ", pooled" : ", not pooled");

                if (!instantiated && !pooled)
                {
                    report.Append(" -> fails IsNPCValid, will not be moved at all");
                }
                else if (pooled)
                {
                    report.Append(" -> warp skipped, left to a DialogueScenario");
                }

                NPCHub hub = npcManager.GetNPC(id);
                if (hub != null && hub.NPCMovement != null)
                {
                    Vector3 at = hub.NPCMovement.Transform.position;
                    report.Append(", standing ")
                          .Append(Vector3.Distance(at, middle).ToString("0.#"))
                          .Append("m from the conversation");
                }
            }

            APILogger.LogVerbose(report.ToString());
        }
        catch (Exception e)
        {
            APILogger.LogWarning("Could not report the conversation cast: " + e.Message);
        }
    }
}
