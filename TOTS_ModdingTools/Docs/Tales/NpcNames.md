# NPC Names

Every line of dialogue starts with who's saying it:

```twee
Orlo: Why hullo there, $player!
```

Everything before the first `:` is the **speaker name**. This page lists the names the game
recognises.

The same names are used in a `Prompt` passage, where the speaker decides **which NPC your tale is
attached to** — the character the player has to walk up to and talk to.

---

## Names you can use

Most characters answer to a short name as well as their full one. Any spelling in the **Write** column
works and means the same character.

| Character | Write | 
|---|---|
| The player | `You` · `Player` · `Me` |
| Orlo Proudfoot | `Orlo` · `OrloProudfoot` |
| Gandalf | `Gandalf` |
| Lady Buttercup | `Buttercup` · `LadyButtercup` |
| Delphinium Brandybuck | `Delphi` · `Delphy` · `Delphinium` · `DelphiniumBrandybuck` |
| Nora Burrows | `Nora` · `NoraBurrows` |
| Fosco Burrows | `Fosco` · `FoscoBurrows` |
| Marigold Potts | `Marigold` · `MarigoldPotts` |
| Old Noakes | `Noakes` · `OldNoakes` |
| Nefi | `Nefi` |
| Willow Took | `Willow` · `WillowTook` |
| Hobson Hornblower | `Hobson` · `HobsonHornblower` |
| Farmer Cotton | `Farmer` · `FarmerCotton` |
| Daisy Took | `Daisy` · `DaisyTook` |
| Lily Cotton | `Lily` · `LilyCotton` |
| Young Tom Cotton | `Tom` · `TomCotton` · `YoungTomCotton` |
| Rosie Cotton | `Rosie` · `RosieCotton` |
| Sandyman | `Sandyman` |
| The Assessor | `Assessor` |
| Ladle | `Ladle` |

**Capitalisation and spaces don't matter.** `Orlo`, `orlo`, `ORLO` and `Orlo Proudfoot` are all the
same character. Write them however reads best to you — the examples here use ordinary capitalisation.

> **Watch out for the Cottons.** There are four of them and the short names are not interchangeable.
> `Farmer` is Farmer Cotton, `Tom` is Young Tom, `Lily` is Lily and `Rosie` is Rosie. There is no
> plain `Cotton`.

---

## Writing a line for each character

Any of these works as the first line of a `Dialogue` or `Exit` passage:

```twee
You: I was just passing through.
Orlo: Why hullo there, $player!
Gandalf: A wizard is never late, my dear hobbit.
Buttercup: Mooo.
Delphi: Oh, you simply must hear this.
Nora: Down by the old mill, mostly.
Fosco: Nora'll know. She always knows.
Marigold: Fresh from the garden, that.
Noakes: In my day we did it properly.
Nefi: Now that's a fine bit of ironwork.
Willow: I've been reading about that, actually.
Hobson: Careful now, it's still hot.
Farmer: Long day in the fields, that was.
Daisy: Have you seen what Willow's done?
Lily: Mind the step, dear.
Tom: I'll race you to the bottom of the hill.
Rosie: There's a pot on if you want one.
Sandyman: Hmph.
Assessor: Everything appears to be in order.
Ladle: Woof!
```

---

## The player

`You`, `Player` and `Me` all mean the player character. They're interchangeable — pick whichever
reads best in your file.

**Example 1 — the player replying**

```twee
:: Dialogue Reply_1
You: I've never seen a mushroom that colour.

[[Ask what it's for->Dialogue Mushroom_Why]]
```

**Example 2 — the player's own name in the text.** Write `$player` and it becomes whatever the
player called themselves. It works in anyone's dialogue, including their own.

```twee
:: Dialogue Hello_1
Orlo: Why hullo there, $player!

[[Hello, Orlo! Lovely day, isn't it?->Exit Farewell]]
```

---

## Choosing which NPC a tale belongs to

**Whoever speaks first in a conversation is the character the player has to talk to to start it.**
There is nothing to write on the `Prompt` itself — it has no speaker. The wording of the link out of
it is what the player clicks: an action, not spoken words.

**Example 1 — a tale that belongs to Orlo,** because Orlo speaks the first line

```twee
:: Prompt HelloOrlo
[[Say hello to Orlo->Dialogue Hello_1]]

:: Dialogue Hello_1
Orlo: Why hullo there, $player!
```

**Example 2 — the same tale, but it's Nora the player has to find**

```twee
:: Prompt AskAboutMushrooms
[[Ask Nora about the mushrooms->Dialogue Mushroom_Where]]

:: Dialogue Mushroom_Where
Nora: Down by the old mill, mostly.
```

The prompt only ever appears on that one character. If you want two characters to be able to start
the same story, you need two `Prompt` passages.

> If a conversation opens with the **player** speaking, there is no NPC to hang the prompt on and
> nobody offers it. Open with the NPC's line, and give the player their reply as the link.

---

## Two characters in one conversation

There's nothing to set up — just change the name at the start of each line. Passages alternate as
often as you like.

**Example 1 — a back-and-forth**

```twee
:: Dialogue Mushroom_1
Nora: Down by the old mill, mostly.
<!--Emote:Point-->

:: Dialogue Mushroom_2
You: I'll head there now.
<!--Emote:Agree-->

:: Exit Mushroom_3
Nora: Bless you. I'll put the kettle on.
<!--Emote:Delight-->
```

**Example 2 — a third character joining in.** A tale started by talking to Fosco can still have
Nora speak in it. Everyone who speaks anywhere in the conversation is brought along automatically —
you don't have to declare the cast anywhere.

```twee
:: Prompt AskFosco
[[Ask Fosco where Nora went->Dialogue Fosco_1]]

:: Dialogue Fosco_1
Fosco: Down by the mill, I'd wager.

[[I'll go and see.->Dialogue Nora_1]]

:: Dialogue Nora_1
Nora: Took you long enough!

[[Sorry, Nora.->Exit Done]]
```

---

## Who stands where

The game has a fixed set of places to stand in a conversation: the player in one, and the NPCs in
the rest. It fills them in the order the characters speak, so the first NPC to say anything gets the
place nearest the player.

`<!--Standing:-->` on the `Prompt` overrides that. Name the NPCs in the order you want them placed:

```twee
:: Prompt AskNefi
[[Ask Nefi what she's making->Dialogue Forge_Opening]]

<!--Location:Nefi's Forge-->
<!--Standing:Nefi,Farmer Cotton-->
```

Anyone you don't name keeps their speaking order behind the ones you do. There's no need to write it
at all for a conversation with one NPC in it — there's only one place for them to go.

> **The first place is the one the camera is built around.** Every camera shot is framed on the
> player and the NPC nearest them; the places further out are off to the side, and a shot can easily
> end up looking at a spot the third character isn't standing in. So put the character who does most
> of the talking first, and prefer `Two_Shot` or a wide shot for lines spoken by the ones behind
> them.
>
> There is room for five NPCs, which is more than a readable conversation wants. Go over it and the
> extras are dropped in the middle of the scene where nothing is looking; the log says so:
>
> ```
> Tale 'X' has 6 NPCs speaking in one conversation, but the game only has somewhere to stand for 5.
> ```

The player is always placed first and can't be moved, so naming `You` here does nothing.

---

## If a character says the wrong line

A name the game doesn't recognise **doesn't stop the tale loading**. It quietly becomes the player
instead. So the usual symptoms are:

- The wrong character speaks a line.
- A `Prompt` never appears on any NPC, because it got attached to the player.

Check the BepInEx log for a line reading:

```
Could not find speaker: 'norra'. Defaulting to Player.
```

The name in quotes is what your file asked for, lowercased with spaces removed. Compare it against
the table above.

**Every line needs a colon.** A line with no `:` in it is treated as more of the *previous*
speaker's words, not a new speaker:

```twee
Nora: Down by the old mill, mostly.
Mind the nettles on the way.
```

That's Nora saying both lines — which is usually what you want. But it also means a missing colon
silently merges two characters' lines together.

---

<details>
<summary>Under the hood (for the technically curious)</summary>

Speakers are resolved by `ArticyPackageLoader.GetSpeakerIDFromMessage`. The text before the first
`:` has `$` and spaces stripped and is lowercased, then matched against a hard-coded `switch`; the
result is an Articy object ID from the constants at the top of `TaleManager.cs`. No match logs a
warning and returns `TaleManager.Player`.

`$You` is accepted as a speaker because the `$` is stripped — it's not the variable substitution,
which only handles `$player` in message text.

`TaleManager.cs` also defines IDs for `VisitingHealer` and `NPC_00`–`NPC_03` which have **no
matching case** in the switch, so they can't currently be used from a `.twee` file. `UNKNOWN` and
`Player` share the same ID.

The `TaleManager.NPCNameToID` dictionary is populated from the `NPC_`-prefixed fields only (four
entries) and isn't consulted by the twee pipeline at all.

</details>
