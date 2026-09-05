# Dialogue Types

A tale is a text file ending in `.twee`. You write it in [Twine](https://twinery.org) (or any text
editor), drop it anywhere inside `BepInEx/plugins/`, and the game picks it up when it starts.

This page covers **the five kinds of passage** a tale is built from. For the lists of names you can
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
| `[[Say this->Go here]]` | A choice the player can pick. Left of the `->` is what the player says, right of it is the title of the passage it leads to. |
| `<!--Emote:Greet-->` | An instruction to the game. Always on its own line, always `<!--Key:Value-->`. |

Two small extras:

- Write **`$player`** anywhere and it becomes the player's name.
- If you want a character to say more than one line, just keep typing on the next line. Only the
  first line needs the `Speaker:` part.

---

## The five types

The first word of a passage title tells the game what that passage *is*. There are five choices:

| Type | What it's for |
|---|---|
| `Root` | The start of the tale. Every file has exactly one. |
| `SubQuest` | A step of the tale, with its own entry in the player's task tracker. |
| `Prompt` | The option the player clicks when they talk to an NPC to begin the conversation. |
| `Dialogue` | One thing a character says. Most of your file will be these. |
| `Exit` | The last thing said. Ends the conversation. |

They nest, and they nest in that order:

```
Root                              the tale
└── SubQuest                      a step of it
    └── Prompt                    "Say hello to Orlo"
        └── Dialogue              Orlo: "Why hullo there, ..."
            └── Exit              Orlo: "It certainly is. Take care now!"
```

Getting from one to the next is just a link. The rest of this page is one section per type.

> Spelling matters. `Root` works, `root` and `ROOT` don't — the tale will refuse to load and the
> log will say `Articy type not implemented`.

---

## `Root` — the start of the tale

One per file. It's the passage `"start"` points at. It doesn't say anything to the player, so use
its text as a note to yourself.

Give it a **name and description** with the two `TaskTracking` lines — that's what the player sees
in their task tracker. Then link onward to your first `SubQuest` or `Prompt`. Nobody ever sees that
link's wording, so `AutoStart` is the usual placeholder.

**Example 1 — leading into a sub-quest**

```twee
:: Root HelloOrlo
Starting node for the tale. Auto-starts when the game loads.

[[AutoStart->SubQuest HelloOrlo]]

<!--TaskTrackingDisplayName:Hello Orlo-->
<!--TaskTrackingDescription:A friendly hello from Orlo.-->
```

**Example 2 — skipping straight to the conversation.** A `SubQuest` is optional; if your tale is
one short conversation, the `Root` can point at the `Prompt` directly.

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

To get from step 1 to step 2, link to `SubQuest Stage2_ReportBack` from the **last passage of step
1's conversation** — not from the `SubQuest Stage1_FindNora` passage itself.

---

## `Prompt` — how the player starts talking

This is the line that appears in the list of things you can say when you walk up to an NPC. It
decides **which NPC your tale belongs to**.

- The **speaker** is that NPC.
- The **text** is what the player clicks. It's a description of an action, not spoken words — write
  "Say hello to Orlo", not "Hello!".

The game hides the prompt once the tale is finished, so a tale can't be replayed. You don't have to
do anything for that.

**Example 1 — one way in**

```twee
:: Prompt HelloOrlo
Orlo: Say hello to Orlo

[[Say hello->Dialogue Hello_1]]
```

**Example 2 — a different NPC, and two openers to choose from**

```twee
:: Prompt AskAboutMushrooms
Nora: Ask Nora about the mushrooms

[[Where should I look?->Dialogue Mushroom_Where]]
[[Why do you need them?->Dialogue Mushroom_Why]]
```

> If your prompt never shows up in the game, the speaker name is the first thing to check. A name
> the game doesn't recognise gets quietly swapped for the player, so the prompt ends up attached to
> nobody. The log will have a line saying `Could not find speaker`. See [NpcNames.md](NpcNames.md) for the names
> that work.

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
| `<!--TaskTrackingDescription:...-->` | `Root`, `SubQuest` | The description under it |
| `<!--Emote:...-->` | `Dialogue`, `Exit` | The animation the speaker plays — see [Emotes.md](Emotes.md) |
| `<!--CameraShot:...-->` | `Dialogue`, `Exit` | How the camera frames the line — see [CameraShots.md](CameraShots.md) |

---

## If something isn't working

**Nothing loads at all, or the log mentions `Articy type not implemented`.**
A passage title starts with a word that isn't one of the five types, or is capitalised differently.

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
`QuestDialoguePrompt`, `Dialogue` → `NPCDialogue`, `Exit` → `NPCDialogueGoodbye`.

The nesting is decided by a rank per type — `Root` 3, `SubQuest` 2, `Prompt` 1, `Dialogue`/`Exit` 0.
A link from a higher rank to a lower one descends into that node as a child; anything else chains on
as the next node in sequence. When a branch ends, completion is passed back up to the enclosing
container so the quest can be marked finished.

Prompts get the condition `Player.InQuestLockdown == false && !IsQuestComplete("<root technical
name>")` generated automatically; it can't currently be overridden. A passage's technical name is
`<StoryTitle>_<PassageTitle>` with spaces replaced by underscores, which is also what a voice-line
`.wav` has to be named after.

Source: `Scripts/TaleManager/TweeFile.cs` and `Scripts/TaleManager/ArticyPackageLoader.cs`.

</details>
