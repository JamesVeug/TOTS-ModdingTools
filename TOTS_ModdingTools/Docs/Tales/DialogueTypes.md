# Dialogue Types

A tale is a text file ending in `.twee`. You write it in [Twine](https://twinery.org) (or any text
editor), drop it anywhere inside `BepInEx/plugins/`, and the game picks it up when it starts.

This page covers **the six kinds of passage** a tale is built from. For the lists of names you can
put in a tale — NPCs, emotes, camera shots — see the other pages in this folder.

---

## The shape of a tale file

Every file starts with the same two blocks, then your passages:

```twee
:: StoryTitle
HelloOrlo

:: StoryData
{
  "ifid": "7B4C2E9A-1D3F-4A56-8B72-9E0C1A2D3F45",
  "format": "Harlowe",
  "format-version": "3.3.9",
  "start": "Root HelloOrlo",
  "zoom": 1
}

:: Root HelloOrlo
...your passages go here...
```

Twine writes those two blocks for you. The only part you'll ever change by hand is **`"start"`**,
which names the passage the tale begins at. Everything else in `StoryData` is for the Twine editor
and the game ignores it.

### A passage, piece by piece

```twee
:: Dialogue Hello_1 {"position":"900,725","size":"100,100"}
Orlo: Why hullo there, $player!

[[Hello, Orlo! Lovely day, isn't it?->Exit Farewell]]

<!--Emote:Greet-->
<!--CameraShot:R_Close_Shot-->
```

| Line | What it does |
|---|---|
| `:: Dialogue Hello_1` | The title bar. **First word = the type** (`Dialogue`), rest = the name you chose. |
| `{"position":...}` | Where the box sits in the Twine editor. The game ignores it. |
| `Orlo: Why hullo...` | Who speaks, then what they say. Everything before the first `:` is the speaker. |
| `[[Say this->Go here]]` | A choice the player can pick. Left of the `->` is what the player says, right of it is the title of the passage it leads to. Twine's other ways of writing it, `[[Go here<-Say this]]` and `[[Say this\|Go here]]`, work too. |
| `<!--Emote:Greet-->` | An instruction to the game. Always on its own line, always `<!--Key:Value-->`. |

Two small extras:

- Write **`$player`** anywhere and it becomes the player's name.
- If you want a character to say more than one line, just keep typing on the next line. Only the
  first line needs the `Speaker:` part.
- A choice can't lead back to a passage the conversation has already been through (a loop). The
  game leaves that choice out and says so in the log.

---

## The six types

The first word of a passage title tells the game what that passage *is*. There are six choices:

| Type | What it's for |
|---|---|
| `Root` | The start of the tale. Every file has exactly one. |
| `SubQuest` | A step of the tale, with its own entry in the player's task tracker. |
| `Prompt` | The option the player clicks when they talk to an NPC to begin the conversation. |
| `Dialogue` | One thing a character says. Most of your file will be these. |
| `Reward` | The NPC hands the player some items. |
| `Exit` | The last thing said. Ends the conversation. |

They nest, and they nest in that order:

```
Root                              the tale
└── SubQuest                      a step of it
    └── Prompt                    "Say hello to Orlo"
        └── Dialogue              Orlo: "Why hullo there, ..."
            └── Reward            (two bottles of milk change hands)
                └── Exit          Orlo: "It certainly is. Take care now!"
```

Getting from one to the next is just a link. The rest of this page is one section per type.

> Spelling matters. `Root` works, `root` and `ROOT` don't — the tale will refuse to load and the
> log will say `Articy type not implemented`.

---

## `Root` — the start of the tale

One per file. It's the passage `"start"` points at. It doesn't say anything to the player, so use
its text as a note to yourself.

Give it a **name and description** with the two `TaskTracking` lines — that's what the player sees
in their task tracker. Then link onward to your first `SubQuest` or `Prompt`.

> **A link's wording is only invisible when it points at something that starts a conversation** —
> a `Root`, a `SubQuest`, or a `Dialogue` that names its own `Location`. Placeholders like
> `AutoStart` are fine there. Point one at a `Dialogue` or `Exit` and the wording becomes a choice
> the player actually reads, so write real words for those. A link into a `Prompt` is the one
> exception in the other direction: nobody sees it, but it is what the player clicks, so it wants
> real words too.

**Example 1 — leading into a sub-quest**

```twee
:: Root HelloOrlo
Starting node for the tale. Auto-starts when the game loads.

[[AutoStart->SubQuest HelloOrlo]]

<!--TaskTrackingDisplayName:Hello Orlo-->
<!--TaskTrackingDescription:A friendly hello from Orlo.-->
```

**Example 2 — skipping straight to the conversation.** A `SubQuest` is optional, and leaving it out
is the usual choice for a short tale — one container, one lore book entry. A `Root` can point at
several `Prompt`s, too.

```twee
:: Root MushroomHunt
Root of the mushroom tale.

[[AutoStart->Prompt AskAboutMushrooms]]

<!--TaskTrackingDisplayName:A Mushroom Hunt-->
<!--TaskTrackingDescription:Nora is after chanterelles.-->
```

---

## `SubQuest` — a step of the tale

Use one for each step you want listed separately in the task tracker, with its own name and
description. Like the `Root`, it says nothing itself — it just holds the conversation underneath it.

`MainSubQuest` is an older spelling of exactly the same thing. Both work; `SubQuest` reads better.

> **Every `Root` or `SubQuest` with a `TaskTrackingDisplayName` is its own entry in the lore book.**
> Give the `Root` and a `SubQuest` the same name and the player sees the tale listed twice. Either
> give them different names — the tale, then the step — or leave the `SubQuest` out entirely, which
> is usually right for a tale that's one conversation.

**Example 1 — a single step**

```twee
:: SubQuest HelloOrlo
Holds the prompt below.

[[AutoStart->Prompt HelloOrlo]]

<!--TaskTrackingDisplayName:Hello Orlo-->
<!--TaskTrackingDescription:A friendly hello from Orlo.-->
```

**Example 2 — two steps, one after the other**

```twee
:: SubQuest Stage1_FindNora
[[AutoStart->Prompt AskNora]]
<!--TaskTrackingDisplayName:Find Nora-->
<!--TaskTrackingDescription:Nora is somewhere near the mill.-->

:: SubQuest Stage2_ReportBack
[[AutoStart->Prompt TellFosco]]
<!--TaskTrackingDisplayName:Tell Fosco-->
<!--TaskTrackingDescription:Fosco will want to hear about this.-->
```

> **Don't link a `Dialogue` or `Exit` into a `SubQuest`.** It hard-locks the conversation, because
> it pulls a quest container into a running dialogue. Put your `Prompt`s under a single `Root` or
> `SubQuest` instead.

---

## `Prompt` — how the player starts talking

This is the line that appears in the list of things you can say when you walk up to an NPC.

**A prompt says nothing itself.** It is a signpost, so it has no `Speaker:` line and no words of its
own — just the link out of it, and optionally a `TaskTracking` line.

- **What the player clicks is the wording of the link out of the prompt.** It's a description of an
  action, not spoken words — write `[[Say hello to Orlo->...]]`, not `[[Hello!->...]]`.
- **Which NPC offers it** is whoever speaks first in the conversation it opens. Point the prompt at
  a `Dialogue` with `Orlo:` on it and the prompt belongs to Orlo.
- Optionally a `<!--TaskTrackingDescription:-->` of its own. **This is the line the player reads when
  they track the tale.** Without one it inherits the description from the `Root` or `SubQuest` above
  it, so setting it there is usually enough — but a tale with several prompts wants one each, so the
  tracker says which step you're on.

A prompt is offered once the tale reaches it, and hidden again once **that conversation** has been
played through to an `Exit`, so it can't be repeated.

> **A conversation can unlock the next one.** Link out of an `Exit` into another `Prompt` and that
> prompt only starts being offered once the player has reached that ending. Link out of a different
> ending and they get a different follow-up — or none. A `Prompt` linked from the `Root` is offered
> from the moment the tale starts, which is how the first conversation of a tale usually works.

**Example 1 — one way in**

```twee
:: Prompt HelloOrlo
[[Say hello to Orlo->Dialogue Hello_1]]
```

**Example 2 — a second conversation, unlocked by the first**

```twee
:: Exit SeeYouThere
Orlo: Splendid! Come round whenever you're ready.

[[Unlock the visit->Prompt AtOrlosHouse]]


:: Prompt AtOrlosHouse
[[Take Orlo up on the invitation->Dialogue AtHome_1]]

<!--TaskTrackingDescription:Orlo invited you round. Call in on him at home.-->
```

> If your prompt never shows up in the game, the first thing to check is who speaks in the
> conversation it leads to. A name the game doesn't recognise is quietly swapped for the player, and
> a conversation where only the player speaks leaves the prompt attached to nobody. The log will
> have a line saying `Could not find speaker`, or one saying the prompt has no NPC in it. See
> [NpcNames.md](NpcNames.md) for the names that work.

---

## `Dialogue` — someone says something

The bread and butter. One passage, one thing said. Add an emote and a camera shot to give it some
life, and add links for whatever the player can say back.

Every link out of a `Dialogue` becomes a reply the player can choose. One link means the
conversation carries straight on; two or more gives the player a decision.

**Example 1 — a line, and one way onward**

```twee
:: Dialogue Hello_1
Orlo: Why hullo there, $player!

[[Hello, Orlo! Lovely day, isn't it?->Exit Farewell]]

<!--Emote:Greet-->
<!--CameraShot:R_Close_Shot-->
```

**Example 2 — two lines of speech, and a choice**

```twee
:: Dialogue Mushroom_Where
Nora: Down by the old mill, mostly.
Mind the nettles on the way, they're vicious this time of year.

[[I'll head there now.->Exit MushroomYes]]
[[Maybe another day.->Exit MushroomNo]]

<!--Emote:Point-->
<!--CameraShot:L_Mid_Shot-->
```

**When the player is the one speaking**

You can write a line in the player's own voice — `You:`, `Me:` or `Player:`. When you do, the very
next passage has to be someone else's line, and it cannot offer a choice of its own: the player
picks one thing to say, says it, and then somebody answers.

```twee
:: Dialogue Tea_Short
You: I really can't, Delphi. Another time?

[[But I'll hear it eventually.->Dialogue Delphi_Short]]

<!--Emote:Apologetic-->
<!--CameraShot:R_Mid_Shot-->


:: Dialogue Delphi_Short
Delphi: You'll hear it eventually, whether you stop or not. Doorstep it is.

[[Go on then.->Dialogue Tea_3]]
```

The wording on the link out of the player's line is not shown — the conversation simply carries on
— so write the choice on Delphi's line instead, as above. Give the player's line two links and the
log will tell you: only the first is followed.

> **Why:** the game doesn't give the player's line a speech bubble of its own. It shows it as the
> option you just picked, and while it's doing that it won't accept another choice. Ask it for one
> and the conversation stops dead, with nothing in the log to say why.

---

## `Reward` — handing something over

Gives the player items, in the middle of a conversation, using the game's own hand-over: the NPC
plays a giving animation, the player takes them, and the conversation carries straight on.

A `Reward` **says nothing**. It has no speaker, no emote and no camera shot — write what the
characters say in `Dialogue` passages either side of it. Anything you type in the passage is a note
to yourself, and is never read out.

List what it gives, one `ItemID` line per item. **Writing the same item twice gives two of it.**

```twee
:: Reward GiveMilk
Orlo hands over a couple of bottles.

<!--ItemID:Ingredient_Milk-->
<!--ItemID:Ingredient_Milk-->

[[Next.->Exit AtHomeFarewell]]
```

The item name is the `name` from its `*_itemType.json` — `Ingredient_Milk`, `Ingredient_Carrot`.
Items you have added yourself work too. For a larger pile, put the count after the name rather than
repeating the line:

```twee
<!--ItemID:Ingredient_Milk:6-->
```

**Who hands it over** is the NPC whose conversation it is. If somebody else should, say so:

```twee
<!--RewardGiver:Nora-->
```

Two things to know about the links:

- **The link into a `Reward` is never read.** The hand-over starts by itself, so the passage before
  it should be a `Dialogue` with a single link out. If you want the player to say something first,
  give them their own `Dialogue` passage.
- **The link out is where the tale goes next, and its wording is dropped.** Write `[[Next.->...]]`
  or anything else; the hand-over runs itself and moves straight on, so nobody reads it. A second
  link is the "it didn't fit" path, taken when the player's bags are too full to take the items —
  the game posts them instead. Most tales don't need one.

---

## `Exit` — the end of a conversation

The same as a `Dialogue` — speaker, words, emote, camera shot — except it closes the conversation
afterwards, so it must have **no links out of it**.

Finish every branch with an `Exit`. If a branch just stops, the tale never counts as finished, the
prompt keeps being offered, and the player can walk up and have the same conversation forever.

**Example 1 — a simple goodbye**

```twee
:: Exit Farewell
Orlo: It certainly is. Take care now!

<!--Emote:Happiness-->
<!--CameraShot:R_Close_Shot-->
```

**Example 2 — one ending for each of the two choices above**

```twee
:: Exit MushroomYes
Nora: Bless you. I'll put the kettle on for when you're back.
<!--Emote:Delight-->
<!--CameraShot:L_Mid_Shot-->

:: Exit MushroomNo
Nora: Ah well. The mill isn't going anywhere.
<!--Emote:Sadness-->
<!--CameraShot:L_Reverse_Mid-->
```

---

## Which instructions go where

The `<!--...-->` lines only do anything on certain types. On any other type they're ignored.

| Instruction | Works on | Does what |
|---|---|---|
| `<!--TaskTrackingDisplayName:...-->` | `Root`, `SubQuest` | The name in the player's task tracker |
| `<!--TaskTrackingDescription:...-->` | `Root`, `SubQuest`, `Prompt` | The description under it — and what the player reads when tracking |
| `<!--Emote:...-->` | `Dialogue`, `Exit` | The animation the speaker plays — see [Emotes.md](Emotes.md) |
| `<!--CameraShot:...-->` | `Dialogue`, `Exit` | How the camera frames the line — see [CameraShots.md](CameraShots.md) |
| `<!--Location:...-->` | `Prompt`, `Dialogue`, `Exit` | Where this conversation happens — see [Locations.md](Locations.md) |
| `<!--Standing:...-->` | `Prompt`, `Dialogue`, `Exit` | Who stands where, when more than one NPC is in the scene — see [NpcNames.md](NpcNames.md) |
| `<!--WalkTo:...-->` | `Root`, `SubQuest`, `Prompt` | Sends a character to a place for as long as that step lasts — see [WalkTo.md](WalkTo.md) |
| `<!--ItemID:...-->` | `Reward` | An item to hand over. Repeat the line for more than one |
| `<!--RewardGiver:...-->` | `Reward` | Who hands it over, if not the NPC whose conversation it is |

---

## If something isn't working

**Nothing loads at all, or the log mentions `Articy type not implemented`.**
A passage title starts with a word that isn't one of the six types, or is capitalised differently.

**A passage seems to be skipped.**
The game only builds passages it can reach by following links from the `"start"` passage. An
orphaned passage is silently dropped. Check that something actually links to it.

**A character says a line that should belong to someone else.**
The speaker name wasn't recognised and was swapped for the player. Check [NpcNames.md](NpcNames.md).

**An emote or camera shot does nothing.**
Capitalisation doesn't matter for these, so it's a misspelling — check the underscores especially.
The log lists every valid name when it fails to find one.

**The whole file goes haywire after a certain point.**
Something in your text contains `::`. Two colons in a row always start a new passage, wherever they
appear. Rephrase the line.

**Nothing happens and the log mentions the starting passage.**
`:: StoryTitle` must be the very first thing in the file, with nothing above it — not even a blank
line — and `:: StoryData` must come second.

Other things worth knowing:

- Instructions use a colon. `<!--TaskTrackingDisplayName=My Tale-->` with an `=` is ignored without
  complaint.
- A link or an instruction must sit alone on its line.
- `$player` is the only shorthand that works. Twine's own macros like `(set:)` and `(if:)` aren't
  supported — write one and the NPC will read it out loud, brackets and all.

---

<details>
<summary>Under the hood (for the technically curious)</summary>

The types map onto the game's Articy node classes: `Root` → `QuestRoot` (as
`QuestType.PrimaryTale`), `MainSubQuest`/`SubQuest` → `MainSubQuest`, `Prompt` →
`QuestDialoguePrompt`, `Dialogue` → `NPCDialogue`, `Exit` → `NPCDialogueGoodbye`, `Reward` →
`RewardSequence`. A `Dialogue` that names a `Location` additionally gets a `QuestDialogueForced`
container built around it — that is the node the location is registered against, and the game starts
it by itself as soon as the conversation before it finishes.

The nesting is decided by a rank per type — `Root` 3, `SubQuest` 2, `Prompt`/`QuestDialogueForced` 1,
`Dialogue`/`Exit`/`Reward` 0. A link from a higher rank to a lower one descends into that node as a
child; a link between two nodes of rank 0 chains them in sequence. A link from rank 0 to a container
is a hand-off: the line leaves through its own conversation's output pin, and that pin starts the
next container. Each hand-off gets a pin of its own, because a quest completes through the single
pin the flow left by and only that pin's connections are followed — which is what makes unlocking
work branch by branch. When a branch simply ends, completion goes to the container's *first* pin so
the tale can finish.

Whether a prompt is offered is decided by the flow, not by a condition: `QuestDialogueManager` only
hears about a prompt once its own quest activates. (Prompts do get a
`Player.InQuestLockdown == false && !IsQuestComplete(...)` condition generated, but pin scripts are
dispatched by a numeric handler id the game generates at build time, so a hand-written one never
runs.) A passage's technical name is `<StoryTitle>_<PassageTitle>` with spaces replaced by
underscores, which is also what a voice-line `.wav` has to be named after.

A line the player speaks and the line after a `Reward` are the same case: `DialoguePanel
.InitDialogue` builds a player-spoken line as the selected-response chip rather than a dialogue box
and holds `m_CanProceed` false around it, and `RewardSequenceNode.DoDefaultResponse` advances only
when the one response waiting is `IsEffectivelyEmpty(MenuText)`. Either one, given wording to click,
locks the conversation for good with nothing in the log. The loader drops the menu text after both
(`MustBeFollowedByAPlainContinue` in `ArticyPackageLoader.cs`). The shipped game agrees: all 509
player lines with menu text in Tales, RelationshipTales and Discoveries are followed by a line with
none.

A `Reward` has no "give the player an item" call to lean on — the game grants items only through a
key into its `RewardsDatabase`. So each `Reward` passage adds an entry to that database
(`TaleManager_Rewards.cs`) and, the instant the flow pauses on the node, queues it and points the
`Reward.*` Articy globals at it, which is what the ceremony reads.

Source: `Scripts/TaleManager/TweeFile.cs` and `Scripts/TaleManager/ArticyPackageLoader.cs`.

</details>
