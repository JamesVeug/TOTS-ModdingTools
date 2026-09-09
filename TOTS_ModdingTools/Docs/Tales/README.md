# Custom Tales

Tales — quests and the conversations in them — are written as `.twee` files, the format used by
[Twine](https://twinery.org). Put one anywhere inside `BepInEx/plugins/` and the game will load it
when it starts.

**New to this? Start with [DialogueTypes.md](DialogueTypes.md).** It walks through what a tale file
looks like and the six kinds of passage you build one from.

The rest of these pages are lists to look things up in:

| Page | Look here for |
|---|---|
| [DialogueTypes.md](DialogueTypes.md) | How a tale file is put together, and the six passage types |
| [NpcNames.md](NpcNames.md) | Which characters you can write dialogue for, and how to spell their names |
| [Locations.md](Locations.md) | Named places, and holding a conversation at one |
| [WalkTo.md](WalkTo.md) | Sending a character somewhere while a tale is waiting |
| [Emotes.md](Emotes.md) | Every animation you can give a line |
| [CameraShots.md](CameraShots.md) | Every camera angle you can give a line |
| [Twine.md](Twine.md) | Twine itself — the editor, and what a `.twee` file is |

## Example tales

These live in `BepInEx/plugins/ModdingTools/Examples/Tales/`. Files in the `Examples` folder are
deliberately **not** loaded by the game — copy one somewhere else in `plugins/` to try it.

| Tale | Shows off |
|---|---|
| `HaveTeaWithOrlo.twee` | A conversation that unlocks a second one, walking somewhere partway through it, and an NPC handing over items |
| `ACupOfSomething.twee` | A `Root` going straight to a `Prompt`, three endings, the player speaking for themselves |
| `ANeighbourlyFavour.twee` | Two `SubQuest` stages in sequence, two `Prompt`s on two different characters, a character walking somewhere to wait for you |
| `SparksAtTheForge.twee` | Three characters in one conversation, character-specific emotes, a wide range of camera shots |

Between them they use every passage type, every camera shot, and a good spread of emotes — so if
you want to see how something is written, one of them is doing it.
