using System.Collections.Generic;
using System.Linq;
using Articy.Tots;
using Articy.Tots.Features;
using Articy.Tots.Templates;
using Articy.Unity;
using Articy.Unity.Interfaces;
using Cysharp.Threading.Tasks;
using UnityEngine;

public static class ArticyFactory
{
    /// <summary>
    /// A connection names its destination by (target object, target pin id), and the flow player looks
    /// through the target's *input* pins first, only falling back to its output pins if no input pin
    /// matched. So a node whose input and output pin share an id swallows every connection aimed at its
    /// output pin into its input pin instead — replaying its whole branch forever. Deriving both ids
    /// from the owner keeps them distinct, stable across loads, and clear of the game's own id range.
    /// </summary>
    public static ulong InputPinId(ulong ownerId)
    {
        return ownerId * 10UL + 1UL;
    }

    public static ulong OutputPinId(ulong ownerId)
    {
        return ownerId * 10UL + 2UL;
    }

    /// <summary>
    /// A second output pin, for the one node that needs two: a <see cref="RewardSequence"/> leaves
    /// through pin 0 when the hand-over succeeded and pin 1 when it did not. Derived from the owner
    /// like the other two, so it stays distinct and clear of the game's own id range.
    /// </summary>
    public static ulong OutputPinId2(ulong ownerId)
    {
        return ownerId * 10UL + 3UL;
    }

    public static QuestRoot CreateQuestRoot(ulong id, ArticyObject parentNode, string technicalName, string trackingName, string trackingDescription, QuestType questType)
    {
        QuestRoot rootNode = ScriptableObject.CreateInstance<QuestRoot>();
        rootNode.id = id;
        rootNode.parentId = parentNode.id;
        rootNode.technicalName = technicalName;
        rootNode.mAttachments = new ArticyValueArticyModelList();
        rootNode.mAttachments.listIds = [];
        rootNode.mAttachments.list = new List<ArticyObject>();
        rootNode.childrenIds = new List<ulong>();
        rootNode.children = new List<ArticyObject>();
        rootNode.mInputPins = new ArticyValueListInputPin();
        rootNode.mInputPins.SetValue(new List<InputPin>()
        {
            new InputPin()
            {
                id = InputPinId(rootNode.id),
                mOwner = rootNode.id,
                mOwnerInstanceId = 0,
                mText = new ArticyValueArticyScriptCondition()
                {
                    value = new ArticyScriptCondition()
                    {
                        // ownerId = testObject.id,
                        // handlerId = 1,
                        mRawScript = ""
                    }
                },
                mConnections = new ArticyValueListOutgoingConnection()
                {
                    value = new List<OutgoingConnection>()
                }
            }
        });
        rootNode.mOutputPins = new ArticyValueListOutputPin();
        rootNode.mOutputPins.SetValue(new List<OutputPin>()
        {
            new OutputPin()
            {
                id = OutputPinId(rootNode.id),
                mOwner = rootNode.id,
                mOwnerInstanceId = 0,
                mText = new ArticyValueArticyScriptInstruction()
                {
                    value = new ArticyScriptInstruction()
                    {
                        // ownerId = testObject.id,
                        // handlerId = 1,
                        mRawScript = ""
                    }
                },
                mConnections = new ArticyValueListOutgoingConnection()
                {
                    value = new List<OutgoingConnection>()
                }
            }
        });
        // rootNode.mLocaKey_DisplayName = "A Test Tale";

        ArticyValueQuestRootTemplate template = new ArticyValueQuestRootTemplate();
        template.value = new QuestRootTemplate();
        rootNode.mTemplate = template;
        
        template.value.mQuestElement = new ArticyValueQuestElementFeature();
        template.value.QuestElement = new QuestElementFeature();
        template.value.QuestElement.mOwnerId = rootNode.id;
        // template.value.QuestElement.OwnerInstanceId = 1;

        template.value.mTaskTrackerRoot = new ArticyValueTaskTrackerRootFeature();
        template.value.TaskTrackerRoot = new TaskTrackerRootFeature();
        template.value.TaskTrackerRoot.mOwnerId = rootNode.id;
        template.value.TaskTrackerRoot.mLocaKey_TaskTrackerDisplayName = trackingName;
        template.value.TaskTrackerRoot.mLocaKey_TaskTrackerDescription = trackingDescription;
        template.value.TaskTrackerRoot.mQuestType = questType;
        // template.value.TaskTrackerRoot.OwnerInstanceId = 1;
        
        
        parentNode.childrenIds.Add(rootNode.id);
        parentNode.children.Add(rootNode);
        return rootNode;
    }

    public static MainSubQuest CreateMainSubQuest(ulong id, ArticyObject parentNode, string technicalName, string trackingName, string trackingDescription, QuestType questType)
    {
        MainSubQuest rootNode = ScriptableObject.CreateInstance<MainSubQuest>();
        rootNode.id = id;
        rootNode.parentId = parentNode.id;
        rootNode.technicalName = technicalName;
        rootNode.mAttachments = new ArticyValueArticyModelList();
        rootNode.mAttachments.listIds = [];
        rootNode.mAttachments.list = new List<ArticyObject>();
        rootNode.childrenIds = new List<ulong>();
        rootNode.children = new List<ArticyObject>();
        rootNode.mInputPins = new ArticyValueListInputPin();
        rootNode.mInputPins.SetValue(new List<InputPin>()
        {
            new InputPin()
            {
                id = InputPinId(rootNode.id),
                mOwner = rootNode.id,
                mOwnerInstanceId = 0,
                mText = new ArticyValueArticyScriptCondition()
                {
                    value = new ArticyScriptCondition()
                    {
                        // ownerId = testObject.id,
                        // handlerId = 1,
                        mRawScript = ""
                    }
                },
                mConnections = new ArticyValueListOutgoingConnection()
                {
                    value = new List<OutgoingConnection>()
                }
            }
        });
        rootNode.mOutputPins = new ArticyValueListOutputPin();
        rootNode.mOutputPins.SetValue(new List<OutputPin>()
        {
            new OutputPin()
            {
                id = OutputPinId(rootNode.id),
                mOwner = rootNode.id,
                mOwnerInstanceId = 0,
                mText = new ArticyValueArticyScriptInstruction()
                {
                    value = new ArticyScriptInstruction()
                    {
                        // ownerId = testObject.id,
                        // handlerId = 1,
                        mRawScript = ""
                    }
                },
                mConnections = new ArticyValueListOutgoingConnection()
                {
                    value = new List<OutgoingConnection>()
                }
            }
        });
        // rootNode.mLocaKey_DisplayName = "A Test Tale";

        ArticyValueMainSubQuestTemplate template = new ArticyValueMainSubQuestTemplate();
        template.value = new MainSubQuestTemplate();
        rootNode.mTemplate = template;
        
        template.value.mQuestElement = new ArticyValueQuestElementFeature();
        template.value.QuestElement = new QuestElementFeature();
        template.value.QuestElement.mOwnerId = rootNode.id;

        template.value.mSubQuest = new ArticyValueSubQuestFeature();
        template.value.SubQuest = new SubQuestFeature();
        template.value.SubQuest.mOwnerId = rootNode.id;

        template.value.mTaskTrackerRoot = new ArticyValueTaskTrackerRootFeature();
        template.value.TaskTrackerRoot = new TaskTrackerRootFeature();
        template.value.TaskTrackerRoot.mOwnerId = rootNode.id;
        template.value.TaskTrackerRoot.mLocaKey_TaskTrackerDisplayName = trackingName;
        template.value.TaskTrackerRoot.mLocaKey_TaskTrackerDescription = trackingDescription;
        template.value.TaskTrackerRoot.mQuestType = questType;

        template.value.mQuestStartBarks = new ArticyValueQuestStartBarksFeature();
        template.value.QuestStartBarks = new QuestStartBarksFeature();
        template.value.QuestStartBarks.mOwnerId = rootNode.id;
        template.value.QuestStartBarks.mQuestStepBarks = new ArticyValueArticyObject(){ objectRef = 0UL };
        template.value.QuestStartBarks.mNumberOfBarksToPlay = -1;

        template.value.mQuestSuccessBarks = new ArticyValueQuestSuccessBarksFeature();
        template.value.QuestSuccessBarks = new  QuestSuccessBarksFeature();
        template.value.QuestSuccessBarks.mOwnerId = rootNode.id;
        template.value.QuestSuccessBarks.mQuestSuccessBarks = new ArticyValueArticyObject(){ objectRef = 0UL };

        template.value.mNodeTransition = new ArticyValueNodeTransitionFeature();
        template.value.NodeTransition = new NodeTransitionFeature();
        template.value.NodeTransition.mOwnerId = rootNode.id;
        template.value.NodeTransition.OwnerInstanceId = 5;
        
        parentNode.childrenIds.Add(rootNode.id);
        parentNode.children.Add(rootNode);
        return rootNode;
    }

    public static NPCDialogue CreateNpcDialogue(ulong id, ArticyObject parentNode, string technicalName, string text, string choiceText, ulong speaker, ulong emote=0L, ulong cameraShot=0L)
    {
        NPCDialogue orlo = ScriptableObject.CreateInstance<NPCDialogue>();
        orlo.id = id;
        orlo.parentId = parentNode.id;
        orlo.technicalName = technicalName;
        orlo.childrenIds = new List<ulong>();
        orlo.children = new List<ArticyObject>();
        orlo.mSpeaker = new ArticyValueArticyObject()
        {
            objectRef = speaker 
        };
        orlo.mInputPins = new ArticyValueListInputPin();
        orlo.mInputPins.SetValue(new List<InputPin>()
        {
            new InputPin()
            {
                id = InputPinId(orlo.id),
                mOwner = orlo.id,
                mOwnerInstanceId = 0,
                mText = new ArticyValueArticyScriptCondition()
                {
                    value = new ArticyScriptCondition()
                    {
                        // ownerId = testObject.id,
                        // handlerId = 1,
                        mRawScript = ""
                    }
                },
                mConnections = new ArticyValueListOutgoingConnection()
                {
                    value = new List<OutgoingConnection>()
                }
            }
        });
        orlo.mOutputPins = new ArticyValueListOutputPin();
        orlo.mOutputPins.SetValue(new List<OutputPin>()
        {
            new OutputPin()
            {
                id = OutputPinId(orlo.id),
                mOwner = orlo.id,
                mOwnerInstanceId = 0,
                mText = new ArticyValueArticyScriptInstruction()
                {
                    value = new ArticyScriptInstruction()
                    {
                        // ownerId = testObject.id,
                        // handlerId = 1,
                        mRawScript = ""
                    }
                },
                mConnections = new ArticyValueListOutgoingConnection()
                {
                    value = new List<OutgoingConnection>()
                }
            }
        });
        orlo.mLocaKey_Text = text;
        // orlo.mLocaKey_StageDirections = "Question03";
        orlo.mLocaKey_MenuText = choiceText;
        
        orlo.mTemplate = new ArticyValueNPCDialogueTemplate();
        orlo.mTemplate.value = new NPCDialogueTemplate();
        
        orlo.mTemplate.value.mCameraDirection.value = new CameraDirectionFeature();
        orlo.mTemplate.value.CameraDirection.mOwnerId = orlo.id;
        // orlo.mTemplate.value.CameraDirection.OwnerInstanceId = 1;
        orlo.mTemplate.value.CameraDirection.mShot.objectRef = cameraShot;
        
        orlo.mTemplate.value.mDialogueEmote = new ArticyValueDialogueEmoteFeature();
        orlo.mTemplate.value.DialogueEmote = new DialogueEmoteFeature();
        orlo.mTemplate.value.DialogueEmote.mOwnerId = orlo.id;
        // orlo.mTemplate.value.DialogueEmote.OwnerInstanceId = 2;
        orlo.mTemplate.value.DialogueEmote.mStartingEmote = new ArticyValueArticyObject();
        orlo.mTemplate.value.DialogueEmote.mStartingEmote.objectRef = emote;
        orlo.mTemplate.value.DialogueEmote.mExitStartEmoteLoop = true;
        orlo.mTemplate.value.DialogueEmote.mEndingEmote = new ArticyValueArticyObject();
        orlo.mTemplate.value.DialogueEmote.mEndingEmote.objectRef = 0UL;
        orlo.mTemplate.value.DialogueEmote.mExitEndEmoteLoop = false;
        orlo.mTemplate.value.DialogueEmote.mEmotePose = new ArticyValueArticyObject();
        orlo.mTemplate.value.DialogueEmote.mEmotePose.objectRef = 0UL;
        
        orlo.mTemplate.value.mDialogueReactions = new ArticyValueDialogueReactionsFeature();
        orlo.mTemplate.value.DialogueReactions = new DialogueReactionsFeature();
        orlo.mTemplate.value.DialogueReactions.mOwnerId = orlo.id;
        // orlo.mTemplate.value.DialogueReactions.OwnerInstanceId = 3;
        orlo.mTemplate.value.DialogueReactions.mDialogueStartReactionPairs = new ArticyValueArticyModelList()
        {
            list = new List<ArticyObject>(),
            listIds = []
        };
        orlo.mTemplate.value.DialogueReactions.mDialogueEndReactionPairs = new ArticyValueArticyModelList()
        {
            list = new List<ArticyObject>(),
            listIds = []
        };

        orlo.mTemplate.value.mDialogueEmoteSpeakerAiming = new ArticyValueDialogueEmoteSpeakerAimingFeature();
        orlo.mTemplate.value.DialogueEmoteSpeakerAiming = new DialogueEmoteSpeakerAimingFeature();
        orlo.mTemplate.value.DialogueEmoteSpeakerAiming.mOwnerId = orlo.id;
        // orlo.mTemplate.value.DialogueEmoteSpeakerAiming.OwnerInstanceId = 4;

        orlo.mTemplate.value.mDialogueAudio = new ArticyValueDialogueAudioFeature();
        orlo.mTemplate.value.DialogueAudio = new DialogueAudioFeature();
        orlo.mTemplate.value.DialogueAudio.mOwnerId = orlo.id;
        // orlo.mTemplate.value.DialogueAudio.OwnerInstanceId = 5;
        orlo.mTemplate.value.DialogueAudio.mAudioClipEntity = new ArticyValueArticyObject();
        orlo.mTemplate.value.DialogueAudio.mAudioClipEntity.objectRef = 0UL;
        
        
        parentNode.childrenIds.Add(orlo.id);
        parentNode.children.Add(orlo);
        return orlo;
    }
    
    /// <summary>
    /// Creates an NPCDialogueGoodbye node — the terminal "Exit" node the game recognises as the end of a
    /// conversation. Structurally identical to <see cref="CreateNpcDialogue"/> plus the NPCDialogueGoodbye
    /// marker feature; it has no outgoing connections.
    /// </summary>
    public static NPCDialogueGoodbye CreateNpcDialogueGoodbye(ulong id, ArticyObject parentNode, string technicalName, string text, string choiceText, ulong speaker, ulong emote = 0L, ulong cameraShot = 0L)
    {
        NPCDialogueGoodbye bye = ScriptableObject.CreateInstance<NPCDialogueGoodbye>();
        bye.id = id;
        bye.parentId = parentNode.id;
        bye.technicalName = technicalName;
        bye.childrenIds = new List<ulong>();
        bye.children = new List<ArticyObject>();
        bye.mSpeaker = new ArticyValueArticyObject()
        {
            objectRef = speaker
        };
        bye.mInputPins = new ArticyValueListInputPin();
        bye.mInputPins.SetValue(new List<InputPin>()
        {
            new InputPin()
            {
                id = InputPinId(bye.id),
                mOwner = bye.id,
                mOwnerInstanceId = 0,
                mText = new ArticyValueArticyScriptCondition()
                {
                    value = new ArticyScriptCondition() { mRawScript = "" }
                },
                mConnections = new ArticyValueListOutgoingConnection()
                {
                    value = new List<OutgoingConnection>()
                }
            }
        });
        bye.mOutputPins = new ArticyValueListOutputPin();
        bye.mOutputPins.SetValue(new List<OutputPin>()
        {
            new OutputPin()
            {
                id = OutputPinId(bye.id),
                mOwner = bye.id,
                mOwnerInstanceId = 0,
                mText = new ArticyValueArticyScriptInstruction()
                {
                    value = new ArticyScriptInstruction() { mRawScript = "" }
                },
                mConnections = new ArticyValueListOutgoingConnection()
                {
                    value = new List<OutgoingConnection>()
                }
            }
        });
        bye.mLocaKey_Text = text;
        bye.mLocaKey_MenuText = choiceText;

        bye.mTemplate = new ArticyValueNPCDialogueGoodbyeTemplate();
        bye.mTemplate.value = new NPCDialogueGoodbyeTemplate();

        bye.mTemplate.value.mCameraDirection.value = new CameraDirectionFeature();
        bye.mTemplate.value.CameraDirection.mOwnerId = bye.id;
        bye.mTemplate.value.CameraDirection.mShot.objectRef = cameraShot;

        bye.mTemplate.value.mDialogueEmote = new ArticyValueDialogueEmoteFeature();
        bye.mTemplate.value.DialogueEmote = new DialogueEmoteFeature();
        bye.mTemplate.value.DialogueEmote.mOwnerId = bye.id;
        bye.mTemplate.value.DialogueEmote.mStartingEmote = new ArticyValueArticyObject() { objectRef = emote };
        bye.mTemplate.value.DialogueEmote.mExitStartEmoteLoop = true;
        bye.mTemplate.value.DialogueEmote.mEndingEmote = new ArticyValueArticyObject() { objectRef = 0UL };
        bye.mTemplate.value.DialogueEmote.mExitEndEmoteLoop = false;
        bye.mTemplate.value.DialogueEmote.mEmotePose = new ArticyValueArticyObject() { objectRef = 0UL };

        bye.mTemplate.value.mDialogueReactions = new ArticyValueDialogueReactionsFeature();
        bye.mTemplate.value.DialogueReactions = new DialogueReactionsFeature();
        bye.mTemplate.value.DialogueReactions.mOwnerId = bye.id;
        bye.mTemplate.value.DialogueReactions.mDialogueStartReactionPairs = new ArticyValueArticyModelList()
        {
            list = new List<ArticyObject>(),
            listIds = []
        };
        bye.mTemplate.value.DialogueReactions.mDialogueEndReactionPairs = new ArticyValueArticyModelList()
        {
            list = new List<ArticyObject>(),
            listIds = []
        };

        bye.mTemplate.value.mDialogueEmoteSpeakerAiming = new ArticyValueDialogueEmoteSpeakerAimingFeature();
        bye.mTemplate.value.DialogueEmoteSpeakerAiming = new DialogueEmoteSpeakerAimingFeature();
        bye.mTemplate.value.DialogueEmoteSpeakerAiming.mOwnerId = bye.id;

        bye.mTemplate.value.mDialogueAudio = new ArticyValueDialogueAudioFeature();
        bye.mTemplate.value.DialogueAudio = new DialogueAudioFeature();
        bye.mTemplate.value.DialogueAudio.mOwnerId = bye.id;
        bye.mTemplate.value.DialogueAudio.mAudioClipEntity = new ArticyValueArticyObject() { objectRef = 0UL };

        // The marker feature that makes this node a "goodbye"/end node.
        bye.mTemplate.value.mNPCDialogueGoodbye = new ArticyValueNPCDialogueGoodbyeFeature();
        bye.mTemplate.value.NPCDialogueGoodbye = new NPCDialogueGoodbyeFeature();
        bye.mTemplate.value.NPCDialogueGoodbye.mOwnerId = bye.id;
        bye.mTemplate.value.NPCDialogueGoodbye.mDummyValue = true;

        parentNode.childrenIds.Add(bye.id);
        parentNode.children.Add(bye);
        return bye;
    }

    public static QuestDialoguePrompt CreateQuestDialoguePrompt(ulong id, ArticyObject parentNode, string technicalName, string menuText, ulong triggerNPC, List<ulong> characters, List<ulong> standingOrder, string condition = "Player.InQuestLockdown == false", string taskDescription = "")
    {
        QuestDialoguePrompt rootNode = ScriptableObject.CreateInstance<QuestDialoguePrompt>();
        rootNode.id = id;
        rootNode.parentId = parentNode.id;
        rootNode.technicalName = technicalName;
        rootNode.mAttachments = new ArticyValueArticyModelList();
        rootNode.mAttachments.listIds = [];
        rootNode.mAttachments.list = new List<ArticyObject>();
        rootNode.childrenIds = new List<ulong>();
        rootNode.children = new List<ArticyObject>();
        rootNode.mInputPins = new ArticyValueListInputPin();
        rootNode.mInputPins.SetValue(new List<InputPin>()
        {
            new InputPin()
            {
                id = InputPinId(rootNode.id),
                mOwner = rootNode.id,
                mOwnerInstanceId = 0,
                mText = new ArticyValueArticyScriptCondition()
                {
                    value = new ArticyScriptCondition()
                    {
                        // ownerId = testObject.id,
                        // handlerId = 1,
                        mRawScript = ""
                    }
                },
                mConnections = new ArticyValueListOutgoingConnection()
                {
                    value = new List<OutgoingConnection>()
                }
            }
        });
        rootNode.mOutputPins = new ArticyValueListOutputPin();
        rootNode.mOutputPins.SetValue(new List<OutputPin>()
        {
            new OutputPin()
            {
                id = OutputPinId(rootNode.id),
                mOwner = rootNode.id,
                mOwnerInstanceId = 0,
                mText = new ArticyValueArticyScriptInstruction()
                {
                    value = new ArticyScriptInstruction()
                    {
                        // ownerId = testObject.id,
                        // handlerId = 1,
                        mRawScript = ""
                    }
                },
                mConnections = new ArticyValueListOutgoingConnection()
                {
                    value = new List<OutgoingConnection>()
                }
            }
        });
        // rootNode.mLocaKey_DisplayName = "A Test Tale";

        ArticyValueQuestDialoguePromptTemplate template = new ArticyValueQuestDialoguePromptTemplate();
        template.value = new QuestDialoguePromptTemplate();
        rootNode.mTemplate = template;
        
        template.value.mQuestElement = new ArticyValueQuestElementFeature();
        template.value.QuestElement = new QuestElementFeature();
        template.value.QuestElement.mOwnerId = rootNode.id;

        template.value.mDialogueSpeakers = new ArticyValueDialogueSpeakersFeature();
        template.value.DialogueSpeakers = new DialogueSpeakersFeature();
        template.value.DialogueSpeakers.mOwnerId = rootNode.id;
        // Who stands where. DialogueManager builds its cast as player, then this list, then the
        // speakers below, and warps character i to blocking slot i-1 - so this is the only say a
        // tale has in seating. 71 shipped containers use it; ours left it empty until now.
        template.value.DialogueSpeakers.mLocationOrderOverride = new ArticyValueArticyModelList()
        {
            listIds = standingOrder.ToArray(),
        };
        template.value.DialogueSpeakers.mSpeakers = new ArticyValueArticyModelList()
        {
            listIds = characters.ToArray(),
        };

        template.value.mQuestDialoguePrompt = new ArticyValueQuestDialoguePromptFeature();
        template.value.QuestDialoguePrompt = new QuestDialoguePromptFeature();
        template.value.QuestDialoguePrompt.mOwnerId = rootNode.id;
        template.value.QuestDialoguePrompt.mTriggerNPC = new ArticyValueArticyObject();
        template.value.QuestDialoguePrompt.mTriggerNPC.objectRef = triggerNPC;
        template.value.QuestDialoguePrompt.mLocaKey_MenuText = menuText;
        template.value.QuestDialoguePrompt.mIsNag = false;
        template.value.QuestDialoguePrompt.mCondition = new ArticyValueArticyScriptCondition()
        {
            value = new ArticyScriptCondition()
            {
                RawScript = condition
            }
        };
        
        template.value.mTaskTrackerStep = new ArticyValueTaskTrackerStepFeature();
        template.value.TaskTrackerStep = new TaskTrackerStepFeature();
        template.value.TaskTrackerStep.mOwnerId = rootNode.id;
        // This, not the quest root's description, is what the player reads when they track the
        // tale - so an empty one shows a placeholder in the tracker.
        template.value.TaskTrackerStep.mLocaKey_TaskTrackerDescription =
            string.IsNullOrEmpty(taskDescription) ? "No task tracker description set." : taskDescription;
        template.value.TaskTrackerStep.mTaskTrackerCharacters = new ArticyValueArticyModelList()
        {
            listIds = characters.Where(a=>a != TaleManager.Player).ToArray()
        };
        template.value.TaskTrackerStep.mTaskTrackerLocations = new ArticyValueArticyModelList()
        {
            list = new List<ArticyObject>()
            {
                
            }
        };

        template.value.mNodeTransition = new ArticyValueNodeTransitionFeature();
        template.value.NodeTransition = new NodeTransitionFeature();
        template.value.NodeTransition.mOwnerId = rootNode.id;
        // template.value.NodeTransition.OwnerInstanceId = 6;
        return rootNode;
    }

    /// <summary>
    /// Chains one node to the next: this node's output pin fires the other's input pin.
    /// <paramref name="outputPinIndex"/> is only ever non-zero for a <see cref="RewardSequence"/>,
    /// whose second pin is the "the player could not take it" branch.
    /// </summary>
    /// <summary>
    /// Creates a QuestDialogueForced - a conversation the game starts by itself the frame its quest
    /// activates, with no prompt for the player to pick. This is how a tale relocates part-way
    /// through: the conversation before it ends, its container's output pin fires this one's input
    /// pin, and the staging registered against *this* node's id moves the whole cast before the
    /// first line is spoken. The game chains conversations exactly this way - 22 shipped
    /// container-to-container edges do it, and the guided-tour tale strings ten of them together.
    ///
    /// The template carries five features and its OwnerId setter fans out to every one of them, so
    /// all five must exist before the id is assigned. Note what is *not* there: no TriggerNPC, no
    /// condition, and no TaskTrackerStep - a forced conversation cannot carry a tracker line of its
    /// own, so the enclosing Root/SubQuest description is what the player keeps reading.
    /// </summary>
    public static QuestDialogueForced CreateQuestDialogueForced(ulong id, ArticyObject parentNode, string technicalName, List<ulong> characters, List<ulong> standingOrder)
    {
        QuestDialogueForced forced = ScriptableObject.CreateInstance<QuestDialogueForced>();
        forced.id = id;
        forced.parentId = parentNode.id;
        forced.technicalName = technicalName;
        forced.mAttachments = new ArticyValueArticyModelList();
        forced.mAttachments.listIds = [];
        forced.mAttachments.list = new List<ArticyObject>();
        forced.childrenIds = new List<ulong>();
        forced.children = new List<ArticyObject>();
        forced.mInputPins = new ArticyValueListInputPin();
        forced.mInputPins.SetValue(new List<InputPin>()
        {
            new InputPin()
            {
                id = InputPinId(forced.id),
                mOwner = forced.id,
                mOwnerInstanceId = 0,
                mText = new ArticyValueArticyScriptCondition()
                {
                    value = new ArticyScriptCondition() { mRawScript = "" }
                },
                mConnections = new ArticyValueListOutgoingConnection()
                {
                    value = new List<OutgoingConnection>()
                }
            }
        });
        forced.mOutputPins = new ArticyValueListOutputPin();
        forced.mOutputPins.SetValue(new List<OutputPin>()
        {
            new OutputPin()
            {
                id = OutputPinId(forced.id),
                mOwner = forced.id,
                mOwnerInstanceId = 0,
                mText = new ArticyValueArticyScriptInstruction()
                {
                    value = new ArticyScriptInstruction() { mRawScript = "" }
                },
                mConnections = new ArticyValueListOutgoingConnection()
                {
                    value = new List<OutgoingConnection>()
                }
            }
        });

        ArticyValueQuestDialogueForcedTemplate template = new ArticyValueQuestDialogueForcedTemplate();
        template.value = new QuestDialogueForcedTemplate();
        forced.mTemplate = template;

        template.value.mQuestElement = new ArticyValueQuestElementFeature();
        template.value.QuestElement = new QuestElementFeature();
        template.value.QuestElement.mOwnerId = forced.id;

        // The marker QuestDialogueManager type-tests to tell a forced conversation from a prompt.
        // It holds nothing else - the whole feature is one dummy bool.
        template.value.mQuestDialogueForced = new ArticyValueQuestDialogueForcedFeature();
        template.value.QuestDialogueForced = new QuestDialogueForcedFeature();
        template.value.QuestDialogueForced.mOwnerId = forced.id;

        // Load-bearing for the move: the dialogue handle freezes this list as its cast and warps
        // exactly these characters to the staged spot.
        template.value.mDialogueSpeakers = new ArticyValueDialogueSpeakersFeature();
        template.value.DialogueSpeakers = new DialogueSpeakersFeature();
        template.value.DialogueSpeakers.mOwnerId = forced.id;
        // See CreateQuestDialoguePrompt: this is the seating order, player excluded.
        template.value.DialogueSpeakers.mLocationOrderOverride = new ArticyValueArticyModelList()
        {
            listIds = standingOrder.ToArray(),
        };
        template.value.DialogueSpeakers.mSpeakers = new ArticyValueArticyModelList()
        {
            listIds = characters.ToArray(),
        };

        // Left empty deliberately: the Articy-side Spot is populated on none of the 206 shipped
        // forced dialogues. Staging goes through DialogueManager.AddLocator instead.
        template.value.mDialogueLocation = new ArticyValueDialogueLocationFeature();
        template.value.DialogueLocation = new DialogueLocationFeature();
        template.value.DialogueLocation.mOwnerId = forced.id;
        template.value.DialogueLocation.mSpot = new ArticyValueArticyObject() { objectRef = 0UL };

        template.value.mNodeTransition = new ArticyValueNodeTransitionFeature();
        template.value.NodeTransition = new NodeTransitionFeature();
        template.value.NodeTransition.mOwnerId = forced.id;

        return forced;
    }

    /// <summary>
    /// Creates a RewardSequence - the game's own "the NPC hands you something" ceremony, as a flow
    /// fragment inside a conversation. The node before it advances into it with no choice shown to
    /// the player (the response the game builds for it has empty menu text), the giver plays a
    /// gift-give emote, the items land, the player plays a gift-receive emote, and the flow carries
    /// on.
    ///
    /// It needs two output pins: pin 0 is taken when the hand-over succeeded, pin 1 when it did not
    /// - a full backpack, say. Nothing happens at all unless a matching reward was queued and the
    /// Reward.* globals set first; see TaleManager_Rewards.
    /// </summary>
    public static RewardSequence CreateRewardSequence(ulong id, ArticyObject parentNode, string technicalName, ulong giverEmote, ulong receiverEmote)
    {
        RewardSequence reward = ScriptableObject.CreateInstance<RewardSequence>();
        reward.id = id;
        reward.parentId = parentNode.id;
        reward.technicalName = technicalName;
        reward.childrenIds = new List<ulong>();
        reward.children = new List<ArticyObject>();
        reward.mInputPins = new ArticyValueListInputPin();
        reward.mInputPins.SetValue(new List<InputPin>()
        {
            new InputPin()
            {
                id = InputPinId(reward.id),
                mOwner = reward.id,
                mOwnerInstanceId = 0,
                mText = new ArticyValueArticyScriptCondition()
                {
                    value = new ArticyScriptCondition() { mRawScript = "" }
                },
                mConnections = new ArticyValueListOutgoingConnection()
                {
                    value = new List<OutgoingConnection>()
                }
            }
        });
        reward.mOutputPins = new ArticyValueListOutputPin();
        reward.mOutputPins.SetValue(new List<OutputPin>()
        {
            // [0] the hand-over worked
            new OutputPin()
            {
                id = OutputPinId(reward.id),
                mOwner = reward.id,
                mOwnerInstanceId = 0,
                mText = new ArticyValueArticyScriptInstruction()
                {
                    value = new ArticyScriptInstruction() { mRawScript = "" }
                },
                mConnections = new ArticyValueListOutgoingConnection()
                {
                    value = new List<OutgoingConnection>()
                }
            },
            // [1] it did not
            new OutputPin()
            {
                id = OutputPinId2(reward.id),
                mOwner = reward.id,
                mOwnerInstanceId = 0,
                mText = new ArticyValueArticyScriptInstruction()
                {
                    value = new ArticyScriptInstruction() { mRawScript = "" }
                },
                mConnections = new ArticyValueListOutgoingConnection()
                {
                    value = new List<OutgoingConnection>()
                }
            }
        });

        ArticyValueRewardSequenceTemplate template = new ArticyValueRewardSequenceTemplate();
        template.value = new RewardSequenceTemplate();
        reward.mTemplate = template;

        template.value.mRewardSequence = new ArticyValueRewardSequenceFeature();
        template.value.RewardSequence = new RewardSequenceFeature();
        template.value.RewardSequence.mOwnerId = reward.id;
        template.value.RewardSequence.mRewardGiverEmote = new ArticyValueArticyObject() { objectRef = giverEmote };
        template.value.RewardSequence.mRewardReceiverEmote = new ArticyValueArticyObject() { objectRef = receiverEmote };
        // Only read when the reward offers a choice of item, which a tale's never does.
        template.value.RewardSequence.mItemStage = new ArticyValueArticyObject() { objectRef = 0UL };
        template.value.RewardSequence.mInventoryNameLocalisationKey = "";

        parentNode.childrenIds.Add(reward.id);
        parentNode.children.Add(reward);
        return reward;
    }

    public static void GoToNext(this IOutputPinsOwner dialogue, IInputPinsOwner other, int outputPinIndex = 0)
    {
        (dialogue.GetOutputPins()[outputPinIndex] as OutputPin).Connections.Add(new OutgoingConnection()
        {
            mTargetPin = (other.GetInputPins()[0] as InputPin).id,
            mTarget = new ArticyValueArticyObject()
            {
                objectRef = other.GetInputPins()[0].Owner,
            }
        });
    }

    /// <summary>True if this node's first output pin - the one a branch that simply ends uses -
    /// leads anywhere already.</summary>
    public static bool HasOutgoingConnections(this IOutputPinsOwner node)
    {
        return (node.GetOutputPins()[0] as OutputPin).Connections.Count > 0;
    }

    /// <summary>
    /// Adds an output pin to a container and returns its index, or -1 if it could not.
    ///
    /// This is what makes one conversation unlock another *branch by branch*. A quest completes
    /// through the one pin the flow left by, and only that pin's connections are followed - so
    /// giving each hand-off its own pin means saying "another time" leads nowhere while saying yes
    /// opens the next conversation, even though both end the same conversation.
    ///
    /// GetOutputPins() hands back a copy of the list, so the pin has to go into the node's own.
    /// </summary>
    public static int AddOutputPin(ArticyObject node)
    {
        List<OutputPin> pins = GetOutputPinList(node);
        // Pin ids are derived from the owner id (see OutputPinId), which leaves room for the base
        // output pin and seven more. A conversation with eight ways out is not a real tale.
        if (pins == null || pins.Count >= 8)
        {
            return -1;
        }

        OutputPin pin = new OutputPin()
        {
            id = OutputPinId(node.id) + (ulong)pins.Count,
            mOwner = node.id,
            mOwnerInstanceId = 0,
            mText = new ArticyValueArticyScriptInstruction()
            {
                value = new ArticyScriptInstruction() { mRawScript = "" }
            },
            mConnections = new ArticyValueListOutgoingConnection()
            {
                value = new List<OutgoingConnection>()
            }
        };

        List<OutputPin> updated = new List<OutputPin>(pins);
        updated.Add(pin);

        if (node is Articy.Tots.Dialogue dialogue)
        {
            dialogue.mOutputPins.SetValue(updated);
        }
        else if (node is FlowFragment fragment)
        {
            fragment.mOutputPins.SetValue(updated);
        }

        return updated.Count - 1;
    }

    private static List<OutputPin> GetOutputPinList(ArticyObject node)
    {
        if (node is Articy.Tots.Dialogue dialogue)
        {
            return dialogue.mOutputPins.GetValue();
        }

        if (node is FlowFragment fragment)
        {
            return fragment.mOutputPins.GetValue();
        }

        return null;
    }
    
    /// <summary>
    /// Connects <paramref name="child"/>'s output pin to <paramref name="parentContainer"/>'s output
    /// pin so completion "bubbles up" — reaching the end of a dialogue branch fires the enclosing
    /// quest's output pin, letting the quest complete instead of staying offered forever.
    /// </summary>
    public static void GoToParentOutput(this IOutputPinsOwner child, IOutputPinsOwner parentContainer, int outputPinIndex = 0, int parentOutputPinIndex = 0)
    {
        (child.GetOutputPins()[outputPinIndex] as OutputPin).Connections.Add(new OutgoingConnection()
        {
            mTargetPin = (parentContainer.GetOutputPins()[parentOutputPinIndex] as OutputPin).id,
            mTarget = new ArticyValueArticyObject()
            {
                objectRef = parentContainer.GetOutputPins()[parentOutputPinIndex].Owner,
            }
        });
    }

    public static void GoToChild(this IInputPinsOwner dialogue, IInputPinsOwner other)
    {
        (dialogue.GetInputPins()[0] as InputPin).Connections.Add(new OutgoingConnection()
        {
            mTargetPin = (other.GetInputPins()[0] as InputPin).id,
            mTarget = new ArticyValueArticyObject()
            {
                objectRef = other.GetInputPins()[0].Owner,
            }
        });
    }
}