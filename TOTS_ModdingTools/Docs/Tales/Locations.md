# Locations

A location is a named place in the Shire. A `Location` line moves the player **and everyone who
speaks in the conversation** there, frames the shot, and leaves them there. This is the game's own
staging — the same route its built-in tales use.

> **A `Location` moves people when the conversation starts — not before.** Until then the characters
> are wherever their day has taken them, so a tale that says "she's down at the pond" needs
> [`<!--WalkTo:-->`](WalkTo.md) as well to actually put her there.

There are two places to put one, and they mean slightly different things.

**On a `Prompt` — the whole conversation happens there.**

```twee
:: Prompt AtOrlosHouse
[[Take Orlo up on the invitation->Dialogue AtHome_1]]

<!--Location:Orlo Proudfoot's Home-->
```

The moment the player picks that option, everyone is at Orlo's house.

**On a `Dialogue` — the tale moves to a new place partway through.**

```twee
:: Dialogue AtOrlosHouse
Orlo: Fantastic! I'm parched. Come on, it's just up the lane.

[[Lets go!->Dialogue AtHome_1]]


:: Dialogue AtHome_1
Orlo: Here we are. Mind the low beam, $player.

<!--Location:Orlo Proudfoot's Home-->
```

The first exchange happens wherever the player met Orlo. Then the conversation closes, everyone is
moved to his house, and it opens again there on `AtHome_1` — all by itself, with nothing for the
player to click.

> **The game can only stage a conversation as it begins**, so a `Location` on a line of dialogue
> quietly makes that line the *start of a new conversation*. Two things follow from that:
>
> - **The line before it ends the conversation it is in.** Its wording is a link the player never
>   reads, so put anything worth saying in the line itself, not in the link.
> - **A located line has no task tracker entry of its own.** The `Root` or `SubQuest` description is
>   what the player keeps reading while it plays.

---

## Finding the name you want

Load a save, walk to the spot, and press:

| Key | Does what |
|---|---|
| **F9** | Lists the nearest usable locations, already written as `<!--Location:...-->` lines |
| **F10** | Lists every location a tale can use, alphabetically |

Both are ordinary hotkeys and can be rebound in the game's controls screen.

F9 is the one to reach for. It only lists places a tale can actually name, sorted by how close they
are, so you can stand where you want the conversation and copy the top line:

```
=== Nearest locations ===
  4.2m  <!--Location:Orlo Proudfoot's Home-->
  18.7m <!--Location:Orlo's Postbox-->
```

### Some names to get you started

| Name | Where |
|---|---|
| `Orlo Proudfoot's Home` | Orlo's house |
| `Delphinium Underhill's Home` | Delphinium's house |
| `Fosco and Nora Burrow's Home` | Nora and Fosco's place |
| `Old Noakes' Home` | Old Noakes' house |
| `Marigold's Home` | Marigold Potts' house |
| `Sandyman's Home` | Sandyman's house |
| `Willow and Daisy Took's Home` | The Took house |
| `Nefi's Forge` | The forge |
| `Green Dragon` · `Ivy Bush` | The two inns |
| `General Store` · `Town Center` · `Town(Village) Hall` | Around the village |
| `Central Pond` · `Ruby's Pond` · `Forest Glade` · `Secret Swamp` | Out in the world |
| `Stone Bridge` · `Three-Farthing Stone` · `Sheep Hill` · `Docks` | Landmarks |
| `Mooma's Island` · `East Road` · `South Hilltop` · `Forest` | Further afield |

Most characters also have a `<Name>'s Spawn Location` — `Rosie Cotton's Spawn Location`,
`Willow Took's Spawn Location`, and so on. Those are the exact spot a character stands, so they're
more precise than the house.

### How names are matched

Capitalisation, spaces and punctuation are all ignored. These are the same location:

```twee
<!--Location:Orlo Proudfoot's Home-->
<!--Location:OrloProudfootsHome-->
<!--Location:orlo_proudfoots_home-->
```

Handy, because several of the game's own names have apostrophes in awkward places.

---

## Which passages accept it

| Instruction | Works on |
|---|---|
| `<!--Location:...-->` | `Prompt`, `Dialogue`, `Exit` |

On any other passage it's ignored. A `Prompt` without a `Location` happens wherever the characters
already are, which is usually what you want.

---

## Examples

**Example 1 — a conversation that happens at someone's house.** The first conversation happens
wherever you meet Orlo; the second, which he unlocks by inviting you round, is staged at his home.

```twee
:: Prompt HelloOrlo
[[Say hello to Orlo->Dialogue Hello_1]]

:: Prompt AtOrlosHouse
[[Take Orlo up on the invitation->Dialogue AtHome_1]]
<!--Location:Orlo Proudfoot's Home-->
```

**Example 2 — meeting someone away from home.** The location doesn't have to be a house.

```twee
:: Prompt FindNora
[[Tell Nora that Fosco is worried->Dialogue Nora_1]]

<!--Location:Ruby's Pond-->
```

**Example 3 — walking there together.** From `HaveTeaWithOrlo.twee`: you agree to go, and the tale
takes you both, mid-conversation.

```twee
:: Dialogue AtOrlosHouse
Orlo: Fantastic! I'm parched!

[[Lets go!->Dialogue AtHome_1]]

:: Dialogue AtHome_1
Orlo: Thank you for coming over, $player!

<!--Location:Orlo Proudfoot's Home-->
```

---

## If a conversation doesn't move anyone

**The log says the location `does not exist`.**
The name is wrong. Press **F10** for the full list, or stand where you want it and press **F9**. The
message names exactly what your file asked for.

**The name is right, but nobody moves and the log says nothing.**
That part of the map wasn't loaded yet. Staging only works for locations the game currently has in
memory: the tale keeps trying and stages the conversation once that part of the map is loaded, so a
conversation started before then happens where you are. Nothing is logged while it waits.

**The player moves but a character doesn't.**
Characters are brought along by having a line somewhere in the conversation. If a name isn't
recognised it silently becomes the player, so that character never appears. See
[NpcNames.md](NpcNames.md).

**A place you can see in game isn't in the F9 list.**
Not every location is linked to something a tale can name — that link is optional in the game's
data. If it isn't listed, a tale can't use it.

---

## What isn't supported yet

**Your own coordinates.** Only places the game has already named.

**Quest markers on the map.** A tale can't yet put a pin on the player's map.

**Staging a character who never speaks.** Everyone with a line is brought along, but a silent
character can't be added to the scene.

---

<details>
<summary>Under the hood (for the technically curious)</summary>

`DialogueManager.BaseDialogueHandle` resolves a location once, when a conversation starts, from the
dialogue object that was started. Its first and primary route is a `DialogueLocation` MonoBehaviour
registered against that dialogue's id via `DialogueManager.AddLocator(id, location)` — this is what
the shipped game uses. (Its second route, the Articy `DialogueLocation` feature, is present on 219
shipped dialogues and populated on **none** of them.)

So `TaleManager.StageDialogueAt` creates a `DialogueLocation` at the map location and registers it
against the *container's* id, with `m_ReturnToPreviousLocationOnCompleted = false` so the move
sticks. The game then warps the player, positions the NPC speakers and frames the shot.

The key has to be a container — the id `BaseDialogueHandle` is built with — and it is read exactly
once, in `DecideWhatDialogueBlockingToUse()` during `SetupAndStartDialogue`. Nothing re-reads it as
the conversation advances, which is why a `Location` on a line of dialogue has to build a container
of its own: `ArticyPackageLoader` wraps that line in a `QuestDialogueForced`, which the game starts
by itself the frame its quest activates (`m_ForcedQueue` outranks the dialogue stack in
`GetBestDialogue()`). Chaining containers this way is what the shipped game does — 22 of its own
container-to-container edges do exactly this, and one guided-tour tale strings ten together.

The cast that gets moved is the container's `DialogueSpeakers` list, frozen when the handle is
constructed, which is why `CollectSpeakers` gathers everyone who speaks anywhere in the conversation
rather than just the NPC it hangs off.

The timing comes from the game's own quest extension point. `TotS.Quests.QuestBehaviour` is a
MonoBehaviour that binds to any node carrying a `QuestElement` feature — which every passage
produces — registers as an `IQuestClient` on enable, and calls `DoActivated` when that node's quest
activates, and `DoDeactivated` when it finishes. `TaleBehaviour` overrides both. No Harmony patch,
and the effect runs inside the quest flow. It is where any tale effect belongs —
[`<!--WalkTo:-->`](WalkTo.md) is the first to use it.

Locations entities have opaque technical names (`Ntt_0293A560`); the usable name is
`Template.LocationProperties.LocationDisplayNameValue`. `GetArticyLocations` walks
`ArticyDatabase.Instance.mPackages` to collect them, and registers both that name and a
letters-and-digits-only form. `WorldSystemIdentifier.IsMatch(articyId)` maps an entity to the object
actually placed in the world.

Source: `Scripts/TaleManager/TaleBehaviour.cs`, `Scripts/TaleManager/TaleManager_Locations.cs`.

</details>
