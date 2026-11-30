using System;
using System.CodeDom;
using System.Collections.Generic;
using Articy.Tots;
using Articy.Unity;
using Articy.Unity.Interfaces;
using TOTS_ModdingTools;
using UnityEngine;

public static class ArticyPackageLoader
{
    private static Dictionary<string, Type> articyTypeMapping = new Dictionary<string, Type>
    {
        { "Dialogue", typeof(NPCDialogue) },
        { "Root", typeof(QuestRoot) },
        { "MainSubQuest", typeof(MainSubQuest) },
        { "SubQuest", typeof(MainSubQuest) }, // alias for the natural spelling
        { "Prompt", typeof(QuestDialoguePrompt) },
        { "Exit", typeof(NPCDialogueGoodbye) },
        { "Reward", typeof(RewardSequence) }
    };

    private static ulong NextID = 69_000_000UL;

    private static Type GetTypeFromPassage(TweeFile.Passage passage)
    {
        string id = passage.ID; // Dialogue Orlo_something_something

        string typeName = "Dialogue"; // Default type
        if(id.IndexOf(" ", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            typeName = id.Substring(0, id.IndexOf(" ", StringComparison.OrdinalIgnoreCase));
        }

        if(articyTypeMapping.TryGetValue(typeName, out Type type))
        {
            return type;
        }

        string types = string.Join(", ", articyTypeMapping.Keys);

        throw new NotImplementedException("Articy type not implemented: " + typeName + ". Implement one of the following types: " + types);
    }

    /// <summary>
    /// True if reaching this passage ends the conversation the flow is in and begins a new one.
    /// That is every container (Root, SubQuest, Prompt), and also a line of dialogue that names its
    /// own <c>Location</c> - the game can only stage a conversation as it starts, so a line that
    /// moves the cast has to be the first line of a conversation of its own.
    /// </summary>
    private static bool StartsNewConversation(TweeFile.Passage passage)
    {
        if (GetNodeTypeRanking(GetTypeFromPassage(passage)) >= 1)
        {
            return true;
        }

        return !string.IsNullOrEmpty(GetLocationFromComments(passage.Comments));
    }

    private static ArticyObject GetContainer()
    {
        return TaleManager.GetArticyObject<ArticyObject>(72057602627862745UL); // Parent of Global_StartTales
    }

    public struct TransitionData
    {
        public ulong NodeTransitioningFrom;
        public TweeFile.Passage.MenuOption MenuOption;
    }

    public class QueuedPassage
    {
        public TweeFile.Passage Passage;
        public ArticyObject Parent;
        public TransitionData TransitionData;
    }

    public static ArticyPackage FromTweeFile(string filePath)
    {
        // Load all passages from the tween file
        TweeFile tweeFile = new TweeFile();
        tweeFile.Parse(filePath);

        List<ArticyObject> parents = new List<ArticyObject>();
        ArticyObject container = TaleManager.GetArticyObject<ArticyObject>(72057602627862745UL); // Parent of Global_StartTales
        parents.Add(container); // Push starting node so all tales start from somewhere

        List<ArticyObject> objects = new List<ArticyObject>();
        List<string> parsedPassages = new List<string>();
        // The nearest enclosing tale/step description, used for prompts that do not set their own.
        string currentTaskDescription = "";
        // The NPC whose conversation we are currently inside, used by a Reward to know who is
        // handing the items over.
        ulong currentConversationNPC = TaleManager.Player;
        // The scene containers built for located lines, so two branches arriving at the same scene
        // join it rather than each building their own.
        Dictionary<string, ArticyObject> sceneContainers = new Dictionary<string, ArticyObject>();
        // The passages from the root down to the one being built. A link back to one of them is a
        // loop, which would otherwise be built over and over until the game crashes.
        List<string> passagePath = new List<string>();

        // previousPassage is null for the root; TaleManager.LoadAllTales wires the root to
        // Global_StartTales' output pin after the package is built (mirrors AddTestDialogue).
        ParsePassage(tweeFile.StartingPassageRef, null, null, 0, false);
        ArticyObject ParsePassage(TweeFile.Passage passage, ArticyObject previousNode, TweeFile.Passage.MenuOption transitionMenuOption, int previousOutputPin, bool insideOwnScene)
        {
            ulong enclosingConversationNPC = currentConversationNPC;

            // A line that names its own Location becomes a conversation of its own, wrapped in a
            // QuestDialogueForced the game starts by itself. Everything downstream then belongs to
            // that conversation, staged where the author asked for.
            string sceneName = insideOwnScene ? "" : SceneContainerName(passage);
            if (sceneName.Length > 0)
            {
                if (sceneContainers.TryGetValue(sceneName, out ArticyObject builtScene))
                {
                    // Another branch already built this scene; join it rather than build a second.
                    ConnectToPrevious(previousNode, builtScene, previousOutputPin);
                    return builtScene;
                }

                ArticyObject locationContainer = CreateLocationContainer(passage, sceneName);
                objects.Add(locationContainer);
                sceneContainers[sceneName] = locationContainer;
                ArticyObject containerParent = FindEnclosingContainer(locationContainer);
                ConnectToPrevious(previousNode, locationContainer, previousOutputPin);
                parents.Add(locationContainer);

                // The passage itself is now the first line of that new conversation.
                ArticyObject firstLine = ParsePassage(passage, locationContainer, transitionMenuOption, 0, true);

                if (containerParent != null && !(locationContainer as IOutputPinsOwner).HasOutgoingConnections())
                {
                    (locationContainer as IOutputPinsOwner).GoToParentOutput(containerParent as IOutputPinsOwner);
                }

                parents.Remove(locationContainer);
                currentConversationNPC = enclosingConversationNPC;
                return firstLine;
            }

            // Each link builds its own copy of the passage it goes to, so a link back to a passage that
            // leads here would never end. Leave it out; the branch then ends here instead.
            if (passagePath.Contains(passage.ID))
            {
                string from = passagePath[passagePath.Count - 1];
                APILogger.LogError("Passage " + from + " links back to " + passage.ID + ", which leads to it. "
                                   + "Tales cannot loop back to an earlier passage, so this link is ignored.");
                return null;
            }

            passagePath.Add(passage.ID);

            // Some lines the game will only move past on a plain continue: the wording of the link
            // out of them has to be dropped or the conversation locks up. See MustBeFollowedByAPlainContinue.
            ArticyObject node = CreateObjectFromPassage(tweeFile.StoryTitle, passage,
                MustBeFollowedByAPlainContinue(previousNode) ? null : transitionMenuOption);
            objects.Add(node);
            parsedPassages.Add(passage.ID);

            // Bubble completion to the node's *actual* Articy parent, not simply the innermost open
            // container. The two can differ - GetArticyObjectParent picks by rank, so a node whose
            // rank matches the innermost container is parented further out - and when they disagree
            // the chain breaks: nothing ever completes, the quest sits in progress forever and its
            // prompt stops being offered. parents[0] is the top-level container, which owns no flow
            // pins, so a node parented there has nothing to bubble to.
            ArticyObject enclosingContainer = FindEnclosingContainer(node);

            bool typeContainsChildren = node.GetType() == typeof(QuestRoot)
                                       || node.GetType() == typeof(MainSubQuest)
                                       || node.GetType() == typeof(QuestDialoguePrompt)
                                       || node.GetType() == typeof(QuestDialogueForced);
            if (typeContainsChildren)
            {
                parents.Add(node);
            }

            ConnectToPrevious(previousNode, node, previousOutputPin);

            // A line the player speaks cannot fan out: every link out of it loses its wording, the
            // game keeps only the first of the blank responses it is left with, and the rest of the
            // branches quietly disappear. The choice has to be offered by whoever answers instead.
            if (MustBeFollowedByAPlainContinue(node) && !(node is RewardSequence) && passage.MenuOptions.Count > 1)
            {
                APILogger.LogError("Passage " + passage.ID + " is spoken by the player and has "
                                   + passage.MenuOptions.Count + " links out. The player cannot be given a "
                                   + "choice immediately after speaking - only the first link will be "
                                   + "followed. Let someone answer first, and put the choice on their line.");
            }

            for (int i = 0; i < passage.MenuOptions.Count; i++)
            {
                TweeFile.Passage.MenuOption menuOption = passage.MenuOptions[i];
                if (menuOption.NextPassageRef != null)
                {
                    // Only a Reward has more than one way out: option 0 leaves by its success pin,
                    // a second option by its fail pin.
                    int outputPin = (node is RewardSequence && i > 0) ? 1 : 0;
                    if (node is RewardSequence && i > 1)
                    {
                        APILogger.LogError("Passage " + passage.ID + " has " + passage.MenuOptions.Count
                                           + " links out. A Reward has room for two: the first is taken when the "
                                           + "hand-over works, the second when it does not. The rest are ignored.");
                        break;
                    }

                    ParsePassage(menuOption.NextPassageRef, node, menuOption, outputPin, false);
                }
                else
                {
                    APILogger.LogError("Menu option " + menuOption.Text + " in passage " + passage.ID + " has an id that connects to no other passage?");
                }
            }

            // Wire completion back up: a node that leads nowhere is the end of a branch, and a
            // container is done once its own children are. Without this the flow dead-ends, the
            // quest never completes and its prompt keeps being offered, so the same conversation
            // repeats forever.
            //
            // Only the first pin is considered. A conversation that hands off to another does so on
            // a pin of its own, and that branch has somewhere to go already; its first pin is still
            // the "and otherwise this tale is finished" route.
            if (enclosingContainer != null && !(node as IOutputPinsOwner).HasOutgoingConnections())
            {
                (node as IOutputPinsOwner).GoToParentOutput(enclosingContainer as IOutputPinsOwner);
            }

            // A Reward the author gave no fail path to leaves the same way whether the hand-over
            // worked or not; without this the flow would dead-end on a full backpack.
            if (node is RewardSequence)
            {
                MirrorFailPin(node);
            }

            parents.Remove(node);
            passagePath.RemoveAt(passagePath.Count - 1);
            currentConversationNPC = enclosingConversationNPC;
            return node;
        }

        ArticyPackage articyPackage = ScriptableObject.CreateInstance<ArticyPackage>();
        articyPackage.name = tweeFile.StoryTitle;
        // Include every created node (root is objects[0]) so registration sees the whole graph,
        // not just the root's direct children.
        articyPackage.mObjects = new List<ArticyObject>(objects);
        return articyPackage;

        /// <summary>
        /// True when the game will only move past this node on a plain continue, so the line after it
        /// must carry no menu text.
        ///
        /// Two nodes behave this way. A Reward: when the ceremony finishes, RewardSequenceNode
        /// .DoDefaultResponse only advances if the single response waiting for it has nothing written
        /// on it - with wording it treats it as a choice, waits for a click that can never come, and
        /// the conversation locks up with the player standing there.
        ///
        /// And a line the player speaks after picking it from a menu. DialoguePanel.InitDialogue does
        /// not give that line a dialogue box at all: with an NPC's box already on screen it builds the
        /// line as the "option you just picked" chip in the selected-response slot, and holds
        /// m_CanProceed false around it while WaitForPauseBeat runs. Offering a fresh menu on top of
        /// that is a shape the shipped game never uses - across Tales, RelationshipTales and
        /// Discoveries all 509 player lines with menu text are followed by a line with none - and the
        /// conversation stops responding, with nothing in the log. (Moments do it three times, but
        /// those are monologues, which take the other branch of InitDialogue.)
        /// </summary>
        bool MustBeFollowedByAPlainContinue(ArticyObject previous)
        {
            if (previous is RewardSequence)
            {
                return true;
            }

            return previous is NPCDialogue line
                   && line.mSpeaker != null && line.mSpeaker.objectRef == TaleManager.Player
                   && !string.IsNullOrEmpty(line.mLocaKey_MenuText);
        }

        /// <summary>
        /// The open container this node hangs under. parents[0] is the top-level game container,
        /// which owns no flow pins, so it is deliberately skipped.
        /// </summary>
        ArticyObject FindEnclosingContainer(ArticyObject node)
        {
            for (int i = parents.Count - 1; i >= 1; i--)
            {
                if (parents[i].id == node.parentId)
                {
                    return parents[i];
                }
            }

            return null;
        }

        /// <summary>
        /// Wires one node to the next. Which pins are used depends on what the two nodes are:
        /// stepping into a container submerges through its input pin, carrying on to a sibling goes
        /// through the output pin, and a line of dialogue pointing at a container ends the
        /// conversation it is in and starts that one.
        /// </summary>
        void ConnectToPrevious(ArticyObject previousNode, ArticyObject node, int outputPinIndex)
        {
            if (previousNode == null)
            {
                return;
            }

            int previousRank = GetNodeTypeRanking(previousNode.GetType());
            int nodeRank = GetNodeTypeRanking(node.GetType());

            // Entering a container (its first child) submerges through the *input* pin; carrying on
            // to a sibling continues through the *output* pin. Deciding on the previous node's rank
            // rather than this node's is what tells the two apart - a dialogue that is the first
            // child of a prompt has to be submerged into, not chained off the prompt's output.
            if (previousRank > nodeRank)
            {
                (previousNode as IInputPinsOwner).GoToChild(node as IInputPinsOwner);
                return;
            }

            // A line of dialogue pointing at a container: this conversation is over and that one
            // begins. The game only ever starts a conversation from a container's pin - a prompt is
            // offered, and a forced conversation plays, the moment the *container's* quest
            // activates - so the hand-off has to happen a level up. The line ends the conversation
            // it is in by leaving through its container's output pin, and that same pin starts the
            // next container. This is how the shipped game chains conversations.
            //
            // The hand-off gets a pin of its own rather than sharing the container's first one,
            // because a quest completes through the single pin the flow left by and only that pin's
            // connections are followed. That is what keeps it branch by branch: "another time"
            // leads nowhere, "I'd like that" opens the next conversation.
            if (previousRank == 0 && nodeRank >= 1)
            {
                ArticyObject openContainer = FindEnclosingContainer(previousNode);
                if (openContainer == null)
                {
                    APILogger.LogError("Cannot start '" + node.technicalName + "' from '" + previousNode.technicalName
                                       + "': that line is not inside a conversation.");
                    return;
                }

                int handOffPin = ArticyFactory.AddOutputPin(openContainer);
                if (handOffPin < 0)
                {
                    APILogger.LogError("Conversation '" + openContainer.technicalName + "' already leads to as many "
                                       + "other conversations as it can. '" + node.technicalName + "' will start "
                                       + "whenever any of the others do.");
                    handOffPin = 0;
                }

                (previousNode as IOutputPinsOwner).GoToParentOutput(openContainer as IOutputPinsOwner, outputPinIndex, handOffPin);
                (openContainer as IOutputPinsOwner).GoToNext(node as IInputPinsOwner, handOffPin);
                return;
            }

            (previousNode as IOutputPinsOwner).GoToNext(node as IInputPinsOwner, outputPinIndex);
        }

        // The name of the conversation a located line of dialogue starts, or "" when this passage
        // is not one - it is not a line, or it names no Location of its own.
        string SceneContainerName(TweeFile.Passage passage)
        {
            Type type = GetTypeFromPassage(passage);
            if (type != typeof(NPCDialogue) && type != typeof(NPCDialogueGoodbye))
            {
                return "";
            }

            if (string.IsNullOrEmpty(GetLocationFromComments(passage.Comments)))
            {
                return "";
            }

            return (tweeFile.StoryTitle + "_" + passage.ID + "_Scene").Replace(" ", "_");
        }

        // Builds the QuestDialogueForced that a located line of dialogue lives in. The line itself
        // is built separately, as this container's first child.
        ArticyObject CreateLocationContainer(TweeFile.Passage passage, string technicalName)
        {
            string locationName = GetLocationFromComments(passage.Comments);
            ArticyObject parent = GetArticyObjectParent(typeof(QuestDialogueForced));
            List<ulong> characters = CollectSpeakers(passage);
            if (!characters.Contains(TaleManager.Player))
            {
                characters.Add(TaleManager.Player);
            }

            QuestDialogueForced forced = ArticyFactory.CreateQuestDialogueForced(NextID++, parent, technicalName,
                characters, StandingOrder(passage, characters));

            // Where this conversation happens. Applied by TaleManager once the package is
            // registered, because the game resolves a location when the dialogue starts.
            TaleManager.DialogueLocations[forced.id] = locationName;

            foreach (ulong speaker in characters)
            {
                if (speaker != TaleManager.Player)
                {
                    currentConversationNPC = speaker;
                    break;
                }
            }

            return forced;
        }

        ArticyObject CreateObjectFromPassage(string guid, TweeFile.Passage passage, TweeFile.Passage.MenuOption transitionMenuOption)
        {
            Type typeFromString = GetTypeFromPassage(passage);
            ArticyObject parent = GetArticyObjectParent(typeFromString);
            // Spaces are invalid in a quest technical name (used below with IsQuestComplete), so collapse them.
            string technicalName = (guid + "_" + passage.ID).Replace(" ", "_");

            // A walk lasts exactly as long as a step of the tale, so it has to hang off something
            // that owns a quest. A line of dialogue does not, and a Reward is over the moment it
            // runs, so say so rather than dropping the directive silently.
            if (HasWalkToComment(passage.Comments)
                && typeFromString != typeof(QuestRoot)
                && typeFromString != typeof(MainSubQuest)
                && typeFromString != typeof(QuestDialoguePrompt))
            {
                APILogger.LogError("Passage " + passage.ID + " has a <!--WalkTo:--> on it, which does nothing "
                                   + "there. Move it to the Root, the SubQuest or the Prompt whose step the "
                                   + "walk belongs to.");
            }

            if (typeFromString == typeof(QuestRoot))
            {
                string displayName = GetTaskTrackingDisplayNameFromComments(passage.Comments);
                string description = GetTaskTrackingDescriptionFromComments(passage.Comments);
                if (!string.IsNullOrEmpty(description)) currentTaskDescription = description;
                QuestRoot root = ArticyFactory.CreateQuestRoot(NextID++, parent, technicalName, displayName, description, QuestType.PrimaryTale);
                RecordWalk(root, passage);
                return root;
            }
            else if (typeFromString == typeof(MainSubQuest))
            {
                string displayName = GetTaskTrackingDisplayNameFromComments(passage.Comments);
                string description = GetTaskTrackingDescriptionFromComments(passage.Comments);
                if (!string.IsNullOrEmpty(description)) currentTaskDescription = description;
                MainSubQuest subQuest = ArticyFactory.CreateMainSubQuest(NextID++, parent, technicalName, displayName, description, QuestType.PrimaryTale);
                RecordWalk(subQuest, passage);
                return subQuest;
            }
            else if (typeFromString == typeof(QuestDialoguePrompt))
            {
                // The option the player clicks is the text of the link out of the prompt - the
                // prompt passage itself says nothing.
                if (!string.IsNullOrEmpty(passage.Message))
                {
                    APILogger.LogWarning("Passage " + passage.ID + " has a line of text in it, which is ignored. "
                                         + "What the player clicks is the wording of the link out of the prompt.");
                }

                string menuText = "";
                if (passage.MenuOptions.Count == 0)
                {
                    APILogger.LogError("Passage " + passage.ID + " has no link out of it, so there is nothing for the "
                                       + "player to click and the conversation can never start.");
                }
                else
                {
                    menuText = passage.MenuOptions[0].Text;
                    if (passage.MenuOptions.Count > 1)
                    {
                        APILogger.LogWarning("Passage " + passage.ID + " has " + passage.MenuOptions.Count
                                             + " links out of it. A prompt is one option in the list, so the first "
                                             + "wording ('" + menuText + "') is the one the player sees.");
                    }
                }

                // Everyone who speaks anywhere in this conversation, not just the NPC it hangs off:
                // the game only brings along characters listed here, so a third speaker would
                // otherwise have lines but never appear. DialogueManager puts the player first and
                // de-duplicates, so order does not matter.
                List<ulong> characters = CollectSpeakers(passage);
                // Which NPC offers the prompt is no longer written on the prompt - it is whoever
                // speaks first in the conversation it opens.
                ulong triggerNPC = FirstNPC(characters);
                if (triggerNPC == TaleManager.Player)
                {
                    APILogger.LogWarning("Passage " + passage.ID + " has no NPC speaking in the conversation it opens, "
                                         + "so no one in the village will offer it. Give the first Dialogue a speaker.");
                }
                if (!characters.Contains(TaleManager.Player)) characters.Add(TaleManager.Player);
                currentConversationNPC = triggerNPC;
                // Gate each prompt on its *own* quest, not the tale's root. Gating on the root means
                // the first conversation to finish completes the root and silently withdraws every
                // other prompt in the tale, so a tale with two conversations only ever offers one.
                string condition = "Player.InQuestLockdown == false && !IsQuestComplete(\"" + technicalName + "\")";
                // A prompt can describe its own step; otherwise it inherits the tale's description,
                // which is what the player sees when they track it.
                string taskDescription = GetTaskTrackingDescriptionFromComments(passage.Comments);
                if (string.IsNullOrEmpty(taskDescription)) taskDescription = currentTaskDescription;

                QuestDialoguePrompt prompt = ArticyFactory.CreateQuestDialoguePrompt(NextID++, parent, technicalName, menuText, triggerNPC, characters, StandingOrder(passage, characters), condition, taskDescription);

                // Where this conversation happens. Applied by TaleManager once the package is
                // registered, because the game resolves a location when the dialogue starts.
                string locationName = GetLocationFromComments(passage.Comments);
                if (!string.IsNullOrEmpty(locationName))
                {
                    TaleManager.DialogueLocations[prompt.id] = locationName;
                }

                RecordWalk(prompt, passage);

                return prompt;
            }
            else if (typeFromString == typeof(RewardSequence))
            {
                // The ceremony is the game's own: the giver hands the items over with a gift-give
                // emote and the player takes them with a gift-receive one. A Reward says nothing
                // and frames nothing itself, so its text, emote and camera shot are all ignored.
                if (!string.IsNullOrEmpty(passage.Message))
                {
                    APILogger.LogInfo("Passage " + passage.ID + " has text in it, which is not spoken - a Reward is the "
                                      + "hand-over itself. Put anything you want said in a Dialogue either side of it.");
                }

                List<TaleManager.TaleRewardItem> items = GetItemsFromComments(passage.Comments);
                if (items.Count == 0)
                {
                    APILogger.LogError("Passage " + passage.ID + " gives nothing. Add at least one "
                                       + "<!--ItemID:Some_Item--> line, one per item.");
                }

                ulong giver = currentConversationNPC;
                string giverName = GetRewardGiverFromComments(passage.Comments);
                if (!string.IsNullOrEmpty(giverName))
                {
                    giver = GetSpeakerIDFromMessage(giverName + ":");
                }

                if (giver == TaleManager.Player)
                {
                    APILogger.LogError("Passage " + passage.ID + " has no one to hand the items over: nobody but the "
                                       + "player speaks in this conversation. Add <!--RewardGiver:Name--> to say who.");
                }

                RewardSequence rewardNode = ArticyFactory.CreateRewardSequence(NextID++, parent, technicalName,
                    TaleManager.Emote_GiftGive, TaleManager.Emote_GiftReceive);

                TaleManager.RegisterTaleReward(rewardNode.id, technicalName, items, giver);
                return rewardNode;
            }
            else if (typeFromString == typeof(NPCDialogue))
            {
                ulong speakerID = GetSpeakerIDFromMessage(passage.SpeakerID + ":");
                ulong emoteID = GetEmoteFromComments(passage.Comments);
                ulong cameraShotID = GetCameraShotComments(passage.Comments);

                return ArticyFactory.CreateNpcDialogue(NextID++,
                    parent,
                    technicalName,
                    passage.Message,
                    transitionMenuOption != null ? transitionMenuOption.Text : "",
                    speakerID,
                    emoteID,
                    cameraShotID);
            }
            else if (typeFromString == typeof(NPCDialogueGoodbye))
            {
                ulong speakerID = GetSpeakerIDFromMessage(passage.SpeakerID + ":");
                ulong emoteID = GetEmoteFromComments(passage.Comments);
                ulong cameraShotID = GetCameraShotComments(passage.Comments);

                return ArticyFactory.CreateNpcDialogueGoodbye(NextID++,
                    parent,
                    technicalName,
                    passage.Message,
                    transitionMenuOption != null ? transitionMenuOption.Text : "",
                    speakerID,
                    emoteID,
                    cameraShotID);
            }

            throw new NotImplementedException("Articy type not implemented: " + typeFromString + " for passage: " + passage.ID);
        }

        /// <summary>
        /// Every speaker reachable from a container without leaving its conversation. Stops at
        /// anything that starts a conversation of its own, so one prompt does not absorb another's
        /// cast - or a scene's.
        /// </summary>
        List<ulong> CollectSpeakers(TweeFile.Passage start)
        {
            List<ulong> speakers = new List<ulong>();
            HashSet<string> visited = new HashSet<string>();
            Walk(start, true);
            return speakers;

            void Walk(TweeFile.Passage p, bool isStart)
            {
                if (p == null || !visited.Add(p.ID))
                {
                    return;
                }

                if (!isStart && StartsNewConversation(p))
                {
                    return;
                }

                if (!string.IsNullOrEmpty(p.SpeakerID) && GetTypeFromPassage(p) != typeof(RewardSequence))
                {
                    ulong speaker = GetSpeakerIDFromMessage(p.SpeakerID + ":");
                    if (!speakers.Contains(speaker))
                    {
                        speakers.Add(speaker);
                    }
                }

                foreach (TweeFile.Passage.MenuOption option in p.MenuOptions)
                {
                    Walk(option.NextPassageRef, false);
                }
            }
        }

        /// <summary>
        /// The NPCs of this conversation in the order <c>&lt;!--Standing:--&gt;</c> asks for, ready
        /// for LocationOrderOverride. Empty when the passage says nothing, which leaves the game to
        /// seat everyone in speaking order.
        /// </summary>
        List<ulong> StandingOrder(TweeFile.Passage passage, List<ulong> characters)
        {
            List<ulong> order = new List<ulong>();

            foreach (string name in GetStandingFromComments(passage.Comments))
            {
                ulong speaker = GetSpeakerIDFromMessage(name + ":");

                // The player is always the first of the cast the game builds, so naming them here
                // does nothing. Worth saying, because an author will reasonably expect it to work.
                if (speaker == TaleManager.Player)
                {
                    APILogger.LogInfo("Passage " + passage.ID + " lists '" + name + "' in its Standing order. "
                                      + "The player always stands first and cannot be moved, so this is ignored.");
                    continue;
                }

                if (!characters.Contains(speaker))
                {
                    APILogger.LogWarning("Passage " + passage.ID + " lists '" + name + "' in its Standing order, "
                                         + "but they say nothing in this conversation. They will be brought along "
                                         + "and stand there in silence - remove them, or give them a line.");
                }

                if (!order.Contains(speaker))
                {
                    order.Add(speaker);
                }
            }

            return order;
        }

        ArticyObject GetArticyObjectParent(Type typeFromString)
        {
            ArticyObject parent = container;
            // Walk the stack from the innermost open node outwards, so a dialogue lands under its
            // prompt rather than under the (rank 99) top-level container, which always matched first.
            for (int i = parents.Count - 1; i >= 0; i--)
            {
                ArticyObject parentObject = parents[i];
                int parentObjectRanking = GetNodeTypeRanking(parentObject.GetType());
                int myRanking = GetNodeTypeRanking(typeFromString);

                if (myRanking < parentObjectRanking)
                {
                    parent = parentObject;
                    break;
                }
            }

            return parent;
        }
    }

    /// <summary>The first speaker who is not the player, or the player if nobody else speaks.</summary>
    private static ulong FirstNPC(List<ulong> speakers)
    {
        foreach (ulong speaker in speakers)
        {
            if (speaker != TaleManager.Player)
            {
                return speaker;
            }
        }

        return TaleManager.Player;
    }

    /// <summary>
    /// Copies a reward's success pin onto its fail pin, so a tale that does not spell out what
    /// happens when the player cannot take the items carries on regardless.
    /// </summary>
    private static void MirrorFailPin(ArticyObject rewardNode)
    {
        var pins = (rewardNode as IOutputPinsOwner).GetOutputPins();
        if (pins.Count < 2)
        {
            return;
        }

        OutputPin success = pins[0] as OutputPin;
        OutputPin fail = pins[1] as OutputPin;
        if (fail.Connections.Count > 0)
        {
            return;
        }

        List<OutgoingConnection> copies = new List<OutgoingConnection>();
        foreach (OutgoingConnection connection in success.Connections)
        {
            copies.Add(new OutgoingConnection()
            {
                mTargetPin = connection.mTargetPin,
                mTarget = new ArticyValueArticyObject() { objectRef = connection.mTarget.objectRef }
            });
        }

        foreach (OutgoingConnection copy in copies)
        {
            fail.Connections.Add(copy);
        }
    }

    private static int GetNodeTypeRanking(Type type)
    {
        if (type == typeof(NPCDialogue) || type == typeof(NPCDialogueGoodbye) || type == typeof(RewardSequence))
            return 0; // Base Node
        if (type == typeof(QuestDialoguePrompt) || type == typeof(QuestDialogueForced))
            return 1; // Leaf Node
        if (type == typeof(MainSubQuest))
            return 2; // Mid Node
        if (type == typeof(QuestRoot))
            return 3; // Top Node

        return 99;
    }

    public static string GetTaskTrackingDisplayNameFromComments(List<string> comments)
    {
        foreach (string comment in comments)
        {
            if (comment.Trim().StartsWith("TaskTrackingDisplayName:", StringComparison.OrdinalIgnoreCase))
            {
                return comment.Trim().Substring(24).Trim();
            }
        }

        return "";
    }

    public static string GetTaskTrackingDescriptionFromComments(List<string> comments)
    {
        foreach (string comment in comments)
        {
            if (comment.Trim().StartsWith("TaskTrackingDescription:", StringComparison.OrdinalIgnoreCase))
            {
                return comment.Trim().Substring(24).Trim();
            }
        }

        return "";
    }

    public static ulong GetSpeakerIDFromMessage(string message)
    {
        int indexOf = message.IndexOf(":", StringComparison.OrdinalIgnoreCase);

        string text = message;
        if (indexOf >= 0)
        {
            text = message.Substring(0, indexOf).Trim();
        }
        else
        {
            text = "$You";
        }
        text = text.Replace("$","").Replace(" ","").ToLower();

        switch (text)
        {
            case "player":
            case "me":
            case "you":
                return TaleManager.Player;
            case "orlo":
            case "orloproudfoot":
                return TaleManager.OrloProudfoot;
            case "gandalf":
                return TaleManager.Gandalf;
            case "buttercup":
            case "ladybuttercup":
                return TaleManager.LadyButtercup;
            case "delphi":
            case "delphy":
            case "delphinium":
            case "delphiniumbrandybuck":
                return TaleManager.DelphiniumBrandybuck;
            case "nora":
            case "noraburrows":
                return TaleManager.NoraBurrows;
            case "fosco":
            case "foscoburrows":
                return TaleManager.FoscoBurrows;
            case "marigold":
            case "marigoldpotts":
                return TaleManager.MarigoldPotts;
            case "noakes":
            case "oldnoakes":
                return TaleManager.OldNoakes;
            case "nefi":
                return TaleManager.Nefi;
            case "willow":
            case "willowtook":
                return TaleManager.WillowTook;
            case "hobson":
            case "hobsonhornblower":
                return TaleManager.HobsonHornblower;
            case "farmer":
            case "farmercotton":
                return TaleManager.FarmerCotton;
            case "daisy":
            case "daisytook":
                return TaleManager.DaisyTook;
            case "lily":
            case "lilycotton":
                return TaleManager.LilyCotton;
            case "tom":
            case "tomcotton":
            case "youngtomcotton":
                return TaleManager.YoungTomCotton;
            case "rosie":
            case "rosiecotton":
                return TaleManager.RosieCotton;
            case "sandyman":
                return TaleManager.Sandyman;
            case "assessor":
                return TaleManager.Assessor;
            case "ladle":
                return TaleManager.Ladle;

        }

        APILogger.LogWarning("Could not find speaker: '" + text + "'. Defaulting to Player.");
        return TaleManager.Player;
    }

    public static string GetLocationFromComments(List<string> comments)
    {
        foreach (string comment in comments)
        {
            if (comment.Trim().StartsWith("Location:", StringComparison.OrdinalIgnoreCase))
            {
                return comment.Trim().Substring(9).Trim();
            }
        }

        return "";
    }

    /// <summary>Whether a passage carries a WalkTo directive at all, however well written.</summary>
    public static bool HasWalkToComment(List<string> comments)
    {
        foreach (string comment in comments)
        {
            if (comment.Trim().StartsWith("WalkTo:", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Who walks where while a step of the tale is live -
    /// <c>&lt;!--WalkTo:Nora Burrows-&gt;Ruby's Pond--&gt;</c>. The arrow reads the way a Twine link
    /// does: the name on the left goes to the place on the right.
    /// </summary>
    public static bool GetWalkToFromComments(List<string> comments, out string npcName, out string locationName)
    {
        npcName = "";
        locationName = "";

        foreach (string comment in comments)
        {
            string text = comment.Trim();
            if (!text.StartsWith("WalkTo:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            text = text.Substring(7).Trim();
            int arrow = text.IndexOf("->", StringComparison.Ordinal);
            if (arrow < 0)
            {
                APILogger.LogError("<!--WalkTo:" + text + "--> does not say where to. Write it with an arrow, "
                                   + "as <!--WalkTo:Nora Burrows->Ruby's Pond-->.");
                return false;
            }

            npcName = text.Substring(0, arrow).Trim();
            locationName = text.Substring(arrow + 2).Trim();

            if (npcName.Length == 0 || locationName.Length == 0)
            {
                APILogger.LogError("<!--WalkTo:" + text + "--> is missing "
                                   + (npcName.Length == 0 ? "who walks" : "where they go") + ". Write it as "
                                   + "<!--WalkTo:Nora Burrows->Ruby's Pond-->.");
                return false;
            }

            return true;
        }

        return false;
    }

    /// <summary>
    /// Files a walk against the node whose quest brackets it, for TaleManager to bind once the
    /// package is registered.
    /// </summary>
    private static void RecordWalk(ArticyObject node, TweeFile.Passage passage)
    {
        if (node == null || !GetWalkToFromComments(passage.Comments, out string npcName, out string locationName))
        {
            return;
        }

        TaleManager.TaleWalks[node.id] = new TaleManager.TaleWalk
        {
            NodeID = node.id,
            NpcID = GetSpeakerIDFromMessage(npcName + ":"),
            NpcName = npcName,
            LocationName = locationName,
            PassageName = passage.ID
        };
    }

    /// <summary>
    /// The order the NPCs of a conversation stand in -
    /// <c>&lt;!--Standing:Nefi,Farmer Cotton--&gt;</c>. The game seats character i of its cast in
    /// blocking slot i-1, so the first name here gets the seat nearest the player. Names it does not
    /// mention keep their speaking order behind the ones it does.
    /// </summary>
    public static List<string> GetStandingFromComments(List<string> comments)
    {
        foreach (string comment in comments)
        {
            if (!comment.Trim().StartsWith("Standing:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            List<string> names = new List<string>();
            foreach (string name in comment.Trim().Substring(9).Split(','))
            {
                if (!string.IsNullOrEmpty(name.Trim()))
                {
                    names.Add(name.Trim());
                }
            }

            return names;
        }

        return new List<string>();
    }

    /// <summary>
    /// Who hands over a Reward, when the tale wants someone other than the NPC whose conversation
    /// it is - <c>&lt;!--RewardGiver:Nora--&gt;</c>.
    /// </summary>
    public static string GetRewardGiverFromComments(List<string> comments)
    {
        foreach (string comment in comments)
        {
            if (comment.Trim().StartsWith("RewardGiver:", StringComparison.OrdinalIgnoreCase))
            {
                return comment.Trim().Substring(12).Trim();
            }
        }

        return "";
    }

    /// <summary>
    /// The items a Reward hands over. Writing the same item twice gives two of it, which reads
    /// naturally for a couple of things; <c>&lt;!--ItemID:Ingredient_Milk:6--&gt;</c> is there for
    /// when it does not.
    /// </summary>
    public static List<TaleManager.TaleRewardItem> GetItemsFromComments(List<string> comments)
    {
        List<TaleManager.TaleRewardItem> items = new List<TaleManager.TaleRewardItem>();

        foreach (string comment in comments)
        {
            string trimmed = comment.Trim();
            if (!trimmed.StartsWith("ItemID:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string value = trimmed.Substring(7).Trim();
            int count = 1;
            int separator = value.LastIndexOf(':');
            if (separator > 0)
            {
                string countText = value.Substring(separator + 1).Trim();
                if (int.TryParse(countText, out int parsed) && parsed > 0)
                {
                    count = parsed;
                    value = value.Substring(0, separator).Trim();
                }
                else
                {
                    APILogger.LogError("Reward item '" + value + "' has something after the item name that is not a "
                                       + "number. Write <!--ItemID:Ingredient_Milk:2--> to give two.");
                    continue;
                }
            }

            if (string.IsNullOrEmpty(value))
            {
                continue;
            }

            // The same item twice means two of it.
            bool merged = false;
            for (int i = 0; i < items.Count; i++)
            {
                if (string.Equals(items[i].ItemName, value, StringComparison.OrdinalIgnoreCase))
                {
                    items[i] = new TaleManager.TaleRewardItem(items[i].ItemName, items[i].Count + count);
                    merged = true;
                    break;
                }
            }

            if (!merged)
            {
                items.Add(new TaleManager.TaleRewardItem(value, count));
            }
        }

        return items;
    }

    public static ulong GetEmoteFromComments(List<string> comments)
    {
        foreach (string comment in comments)
        {
            if (comment.Trim().StartsWith("Emote:", StringComparison.OrdinalIgnoreCase))
            {
                string emoteString = comment.Trim().Substring(6).Trim();
                if (!TaleManager.EmoteNameToID.TryGetValue(emoteString, out ulong id))
                {
                    string allEmotes = string.Join(", ", TaleManager.EmoteNameToID.Keys);
                    Debug.LogError($"Could not find emote: '{emoteString}' (available emotes: {allEmotes})");
                    return 0UL;
                }

                return id;
            }
        }

        return 0L;
    }

    public static ulong GetCameraShotComments(List<string> comments)
    {
        foreach (string comment in comments)
        {
            if (comment.Trim().StartsWith("CameraShot:", StringComparison.OrdinalIgnoreCase))
            {
                string cameraShotID = comment.Trim().Substring(11).Trim();
                if (!TaleManager.CameraShotNameToID.TryGetValue(cameraShotID, out ulong id))
                {
                    string allCameraShots = string.Join(", ", TaleManager.CameraShotNameToID.Keys);
                    Debug.LogError($"Could not find camera shot: '{cameraShotID}' (available camera shots: {allCameraShots})");
                    return 0UL;
                }

                return id;
            }
        }

        return 0L;
    }
}
