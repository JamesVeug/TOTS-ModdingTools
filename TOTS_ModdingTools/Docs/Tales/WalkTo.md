# Walking a character somewhere

A `Location` line says where a *conversation* happens. A `WalkTo` line says where a *character* is
while the tale is waiting for the player to get there.

```twee
:: Prompt FindNora
[[Tell Nora that Fosco is worried->Dialogue Nora_1]]

<!--Location:Ruby's Pond-->
<!--WalkTo:Nora Burrows->Ruby's Pond-->
```

The arrow reads the way a Twine link does: **the character on the left walks to the place on the
right**. As soon as the tale reaches that step, Nora leaves whatever she was doing and walks down to
the pond. She waits there for as long as the step is unfinished, and goes back to her normal day
once it's done.

Without the `WalkTo` line, Nora carries on standing in her shop and only appears at the pond at the
instant the conversation starts — so a player who walks down there looking for her finds nobody.

> **`Location` and `WalkTo` do different jobs and are often both worth having.** `WalkTo` puts the
> character there *beforehand*, so the player can find them. `Location` guarantees the conversation
> is staged there whenever and however it starts. Use `WalkTo` on its own if the player has to seek
> the character out; add `Location` as well if the scene must look right regardless.

---

## Which passages accept it

| Instruction | Works on |
|---|---|
| `<!--WalkTo:...-->` | `Root`, `SubQuest`, `Prompt` |

Those are the three passage types the game tracks as a step of a tale, and a walk lasts exactly as
long as its step. On a `Dialogue`, an `Exit` or a `Reward` the line does nothing and the log says so.

Which of the three you choose decides **how early** the character sets off:

| Put it on | The character sets off |
|---|---|
| `Root` | The moment the tale begins, and stays for the whole tale |
| `SubQuest` | When that stage of the tale begins |
| `Prompt` | When that particular conversation becomes available |

If you want somebody in place before the player is told to go and find them, put it on the `Root` or
the `SubQuest` — not on the `Prompt` the player has yet to reach.

---

## Naming the character and the place

The character is written the same way as a speaker, so anything that works at the start of a line of
dialogue works here — `Nora` and `Nora Burrows` are the same person. See
[NpcNames.md](NpcNames.md).

The place is written the same way as a `Location`, so capitalisation, spaces and punctuation are all
ignored, and **F9** and **F10** in game will list the names you can use. See
[Locations.md](Locations.md).

```twee
<!--WalkTo:Nora->Ruby's Pond-->
<!--WalkTo:Nora Burrows->rubys_pond-->
```

Both of those say the same thing.

---

## Examples

**Example 1 — someone is waiting for you somewhere.** Fosco tells you Nora is at the pond, and she
actually is, because the `SubQuest` sent her there when the tale began.

```twee
:: SubQuest AskAround
[[AutoStart->Prompt AskFosco]]
[[AutoStart->Prompt FindNora]]

<!--WalkTo:Nora Burrows->Ruby's Pond-->
```

**Example 2 — a character who moves partway through.** Nefi is at the forge for the first stage and
down at the docks for the second.

```twee
:: SubQuest AtTheForge
[[AutoStart->Prompt AskNefi]]

<!--WalkTo:Nefi->Nefi's Forge-->


:: SubQuest DownAtTheDocks
[[AutoStart->Prompt MeetNefi]]

<!--WalkTo:Nefi->Docks-->
```

**Example 3 — two characters gathering in one place.** Repeat the line; each one names its own
character.

```twee
:: SubQuest TheMeeting
[[AutoStart->Prompt Gathering]]

<!--WalkTo:Marigold Potts->Town Center-->
<!--WalkTo:Hobson Hornblower->Town Center-->
```

---

## If a character doesn't move

**The log says the place `is not a place`.**
The name is wrong. Press **F10** in game for the full list, or stand where you want them and press
**F9**. The message names exactly what your file asked for.

**The log says `does not say where to`.**
The arrow is missing. It has to be `->`, between the name and the place:
`<!--WalkTo:Nora Burrows->Ruby's Pond-->`.

**The log says the directive `does nothing there`.**
It's on a `Dialogue`, an `Exit` or a `Reward`. Move it to the `Root`, `SubQuest` or `Prompt` whose
step the walk belongs to.

**The log says the tale asks `the player to walk somewhere`.**
The character's name wasn't recognised, so it became the player. Check the spelling against
[NpcNames.md](NpcNames.md).

**Nothing in the log at all, and the character stays put.**
The tale hasn't reached that step yet. A walk starts when its step does — look for
`Tale node activated:` in the log, then `Tale walk:` just after it.

**The character sets off but takes a very long time.**
That's a real walk across a real map. If nobody is nearby to watch, the game moves them the rest of
the way by itself after a few seconds.

---

## What isn't supported yet

**A character the game doesn't know by name.** Only the villagers listed in
[NpcNames.md](NpcNames.md) can be sent anywhere.

**Choosing what they do once they arrive.** They walk over and wait. You can't yet have them fish,
sweep, or sit down.

**A walk that outlives its step.** When the step finishes, the character goes back to their
schedule. To keep somebody somewhere for longer, put the line on a `SubQuest` or `Root` that stays
unfinished for as long as you need.

---

<details>
<summary>Under the hood (for the technically curious)</summary>

Where an NPC stands is decided by the game's scenario pipeline, not by anything a tale can write
directly. `NPCManager.NPCScenarioEvaluator` keeps a registry of `IScenario` objects per character,
picks the highest-valued one, and calls `Start(NPCActivityRunner)` on it; that scenario then runs
travel activities on the character's runner. A daily schedule is simply the lowest-valued
participant in that contest, so outranking one needs no patch — just a scenario worth more.

`TaleWalkScenario` is that scenario. It reports `ScenarioConstants.kMinQuestScenarioValue` (1000):
above the character's schedule, below dialogue (4000), shared meals and hiding — which is what lets
a `Location` on the same passage still stage the conversation when it starts. `ShouldSpawnNPC()`
returns true, so a character sitting in `NPCPool` is brought into existence to do the walking. On
`Start` it runs a single `TravelToLocationActivity` in `MoveToLocation.TravelMode.Walk`, with the
game's own warp-after-unseen and warp-after-pathing timeouts so nobody is ever stranded halfway
across the map. When the travel finishes the scenario deliberately does **not** end — staying active
and top-valued is what keeps the character standing there instead of drifting back.

The one real constraint is the layer. `NPCScenarioEvaluator.ScenarioHasValidLayer` rejects any
scenario whose `LayerIdentifier` is not listed in that character's `LayerConfig`, and a `LayerConfig`
is a Unity asset a mod cannot add to. So `TaleManager_Walks.StartWalk` borrows the layer of whatever
the character is doing right now (`NPCManager.GetActiveScenario(id).Layer`) — it passed the same
test a moment ago. That doubles as the readiness check: a character who has not spawned yet has no
layer to lend, and the walk is retried from `TaleManager.Tick()` until they have.

The timing comes from the game's own quest extension point. `TotS.Quests.QuestBehaviour` binds to
any node carrying a `QuestElement` feature — which every passage produces — and raises `DoActivated`
and `DoDeactivated` as its quest starts and finishes. `TaleBehaviour` overrides both, which is what
brackets a walk to its step. No Harmony patch, and the effect runs inside the quest flow.

Two routes were considered and rejected. `NPCManager.WarpNPC` teleports with no scenario behind it,
so the character's running schedule walks them straight back. The Articy `ScheduleOverride` feature
looks made for this, but it is populated on none of the 129 shipped prompts that carry it, and its
only consumer never moves anybody.

Source: `Scripts/TaleManager/TaleWalkScenario.cs`, `Scripts/TaleManager/TaleManager_Walks.cs`,
`Scripts/TaleManager/TaleBehaviour.cs`.

</details>
