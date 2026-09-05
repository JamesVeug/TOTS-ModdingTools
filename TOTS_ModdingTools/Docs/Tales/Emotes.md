# Emotes

An emote is the animation a character plays while they speak a line. Add one to a `Dialogue` or
`Exit` passage:

```twee
:: Dialogue Hello_1
Orlo: Why hullo there, $player!

[[Hello, Orlo!->Exit Farewell]]

<!--Emote:Greet-->
```

One emote per passage — if you put in more than one, only the first is used. Leave it out and the
character just stands there, which is fine for a short aside but looks flat in a long conversation.

> **Capitalisation doesn't matter.** `Greet`, `greet` and `GREET` are all the same emote. The
> spelling does matter, though — a name the game doesn't know is skipped (the character stands
> still) and the log lists every valid name.

---

## Everyday emotes

These work on any character. If you're not sure what to pick, something here will do.

**Answering and reacting**

| Name | Good for |
|---|---|
| `Agree` | Yes, of course, that's right |
| `Disagree` | No, disagreeing, refusing gently |
| `Approval` | Well done, that's lovely |
| `Refuse` · `Refuse02` | A firm no |
| `Dismiss` | Waving something off, never mind |
| `Realization` | Oh! I've just understood |
| `Mistaken` | I was wrong about that |
| `Apologetic` | Sorry about that |

**Happy**

| Name | Good for |
|---|---|
| `Happiness` | General good cheer |
| `Delight` | Something wonderful just happened |
| `Joy` | Bigger than delight |
| `Laughter` | An actual laugh |
| `Pleased` | Quietly satisfied |
| `Pride` | Pleased with themselves |
| `Love` | Affection, fondness |
| `Smirking` | Amused, a bit sly |
| `Mischief` | Up to something |

**Unhappy**

| Name | Good for |
|---|---|
| `Sadness` | Downcast |
| `Worry` | Anxious about something |
| `Concern` | Concerned for someone else |
| `Distressed` | Badly upset |
| `Fearful` | Frightened |
| `Aggravation` | Getting cross |
| `Annoyed` | Mildly irritated |
| `Sighing` | Long-suffering |
| `Wistful` | Fond and a little sad |
| `Embarrassed` | Caught out |
| `Bashful` · `Shy` | Awkward, retiring |

**Thinking**

| Name | Good for |
|---|---|
| `Thought` · `Ponder` | Working something out |
| `Curiosity` | Interested, wants to know more |
| `Question` · `Question01` · `Question02` · `Question03` | Asking something — four variations |
| `Suspicious` | Not buying it |
| `Appraise` | Sizing something up |
| `Bewilderment` | Completely lost |
| `Daydreaming` | Miles away |
| `Deadpan` | Utterly unimpressed |
| `Inspiration` | An idea arriving |

**Greetings, gifts and comings and goings**

| Name | Good for |
|---|---|
| `Greet` | Hello |
| `Welcome` | Come in, make yourself at home |
| `GiftGive` | Handing something over |
| `GiftReceive` | Being given something |
| `CountOff` | Counting items out |

**Gestures and body language**

| Name | Good for |
|---|---|
| `Talk` · `Talk02` · `Talk03` | Plain talking, three variations. The safe default. |
| `Idle` | Standing about |
| `Point` | Over there |
| `Shrug` · `Shrug02` | Who knows |
| `Look` | Looking at something |
| `Lean` | Leaning in |
| `Sit` | Sitting |
| `Flourish` | A bit of a show |
| `Emphatic` | Making the point firmly |
| `Command` | Giving an order |
| `Confident` | Sure of themselves |

**States and conditions**

| Name | Good for |
|---|---|
| `Amazed` · `Wow` · `Surprise` | Taken aback, three strengths |
| `Hunger` | Peckish |
| `Sleepy` | Tired |
| `Sweat` | Hot, or working hard |
| `Chilly` | Cold |
| `Caution` | Careful now |
| `Repair` | Mending something |
| `Harvest_Low` | Picking something up off the ground |

---

## Character-specific emotes

Some characters have their own animations. They're written the same way, but they'll only look
right on the character they were made for.

| Prefix | Belongs to | Names |
|---|---|---|
| `Nefi_` | Nefi | `Nefi_Agree` · `Nefi_Disagree` · `Nefi_Approval` · `Nefi_Sadness` · `Nefi_Ponder` · `Nefi_Talk01` · `Nefi_Talk02` · `Nefi_Talk03` · `Nefi_Hammerflip` · `Nefi_Hammerspin` |
| `Gandalf_` | Gandalf | `Gandalf_Agree` · `Gandalf_Disagree` · `Gandalf_Approval` · `Gandalf_Pleased` · `Gandalf_Sadness` · `Gandalf_Ponder` · `Gandalf_Lookaround` · `Gandalf_Talk01` · `Gandalf_Talk02` · `Gandalf_Talk03` |
| `ONW_` | Not recorded — see note | `ONW_Agree` · `ONW_Disagree` · `ONW_Shrug` · `ONW_Deadpan` |
| *(none)* | Orlo | `Orlo` |

`Nefi_Hammerflip` and `Nefi_Hammerspin` are Nefi at her forge, so save them for a line where she's
actually working.

Nobody has written down who `ONW_` belongs to — the initials aren't recorded anywhere. If you work
it out, it's worth adding here.

Nothing stops you putting `Gandalf_Ponder` on Orlo — the game won't complain — but you'll probably
get a character standing still or moving oddly. Try it and see.

---

## Examples

**Example 1 — matching the emote to the mood**

```twee
:: Dialogue Mushroom_Where
Nora: Down by the old mill, mostly.

[[I'll head there now.->Exit MushroomYes]]

<!--Emote:Point-->

:: Exit MushroomYes
Nora: Bless you. I'll put the kettle on for when you're back.

<!--Emote:Delight-->
```

**Example 2 — the same line, two different endings, two different moods**

```twee
:: Exit HelpedOut
Fosco: You've saved me a job there. Much obliged.
<!--Emote:Approval-->

:: Exit TurnedDown
Fosco: Ah. Never mind, I'll manage.
<!--Emote:Sadness-->
```

**Example 3 — using a character's own emotes**

```twee
:: Dialogue Forge_1
Nefi: Now that's a fine bit of ironwork.
<!--Emote:Nefi_Hammerspin-->

:: Dialogue Forge_2
Nefi: Though I'd have used a heavier hammer, myself.
<!--Emote:Nefi_Ponder-->
```

**Example 4 — using the numbered variations so a long conversation doesn't repeat itself**

```twee
:: Dialogue Chat_1
Delphi: Oh, you simply must hear this.
<!--Emote:Talk-->

:: Dialogue Chat_2
Delphi: It was the talk of the market all morning.
<!--Emote:Talk02-->

:: Dialogue Chat_3
Delphi: And I said to her, I said, well I never!
<!--Emote:Talk03-->
```

---

## If an emote does nothing

- **Check the spelling.** Capitals don't matter, but everything else does — including the
  underscores in names like `Harvest_Low` and `Nefi_Talk01`.
- **Check it's on a `Dialogue` or `Exit`.** An `<!--Emote:-->` line on a `Root`, `SubQuest` or
  `Prompt` is ignored — those passages have nobody standing there to animate.
- **Check the line is on its own**, starting `<!--` and ending `-->`.
- **Check the log.** When the game can't find an emote it writes
  `Could not find emote: 'xyz' (available emotes: ...)` and lists every valid name.

---

## The full list

All 97 names, as the game knows them:

```
Agree            Disagree         Amazed           Apologetic       Confident
Curiosity        Delight          GiftGive         GiftReceive      Happiness
Inspiration      Laughter         Mistaken         Sadness          Talk
Greet            Hunger           Mischief         Sleepy           Smirking
Thought          Worry            Point            Shrug            Command
Refuse           Dismiss          Ponder           Welcome          Sweat
Joy              Look             Lean             Question         Shy
Wow              Bashful          Orlo             Deadpan          Approval
Pleased          CountOff         Sit              Suspicious       Bewilderment
Flourish         Love             Sighing          Daydreaming      Surprise
Pride            Aggravation      Caution          Embarrassed      Question01
Question02       Question03       Fearful          Distressed       Chilly
Appraise         Talk02           Talk03           Annoyed          Wistful
Shrug02          Refuse02         Concern          Realization      Emphatic
Idle             Repair           Harvest_Low

Nefi_Hammerflip  Nefi_Hammerspin  Nefi_Ponder      Nefi_Talk01      Nefi_Talk02
Nefi_Talk03      Nefi_Agree       Nefi_Disagree    Nefi_Approval    Nefi_Sadness

Gandalf_Agree    Gandalf_Disagree Gandalf_Approval Gandalf_Pleased  Gandalf_Sadness
Gandalf_Ponder   Gandalf_Lookaround                Gandalf_Talk01   Gandalf_Talk02
Gandalf_Talk03

ONW_Agree        ONW_Disagree     ONW_Shrug        ONW_Deadpan
```

---

<details>
<summary>Under the hood (for the technically curious)</summary>

The names come from the `Emote_`-prefixed `ulong` fields in `Scripts/TaleManager/TaleManager.cs`.
The static constructor strips the prefix by reflection into `TaleManager.EmoteNameToID`, a
`Dictionary<string, ulong>` built with `StringComparer.OrdinalIgnoreCase` — hence the
case-insensitive lookup. A miss logs an error and returns `0UL`.

The "good for" descriptions on this page are a guide based on the names; the animations themselves
live in the game and aren't described anywhere in code. If one doesn't look how you expect, trust
the game over this table.

Only the *starting* emote is set from a `.twee` file, with `mExitStartEmoteLoop = true`. The Articy
fields `mEndingEmote` and `mEmotePose` are hard-coded to `0` in `ArticyFactory`, so a line can't
currently change animation partway through or hold a pose.

</details>
