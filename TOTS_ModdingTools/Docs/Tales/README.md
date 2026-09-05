# Custom Tales

Tales — quests and the conversations in them — are written as `.twee` files, the format used by
[Twine](https://twinery.org). Put one anywhere inside `BepInEx/plugins/` and the game will load it
when it starts.

**New to this? Start with [DialogueTypes.md](DialogueTypes.md).** It walks through what a tale file
looks like and the five kinds of passage you build one from.

The rest of these pages are lists to look things up in:

| Page | Look here for |
|---|---|
| [DialogueTypes.md](DialogueTypes.md) | How a tale file is put together, and the five passage types |
| [NpcNames.md](NpcNames.md) | Which characters you can write dialogue for, and how to spell their names |
| `Locations.md` | Locations *(coming)* |
| [Emotes.md](Emotes.md) | Every animation you can give a line |
| [CameraShots.md](CameraShots.md) | Every camera angle you can give a line |

Example tales live in `BepInEx/plugins/ModdingTools/Examples/Tales/`. Files in the `Examples` folder
are deliberately **not** loaded by the game — copy one somewhere else in `plugins/` to try it.
