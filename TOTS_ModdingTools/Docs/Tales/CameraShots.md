# Camera Shots

A camera shot decides how the camera frames a line of dialogue. Add one to a `Dialogue` or `Exit`
passage:

```twee
:: Dialogue Hello_1
Orlo: Why hullo there, $player!

[[Hello, Orlo!->Exit Farewell]]

<!--CameraShot:R_Close_Shot-->
```

One shot per passage — if you put in more than one, only the first is used. Leave it out and the
game uses its default framing, which is perfectly serviceable; camera shots are for when you want a
conversation to feel deliberate.

> **Capitalisation doesn't matter.** `R_Close_Shot`, `r_close_shot` and `R_CLOSE_SHOT` are all the
> same shot. The underscores do matter, though — a name the game doesn't know falls back to the
> default shot, and the log lists every valid name.

---

## Reading the names

Each name is a side and a framing:

```
R_Close_Shot
^ ^^^^^^^^^^
side  framing
```

**`L_` and `R_`** are which side of the conversation the camera sits on. Alternating them as the
speaker changes is what makes a conversation read as back-and-forth rather than static.

**The framing** is how close in you are:

| Ending | Roughly |
|---|---|
| `Close_Shot` | Head and shoulders |
| `Mid_Shot` | Waist up — the everyday choice |
| `Low_Mid` | Mid shot from below, looking up |
| `High_Wide` | Wide, from above, looking down |
| `Wide_Shot` | Pulled back, plenty of scenery |
| `Two_Shot` | Both characters in frame together |
| `Reverse_Mid` | Mid shot from behind the other character's shoulder |
| `Overhead` | Straight down from above |

These descriptions follow the standard film terms the names are borrowed from. The only way to know
exactly what one looks like in the Shire is to put it in a tale and watch it — so if a shot doesn't
frame the way this table suggests, trust the game.

---

## The full list

All 14, grouped by which side the camera is on:

| Left side | Right side |
|---|---|
| `L_Mid_Shot` | `R_Mid_Shot` |
| `L_Low_Mid` | `R_Low_Mid` |
| `L_Reverse_Mid` | `R_Reverse_Mid` |
| `L_Two_Shot` | `R_Two_Shot` |
| `L_Wide_Shot` | `R_Wide_Shot` |
| `L_High_Wide` | `R_High_Wide` |
| — | `R_Close_Shot` |
| — | `R_Overhead` |

**The list isn't symmetrical.** There's no `L_Close_Shot` and no `L_Overhead` — those two only
exist on the right. If you want a close-up, it's `R_Close_Shot` or nothing.

---

## Examples

**Example 1 — alternating sides so a conversation feels like a conversation**

```twee
:: Dialogue Mill_1
Nora: Down by the old mill, mostly.
<!--CameraShot:L_Mid_Shot-->
<!--Emote:Point-->

:: Dialogue Mill_2
You: I'll head there now.
<!--CameraShot:R_Mid_Shot-->
<!--Emote:Agree-->

:: Dialogue Mill_3
Nora: Mind the nettles on the way.
<!--CameraShot:L_Mid_Shot-->
<!--Emote:Caution-->
```

**Example 2 — opening wide, then moving in for the important line**

```twee
:: Dialogue Meeting_1
Gandalf: There is more to this than either of us can see.
<!--CameraShot:L_Wide_Shot-->
<!--Emote:Gandalf_Ponder-->

:: Dialogue Meeting_2
Gandalf: But we shall see it in time.
<!--CameraShot:R_Close_Shot-->
<!--Emote:Gandalf_Talk01-->
```

**Example 3 — a two-shot for a moment the pair share**

```twee
:: Exit Together
Rosie: There's a pot on if you want one.
<!--CameraShot:L_Two_Shot-->
<!--Emote:Welcome-->
```

**Example 4 — using height for effect**

```twee
:: Dialogue Loom_1
Sandyman: Hmph.
<!--CameraShot:R_Low_Mid-->
<!--Emote:Deadpan-->

:: Dialogue Loom_2
You: I'll take that as a yes, then.
<!--CameraShot:R_High_Wide-->
<!--Emote:Shrug-->
```

---

## Some habits worth picking up

- **Pick a side per character and stick to it.** If Nora is on the left, keep her on the left for
  the whole conversation. Swapping mid-scene is disorientating.
- **Don't change shot every line.** Holding the same framing for two or three lines and then
  changing is more effective than changing constantly.
- **Save `R_Close_Shot` for the line that matters.** It's the only close-up you have; it loses its
  weight if every line uses it.
- **`Two_Shot` suits agreements and goodbyes** — the moments where both characters belong in frame.
- **When in doubt, `L_Mid_Shot` and `R_Mid_Shot`.** Those two alternating will carry any
  conversation.

---

## If a camera shot does nothing

- **Check the underscores.** `R_Close_Shot`, not `R Close Shot` or `RCloseShot`. Capitals don't
  matter, but the underscores do. This is the usual cause.
- **Check you haven't invented one.** `L_Close_Shot` and `L_Overhead` look like they should exist
  but don't.
- **Check it's on a `Dialogue` or `Exit`.** A `<!--CameraShot:-->` line on a `Root`, `SubQuest` or
  `Prompt` is ignored.
- **Check the line is on its own**, starting `<!--` and ending `-->`.
- **Check the log.** The game writes
  `Could not find camera shot: 'xyz' (available camera shots: ...)` with every valid name listed.

---

<details>
<summary>Under the hood (for the technically curious)</summary>

The names come from the `CameraShot_`-prefixed `ulong` fields in
`Scripts/TaleManager/TaleManager.cs`. The static constructor strips the prefix by reflection into
`TaleManager.CameraShotNameToID`, a `Dictionary<string, ulong>` built with
`StringComparer.OrdinalIgnoreCase` — hence the case-insensitive lookup. A miss logs an error and
returns `0UL`, which the game treats as "no shot specified".

The ID is written to `NPCDialogueTemplate.CameraDirection.mShot.objectRef` in
`ArticyFactory.CreateNpcDialogue` and `CreateNpcDialogueGoodbye`. Nothing else on `CameraDirection`
is set from a `.twee` file.

The framing descriptions on this page are read from the names using standard film terminology; the
camera rigs themselves live in the game and aren't described anywhere in code.

</details>
