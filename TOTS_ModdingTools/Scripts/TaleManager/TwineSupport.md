# Twine support: where we stand, and what to do next

Dev-facing companion to [`Docs/Tales/Twine.md`](../../Docs/Tales/Twine.md).

That document is a **pure Twine reference** and is deliberately kept free of anything TOTS-specific,
so it stays correct however this code changes. This document is the opinionated half: what the loader
actually supports today, where it diverges from the Twee 3 spec, and what's worth fixing first.

Everything below is checked against the code as of this writing. Line references will drift — treat
them as starting points, not gospel.

## The pipeline

```
*.twee  ──TweeFile.Parse()──►         TweeFile { StoryTitle, Passages[], PassageLookup }
        ──ArticyPackageLoader──►      ArticyPackage { mObjects[] }
        ──ArticyFactory.Create*()──►  QuestRoot / MainSubQuest / QuestDialoguePrompt /
                                      QuestDialogueForced / NPCDialogue / NPCDialogueGoodbye /
                                      RewardSequence
        ──TaleManager.LoadAllTales()► wired to Global_StartTales, registered in ArticyDatabase
```

`TweeFile.cs` is the whole front end — it's the only code that sees the file as text.

## Support matrix

| Twee / Twine syntax | Status | Where |
|---|---|---|
| `:: StoryTitle` block | Recognised **by position only** (chunk 0) | `TweeFile.cs:48` |
| `:: StoryData` block | Recognised by position (chunk 1); only `"start"` is read | `TweeFile.cs:53` |
| `{"position":…,"size":…}` metadata | Stripped and ignored, correctly | `TweeFile.cs:98` |
| `[[Target]]` | Supported | `TweeFile.cs:124` |
| `[[Text->Target]]` | Supported | `TweeFile.cs:116` |
| `[[Target<-Text]]` | **Mis-parsed** — see below | `TweeFile.cs:124` |
| `[[Text\|Target]]` | **Mis-parsed** — see below | `TweeFile.cs:124` |
| `<!--Key:Value-->` directives | Supported, whole-line only, 9 keys | `TweeFile.cs:138` |
| Passage tags `[tag1 tag2]` | **Not parsed** — left glued to the passage name | `TweeFile.cs:95-99` |
| `Speaker: line` | Supported (first prose line, split at first `:`); ignored on `Prompt` and `Reward` | `TweeFile.cs:145` |
| `$player` | Supported — the only variable | `TweeFile.cs:221` |
| Any macro (`(if:)`, `<<set>>`, …) | Not supported; passes through as spoken text | — |
| Setter links, `[img[…]]`, styling markup | Not supported | — |
| `StoryStylesheet` / `StoryScript` | Not supported; would throw on the type lookup | — |

## Divergences worth fixing

Roughly in the order I'd do them — earlier ones are cheap and prevent silent corruption.

### 1. `::` is not line-anchored

```csharp
string[] passages = allText.Split(new string[] { "::" }, StringSplitOptions.RemoveEmptyEntries);
```

`TweeFile.cs:41` splits on `::` **anywhere in the file**. The spec requires it at the start of a line.
A URL, an emoticon, or a scope operator anywhere in dialogue silently shatters the file into
fragments, and the resulting errors point at the wrong place entirely.

Cheap fix, no authoring change, removes a whole class of confusing bug reports. Split on a
line-anchored regex or walk the file line by line instead.

### 2. Two of the four link forms are mis-parsed, not rejected

`TweeFile.cs:116` recognises only `->`. Both `[[Target<-Text]]` and `[[Text|Target]]` fall through to
the `else` at `:124`, which sets `NextPassageID` to the **entire inner string**. The author gets
`Could not find passage for menu option`, naming a "passage" that is really their whole link.

Two things are wrong here and they're separable: the forms should be *supported* (they're standard,
and the Twine editor writes them), and until they are, they should produce an error that names the
actual problem. Supporting them is a handful of lines — split on the rightmost `->`, then the leftmost
`<-`, then `|`, per the reference doc's separator rules.

### 3. `StoryTitle` and `StoryData` are found by position

`TweeFile.cs:48` and `:53` hardcode chunk indices 0 and 1. Any reordering breaks parsing, and any
other special passage appearing early — a `StoryStylesheet`, say — shifts everything and reaches
`GetTypeFromPassage`, which throws `NotImplementedException` on the unknown type word.

This is worth understanding rather than just fixing, because it explains why it hasn't bitten yet:
Twine's own Twee export writes `StoryTitle` and `StoryData` first and then every other passage
**alphabetically**, so for a file that came straight out of the editor, chunks 0 and 1 really are those
two blocks. The assumption holds right up until someone hand-writes a file, or reorders one, or adds a
special passage — and then it fails in a way that points nowhere near the cause.

Match on the passage name instead. While there: `ifid` is required by the spec and we ignore it, which
is fine for loading but means we can't detect two mods shipping the same story.

### 4. Passage type should probably be a tag

The type keyword currently lives in the first word of the passage name (`:: Dialogue Hello_1`), so the
name carries two jobs at once. Twine's own home for this kind of classification is **tags** —
`:: Hello_1 [Dialogue]` — which would additionally get the type colour-striped on the story map for
free.

That's a breaking authoring change, so it isn't a small one. But tags aren't parsed at all right now
(`TweeFile.cs:95-99` only strips the `{...}` block, so a `[tag]` block stays welded to the passage ID
and quietly becomes part of the name), which means today an author who tags a passage in the Twine
editor gets a broken tale with no useful error. At minimum, parse and ignore tags so that stops
happening.

### 5. Conditions are not just unused — pin scripts do not run at all

Every pin is created with `mRawScript = ""`, and the only expression generated anywhere is the prompt
gate in `ArticyPackageLoader.cs`:

```csharp
string condition = "Player.InQuestLockdown == false && !IsQuestComplete(\"" + technicalName + "\")";
```

**That string has never been evaluated.** `ArticyScriptInstruction.CallScript` ignores `RawScript`
entirely and dispatches on a numeric `handlerId` into `ArticyDatabase.ScriptFragments`, a table
Articy code-generates at build time. `CallInstruction` is a no-op for an unknown id and
`CallCondition` **returns true**, so a hand-written script is decoration. (Shipped ids top out at
1135 for instructions, 1091 for conditions.)

That is worth knowing before designing anything on top of conditions. Two routes exist:

- Register a delegate in that dictionary under an id of our own (≥ 100000) and set `handlerId` on the
  pin. It is `public static`, and this is also what would make the existing prompt gate work.
- `DialogueManager.RegisterDialogueConditionsHandler(ulong dialogueId, IDialogueConditionsHandler)`,
  which is ANDed with the Articy condition and needs no script at all.

The design question the author-facing half raises still stands: Twine's own conditions are story-format
macros, and we have no story format — so `(if:)` and `<<if>>` would both be inventions on our part
rather than compatibility. A `<!--Condition:...-->` directive would fit the existing directive
convention and stay invisible to Twine, at the cost of not looking like Twine to someone who knows
Twine. Pick deliberately.

Note that sequencing between conversations no longer needs conditions: it is done with the flow (see
below), which is how the shipped game does it.

### 6. No visited-set in the graph walk

`parsedPassages` is populated at `ArticyPackageLoader.cs:96` and **never read**. `ParsePassage`
recurses into every menu option unguarded (`:138-148`), so:

- **Diamonds duplicate.** Two options targeting the same passage rebuild that passage and its entire
  subtree twice, and it compounds downward. Each copy gets a fresh `NextID` but the *same* technical
  name, which matters for voice-line lookup and for `IsQuestComplete`.
- **Cycles are fatal.** A passage linking back to an ancestor recurses until `StackOverflowException`,
  which the `catch` in `LoadAllTales` cannot catch — the process dies.

Worth untangling carefully rather than quickly: the duplication may be load-bearing, since each
incoming link supplies its own `mLocaKey_MenuText` from the transition it arrived on.

## How the graph is wired

Worth reading before changing `ConnectToPrevious`, because the pin choices are load-bearing and the
reasons are not obvious from the Articy API.

- **A prompt is offered because the flow reached it**, not because its condition passed.
  `QuestManager.PumpStartObject` starts the quest for any node with a `QuestElement` feature;
  `QuestDialogueManager.QuestActivated` then hands a `QuestDialoguePrompt` to
  `DialogueManager.StartQuestDialoguePrompt`, which puts the handle in `NPCInfo.AvailableQuests`. The
  condition can only suppress a prompt the flow has already activated, never add one.
- **A conversation hands off to another at container level.** A dialogue fragment's output pin cannot
  start a conversation; only a container's can. So a link from a line to a container wires the line to
  its *own* container's output pin and that pin to the target's input pin.
- **Each hand-off gets its own output pin** (`ArticyFactory.AddOutputPin`). `Quest.CompleteInternal`
  follows only the pins it is given, and `PickExitResponse` passes the single pin the branch left
  through — so one ending can unlock a follow-up while another leads nowhere. Pin 0 stays the "this
  branch just ends" route and is what bubbles completion to the parent.
- **No goodbye node is needed to end a conversation.** `AddResponses` turns any branch that leaves the
  container into an `ExitResponse` with `dialogueComplete: true`, whatever the last fragment was.
- **`QuestDialogueForced` is what a located line of dialogue becomes.** It auto-starts the frame its
  quest activates (`m_ForcedQueue` beats `m_Stack` in `GetBestDialogue()`), needs no trigger NPC and
  has no condition — and, unlike a prompt, no `TaskTrackerStep`, so a scene cannot carry a tracker
  line of its own.
- **The node after a `RewardSequence` must have empty menu text.** `RewardSequenceNode.DoDefaultResponse`
  responds only when exactly one response is waiting *and* `IsEffectivelyEmpty(MenuText)`; with any
  wording on it the ceremony finishes, the items land and the conversation locks up for good. So the
  loader drops the wording of the link out of a `Reward`. This cost a hard lock once — leave it alone.
- **The node after a line the *player* speaks must have empty menu text too.** When the player speaks
  a line they picked from a menu, `DialoguePanel.InitDialogue` does not give it a dialogue box at
  all: with an NPC's box already on screen it builds the line as the "option you just picked" chip in
  the selected-response slot, and holds `m_CanProceed` false around it while `WaitForPauseBeat` runs.
  Offering a fresh menu on top of that hard-locks the conversation with nothing in the log. The
  shipped data agrees it is never done: across `Exported/Articy/Tales`, `RelationshipTales` and
  `Discoveries`, **all 509** player lines carrying menu text are followed by a line carrying none.
  (`Moments` breaks it three times, but those are monologues, which take the other branch of
  `InitDialogue` and build a real player dialogue box.) So the loader drops the wording of the link
  out of a player-spoken line, and errors if such a line has more than one link - the blank responses
  collapse to one and the other branches would vanish silently. See
  `MustBeFollowedByAPlainContinue` in `ArticyPackageLoader.cs`, which covers both this and the
  `Reward` case above.
- **Seating is by speaking order, and the first NPC is the only one the shots are framed on.**
  `DialogueManager.BaseDialogueHandle.InitCharacters` builds its cast as the player, then
  `LocationOrderOverride`, then `Speakers`, de-duplicated; `ReadyAndPositionNPCsForDialogue` then
  warps character *i* to `m_Blocking.GetNPCLocal(i - 1)`. `DialogueBlocking.GetNPCLocal` returns
  `Matrix4x4.identity` for an index past its `m_NPCs` array — so an NPC with no slot is warped onto
  the rig's own origin, the centre of the scene, rather than to either side, and every camera shot
  then frames a spot they are not standing in. Nothing is logged by the game. Ours is staged with a
  `DialogueLocation` carrying no `DefaultBlocking`, so `DecideWhatDialogueBlockingToUse` always falls
  through to `DialogueManager.m_DefaultBlocking` and that rig's slot count is the limit for every
  tale — **measured at 5 NPC slots** (`WarnIfTooManyToSeat` logs the number at staging time), so
  running out is not the everyday failure. The everyday one is that the rig's cameras are built
  around the player and NPC slot 0: a character in a later slot stands off to one side and an
  `L_`/`R_` shot chosen for them can frame empty ground. That is what `<!--Standing:-->` is for.
- **`LocationOrderOverride` is the only say a tale has in seating**, and it is what
  `<!--Standing:-->` fills (`ArticyPackageLoader.StandingOrder` → `ArticyFactory`). It was created
  empty until then. It is not an exotic field: **71 containers in the shipped dump populate it**, and
  73 have three or more speakers — walk `Exported/Articy/` for `mLocationOrderOverride.listIds` to
  see them. Setting `listIds` alone is enough; `ArticyValueArticyModelList.GetValue()` rebuilds the
  object list whenever its length disagrees with `listIds`, which is how `mSpeakers` already worked.
- **`RewardSequence` needs two output pins** — 0 success, 1 fail — and does nothing at all unless the
  `Reward.*` globals match a queued `UnclaimedReward`. It does not throw or skip when they do not: the
  previous line's UI is re-driven with the reward node's branches, which is a confusing failure to
  read from a log. `TaleManager_Rewards` sets them from the `OnFlowPlayerPaused` prefix.

## Tale effects outside the graph

Not everything a tale does is a node. `<!--WalkTo:-->` moves a villager for the duration of a step,
and it is the first thing to use the effect hook the rest of this file keeps pointing at.

- **`TaleBehaviour` is the hook, and it now brackets rather than fires.** `TotS.Quests.QuestBehaviour`
  binds to any node with a `QuestElement` feature and raises `DoActivated` / `DoDeactivated` as its
  quest starts and finishes; `TaleBehaviour` overrides both, so an effect can be undone when its step
  is over. It has to poll `OnEnable` from `Update` because `QuestBehaviour` resolves its quest once
  and gives up, and tales load long before `QuestManager` builds those quests.
- **NPC position is a bidding contest, not a command.** `NPCManager.NPCScenarioEvaluator` keeps an
  `IScenario` registry per character, picks the highest `GetValue()`, and calls `Start(runner)` on it.
  A daily schedule is just the lowest bidder (`kCalendarEventScenarioValue = 1`), so beating one needs
  no patch. `TaleWalkScenario` bids `kMinQuestScenarioValue` (1000) — deliberately under dialogue
  (4000), so `<!--Location:-->` staging still wins once a conversation actually starts.
- **The layer is the real gate.** `ScenarioHasValidLayer` rejects any scenario whose `LayerIdentifier`
  is not in that character's `LayerConfig`, and a `LayerConfig` is a Unity asset a mod cannot extend.
  `TaleManager_Walks.StartWalk` borrows `NPCManager.GetActiveScenario(id).Layer` — whatever they are
  doing right now, which passed the same test moments ago. It doubles as a readiness check: an NPC
  still in `NPCPool` has no layer to lend, so the walk is retried from `Tick()`.
- **Finishing the activity must not end the scenario.** `CalendarEventScenario` raises
  `DoScenarioEnded` when its activities run out, which deregisters it. `TaleWalkScenario` never does:
  staying active and top-valued is the only thing keeping the character standing where they walked to.
- **Two obvious routes are dead ends.** `NPCManager.WarpNPC` teleports with no scenario behind it, so
  the running schedule walks them straight back. The Articy `ScheduleOverrideFeature` sits on
  `QuestDialoguePromptTemplate` and looks purpose-built, but it is populated on **0 of the 129**
  shipped instances and its only consumer, `DialogueManager.QuestDialogueHandle.AddScheduleOverride`,
  has no caller anywhere in the assembly. Same shape as the Articy `DialogueLocation` feature.

## Doc drift to clean up

Found while surveying; unrelated to Twine compatibility but cheap to fix.

- **`<!--Then:-->` is documented but does not exist.** `Docs/Tales/DialogueTypes.md` gives it a whole
  section and lists it in the instruction table, and points readers at it as the correct alternative
  to a construct it forbids. There is no handler for it in `Scripts/`; written as documented it lands
  in `Passage.Comments` and is silently discarded. The examples use a link (`[[Then->Prompt X]]`)
  instead, which works via the same-rank chaining path.
- **`Locations.md` cites a log message that is never emitted** — "that location is not loaded right
  now". That path returns false silently and `Tick()` retries.
