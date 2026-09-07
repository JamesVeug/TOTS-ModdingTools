# Twine and the `.twee` Format

This page is about **Twine itself** — the editor, how a story runs, and what a `.twee` file is. It
describes nothing game-specific: everything here is true of any Twine story, and can be checked
against the official sources listed at the bottom.

Read it if you want to know what the tool in front of you is actually doing, or if you're writing
something that has to read or write `.twee` files.

---

## The two halves of Twine

This is the one idea that explains everything else. Twine is two separate things bolted together, and
they know very different amounts about your story.

| | The **editor** | The **story format** |
|---|---|---|
| What it is | The app with the story map | A bundle of HTML/CSS/JS baked into your published story |
| What it knows | Passages, names, tags, positions, and the `[[...]]` link syntax | Everything else |
| What it does | Lets you write and arrange passages, draws arrows between them | Renders passage text at play time, runs the logic |
| Examples | Twine 2.x | Harlowe, SugarCube, Chapbook, Snowman |

Conditions, variables, animations, images, sound, styling — **none of that is Twine**. It all belongs
to the story format. The editor passes your passage text through untouched and lets the format decide
what it means.

Two consequences worth remembering:

- Ask "how do I do an if-statement in Twine?" and there's no answer. The answer depends on whether
  you're using Harlowe (`(if:)`) or SugarCube (`<<if>>`).
- The editor can't see logic. If a passage jumps somewhere using format code rather than a plain
  link, the story map draws no arrow for it — unless the format supplies a reference parser, see
  [Extending the editor](#extending-the-editor).

The default format is **Harlowe**. **SugarCube** is the other one you'll meet most; it's more
programmer-shaped. This page covers both where they differ.

---

## Passages: the nodes

A Twine story is a bag of passages. Each is a card on the story map, and carries:

| Part | Notes |
|---|---|
| **Name** | Unique within the story. This is also its address — links target it by name. |
| **Tags** | Any number, space-separated. Mostly for your own organisation. |
| **Text** | The body. Rendered by the story format when played. |
| **Position** | `x,y` on the story map. Purely visual. |
| **Size** | Card size on the map. Purely visual. |
| **`pid`** | A numeric id, only used in published HTML. Not stable — don't rely on it. |

### Names are stricter than they look

Passage names are **case-sensitive**: `A passage` and `A PASSAGE` are two unrelated passages, and a
link to one won't find the other.

They're also **whitespace-significant**. `Hello` and `Hello ` (trailing space) are, again, two
unrelated passages. This trips people up often enough that Twine renders leading and trailing spaces
in the passage editor as a visible `␣` symbol so you can spot them. The symbol is an editor display
only — it isn't part of the name and doesn't appear when the story is played.

Generally: don't give two passages names that differ only by spaces or case.

### Empty passages

An empty passage is one you haven't written anything in. They show on the map as translucent cards
with a dotted border.

Twine creates them for you: type a link to a name that doesn't exist yet, wait a moment, and the
passage appears. Delete the link again and Twine deletes the passage it made — **unless** any of
these are true, in which case it's kept:

- something else links to it,
- it has any tags,
- it's been resized from the default,
- it's the start passage.

### The start passage

Exactly one passage is where the story begins. It's drawn on the map with a green rocket icon
attached (the idea being that's where the story lifts off). Change it by selecting another passage and
choosing **Start Story Here**, from either the Passage toolbar tab or the passage edit dialog.

### Tags

Tags don't normally change how a passage behaves — but story formats can read them, so in practice
they're the standard place to hang metadata. A format might, for example, restyle the screen for any
passage tagged `night`.

In the editor, Twine auto-assigns a colour when you create a tag. A coloured tag shows as a stripe
across the top of the passage card, and down the left of the passage edit dialog's title bar. You can
recolour or de-colour it from **Story → Passage Tags**, which is also where you rename tags.

There's a display preference for the map: show tags **as colours** (default — just the stripe) or
**as names** (the tag names printed on the card, as many as fit).

Two tags are special and are handled by the format, not the editor:

| Tag | Meaning |
|---|---|
| `script` | The passage body is JavaScript |
| `stylesheet` | The passage body is CSS |

---

## Links: the transitions

Links are the one piece of story syntax **shared by every story format**, which is why the editor can
understand them. There are four forms:

| Form | Player sees | Goes to |
|---|---|---|
| `[[Cellar]]` | Cellar | Cellar |
| `[[Go down->Cellar]]` | Go down | Cellar |
| `[[Cellar<-Go down]]` | Go down | Cellar |
| `[[Go down\|Cellar]]` | Go down | Cellar |

The arrow forms are mirror images of each other — the arrow always points **at the passage**. The pipe
form always has the target on the **right**.

If a name contains an arrow, the rule is that the **rightmost** `->` or the **leftmost** `<-` is the
separator. So `[[A->B->C]]` links to a passage called `C` with the text `A->B`.

### What the story map draws

| Drawing | Means |
|---|---|
| Solid line with an arrow | A link |
| Circular arrow | The passage links to itself |
| Red line ending in a 'no entry' symbol | **Broken link** — no passage of that name exists |
| Dashed line with an arrow | A *reference*, supplied by the story format (e.g. one passage embedding another) |

### Renaming

Rename a passage and Twine rewrites every `[[...]]` link that pointed at it. This is the main reason
to use plain links where you can.

It does **not** rewrite references inside format code. A `<<goto "Old Name">>` or a passage name in a
string variable will silently keep pointing at a name that no longer exists.

### Going somewhere without a link

Formats provide their own navigation, invisible to the editor:

```
<<goto "Cellar">>                   SugarCube
(link-goto: "Go down", "Cellar")    Harlowe
```

SugarCube also has **setter links**, which run an assignment at the moment the link is clicked:

```
[[Go down|Cellar][$lampLit to true]]
```

The setter is evaluated late — when the link is clicked, not when the passage renders.

### While you're typing

Twine watches the passage editor as you write. Start typing `[[` and it offers a completion list of
existing passage names; click one to accept, or keep typing to dismiss it. Finish a link to a name
that doesn't exist and it creates that passage for you after a short delay.

---

## How a story actually runs

1. The published story loads and the story format takes over.
2. The format renders the **start passage**: it parses the passage text, runs any macros, and puts the
   result on screen.
3. The player clicks a link.
4. The format works out the target passage name, updates the story state, and renders that passage.
5. Repeat from 3.

Everything interesting happens in step 2. What the player sees is never the raw passage text — it's
whatever the format produced from it, which is why the same text under Harlowe and under SugarCube can
produce completely different output.

---

## Animations and display transitions

"Transition" means two different things in Twine, and it's worth keeping them apart:

- moving from one passage to another (covered above — that's links), and
- the **visual effect** as text appears or leaves, which is what this section is about.

### Harlowe

`(transition:)`, usually written as its alias `(t8n:)`, attaches to a hook and animates it as it
appears. Capitalisation and hyphens are ignored in the names.

```
(t8n: "pulse")[Gleep!]
```

The full list of built-in transitions:

| Name | Effect |
|---|---|
| `instant` | Appears instantly |
| `dissolve` / `fade` | Gently fades in |
| `flicker` | Roughly flickers in — don't pair with a long time |
| `shudder` | Appears instantly while shaking side to side |
| `rumble` | Appears instantly while shaking up and down |
| `pulse` | Appears instantly while pulsating rapidly |
| `zoom` | Scales up from the mouse pointer |
| `blur` | Appears out of a blur |
| `slide-left` / `slide-right` / `slide-up` / `slide-down` | Slides in from the opposite side |
| `fade-left` / `fade-right` / `fade-up` / `fade-down` | Fades in while sliding that way |

All of them run for **0.8 seconds** unless you add `(transition-time:)` / `(t8n-time:)`.
`(t8n-delay:)` postpones the start. You can't add two `(t8n:)` changers together to combine effects.

For the *passage* fade-out and fade-in around a link, use `(transition-depart:)` / `(t8n-depart:)` and
`(transition-arrive:)` / `(t8n-arrive:)` — they take the same names as above. Attaching a plain
`(t8n:)` to a link is an error.

```
(t8n-depart: "dissolve")[[Next morning]]
(enchant: ?Link, (t8n-depart: "dissolve"))
```

That second form, in a `header`- or `footer`-tagged passage, applies the effect to every link in the
story.

`(text-style:)` is the related macro for static styling, and unlike transitions these *can* be
combined. It accepts: `none`, `bold`, `italic`, `underline`, `double-underline`, `wavy-underline`,
`strike`, `double-strike`, `wavy-strike`, `superscript`, `subscript`, `blink`, `shudder`, `mark`,
`condense`, `expand`, `outline`, `shadow`, `emboss`, `smear`, `blur`, `blurrier`, `mirror`,
`upside-down`, `tall`, `flat`, `fade-in-out`, `rumble`, `sway`, `buoy`, `fidget`.

### SugarCube

SugarCube has no equivalent macro-driven transition library — passage transitions are done with CSS.
What it does have is `<<timed>>`, for revealing text on a delay, with an optional transition keyword:

```
I want to go to…<<timed 5s t8n>> WONDERLAND!<</timed>>

<<timed 2s>>Hi! Ho!
<<next>>Hi! Ho!
<<next>>It's off to work we go!
<</timed>>
```

Delays are CSS time values (`5s`, `500ms`); the minimum is 40ms. Navigating to another passage cancels
every pending timed execution.

---

## What else a passage can carry

All format-specific. Side by side:

| | Harlowe | SugarCube |
|---|---|---|
| Story variable | `$gold` | `$gold` |
| Temporary variable | `_count` | `_count` |
| Assign | `(set: $gold to 5)` / `(put: 5 into $gold)` | `<<set $gold to 5>>` |
| Run code | — | `<<run …>>` |
| Print | `(print: $gold)` or just `$gold` | `<<print $gold>>`, `<<= $gold>>`, `<<- $gold>>` |
| Condition | `(if: $gold > 3)[…]` | `<<if $gold > 3>>…<</if>>` |
| Else | `(else-if: …)[…]` / `(else:)[…]` | `<<elseif …>>` / `<<else>>` |
| Embed a passage | `(display: "Intro")` | `<<include "Intro">>` |
| Jump | `(link-goto: "Go", "Cellar")` | `<<goto "Cellar">>` |
| Image | raw HTML `<img>` | `[img[picture.png]]` |
| Audio | none built in — raw HTML/JS | `<<cacheaudio>>` then `<<audio>>` |
| Bold | `''text''` | `''text''` |
| Italic | `//text//` | `//text//` |
| Strikethrough | `~~text~~` | `==text==` |
| Underline | `(text-style: "underline")[…]` | `__text__` |
| Monospace | — | `{{{text}}}` |
| Superscript | `text^^2^^` | — |

The two variable sigils mean the same thing in both formats: `$` variables are part of the
save/history and persist for the playthrough, `_` variables don't and vanish when the passage ends.

### Argument shapes

The two formats disagree about how a macro takes arguments, and this is the biggest source of
copy-paste failures between them.

**Harlowe** macros are `(name: arg, arg)` and return a value or a *changer*. Content they act on goes
in an attached **hook** — square brackets immediately after:

```
(if: $gold > 3)[You can afford it.]
(text-style: "italic", "emboss")[Richard Donahue, King for Hire]
```

Hooks can be named, which lets other macros reach them later:

```
[text]<name|      |name>[text]      (click: ?name)[…]
```

Built-in hook names include `?Page`, `?Passage`, `?Sidebar` and `?Link`.

**SugarCube** macros are `<<name args>>`, and container macros have a closing tag:

```
<<if $gold > 3>>You can afford it.<</if>>
```

Its arguments are TwineScript expressions, which is close enough to JavaScript that most JS
expressions work.

### Images

```
[img[picture.png]]                                   SugarCube: plain image
[img[picture.png][Cellar]]                           image that acts as a link
[img[Tooltip|picture.png][Cellar]]                   with a title
[img[Tooltip|picture.png][Cellar][$seen to true]]    …and a setter
```

Harlowe has no image markup. HTML tags pass straight through its parser, so you write `<img>`
yourself.

### Audio

SugarCube needs the track registered once, then controlled by id:

```
<<cacheaudio "rain" "sounds/rain.ogg">>
<<audio "rain" loop volume 0.5 play>>
<<audio "rain" fadeout>>
```

Actions include `play`, `pause`, `stop`, `loop`, `volume`, `fadein`, `fadeout`, `fadeto`,
`fadeoverto`, and `goto` (move to a passage when the track ends).

The Harlowe 3.3.8 manual contains **no audio macros at all** — not one mention. Audio in Harlowe means
raw HTML `<audio>` elements or your own JavaScript.

### Special passages

Named passages the format treats specially. SugarCube's `StoryInit`, for instance, runs once at
startup and is where you initialise variables. Each format has its own set — check its manual.

---

## Comments

Here's the surprise: **the Twee 3 specification defines no comment syntax whatsoever.** There is no
such thing as "a Twee comment". Commenting is a story-format feature, so what works depends on the
format.

| Syntax | Harlowe | SugarCube |
|---|---|---|
| `<!-- HTML comment -->` | yes | yes |
| `/* C-style */` | no | yes |
| `/% TiddlyWiki style %/` | no | yes |

`<!-- -->` is the portable choice. In SugarCube the C-style form is the most broadly supported, since
it also works inside JavaScript and CSS.

One convention worth knowing because you'll meet it in the wild: because comments are invisible to the
player but survive a round-trip through the editor and the file format untouched, tools frequently use
them to smuggle their own metadata into passages. A `<!--Key:Value-->` line is a comment as far as
Twine and the story format are concerned, and gets stripped at play time — but an external tool
reading the `.twee` file can pick it up.

---

## The `.twee` file format

`.twee` is the plain-text serialisation of a Twine story. Same story, no editor required — which makes
it the format to use for version control, diffs, and anything that has to generate or read stories
programmatically. UTF-8; use the `.twee` or `.tw` extension.

### Passage headers

```
:: PassageName [tag1 tag2] {"position":"100,100","size":"100,100"}
Passage text starts on the next line and runs
until the next :: at the start of a line.
```

Rules:

- `::` **must be at the start of a line**. That's what separates passages; a `::` anywhere else is
  just text.
- The passage name is required and comes first.
- The tag block `[...]` is optional, and comes before the metadata block.
- The metadata block `{...}` is optional JSON, and comes last. It holds `position` and `size` — the
  editor's visual layout, nothing more.
- Inside names and tags, the characters `[`, `]`, `{` and `}` must be backslash-escaped, and a literal
  backslash is written `\\`.

### The two special passages

```
:: StoryTitle
The Name Of Your Story

:: StoryData
{
  "ifid": "7B4C2E9A-1D3F-4A56-8B72-9E0C1A2D3F45",
  "format": "Harlowe",
  "format-version": "3.3.9",
  "start": "Opening",
  "zoom": 1
}
```

`StoryTitle` holds the story's name, and nothing else.

`StoryData` is a JSON object:

| Field | Required | What it is |
|---|---|---|
| `ifid` | **yes** | Interactive Fiction IDentifier — a UUID uniquely identifying the story, like an ISBN. Generated once; don't change it. |
| `format` | no | Story format name, e.g. `Harlowe` |
| `format-version` | no | e.g. `3.3.9` |
| `start` | no | Name of the passage the story begins at |
| `tag-colors` | no | Object mapping tag name → colour |
| `zoom` | no | The editor's zoom level |

A compiler should warn on duplicate passage names, and on malformed `StoryData` JSON it should warn
and carry on rather than give up.

### A complete minimal file

```twee
:: StoryTitle
Cellar Door

:: StoryData
{
  "ifid": "7B4C2E9A-1D3F-4A56-8B72-9E0C1A2D3F45",
  "format": "Harlowe",
  "format-version": "3.3.9",
  "start": "Opening"
}

:: Opening
The door to the cellar stands ajar.

[[Go down->Cellar]]
[[Leave it alone->Outside]]

:: Cellar [dark underground]
It is colder down here than you expected.

:: Outside
You step back into the sun.
```

### Getting files in and out of Twine

- **Export**: Build → Export as Twee.
- **Import**: Library → Import, and pick the `.twee` file.
- **Command line**: [Tweego](https://www.motoslave.net/tweego/) compiles `.twee` to a playable HTML
  story without the editor, which is what most scripted workflows use.

### Published HTML

The other serialisation is the playable HTML file, which carries the whole story inside two custom
elements:

```html
<tw-storydata name="Cellar Door" ifid="7B4C…" format="Harlowe"
              format-version="3.3.9" startnode="1">
  <tw-passagedata pid="1" name="Opening" tags="" position="100,100" size="100,100">…</tw-passagedata>
</tw-storydata>
```

`startnode` on the story element points at a passage's `pid`. Passage text is the element's contents,
with `&`, `<`, `>`, `"` and `'` escaped to HTML entities.

### Round-trip pitfalls

- **Duplicate names.** Two passages with the same name is invalid but not always fatal; behaviour
  varies by tool. Avoid it.
- **`::` inside passage text.** A `::` at the start of a line always starts a new passage. Anything
  that could land at the start of a line — a URL, an emoticon, a C++ scope operator — will split your
  file in two. Indent it, or move it off the line start.
- **Layout is not sacred.** `position` and `size` live only in the metadata block. Generated files
  that omit them get laid out automatically by the editor, and the arrangement you had may not
  survive.
- **Passage order is not preserved.** Twine exports passages **alphabetically by name**, not in the
  order they appeared in the file you imported. `StoryTitle` and `StoryData` always come first. Worth
  knowing before you diff two `.twee` files, and before you write anything that assumes a passage sits
  at a particular position in the file.
- **`pid` is not an identity.** It's assigned at publish time. The name is the identity.

---

## Extending the editor

Since 2.4, a story format can extend the editor itself. Relevant if you're wondering whether the
editor could be taught to understand syntax it currently ignores — it can, but only through a story
format.

The format declares an `editorExtensions` object, keyed by a semver range of Twine versions:

```javascript
editorExtensions: {
  twine: {
    '^2.4.0-alpha1': {
      // extensions here
    }
  }
}
```

What it can supply:

| Hook | Effect |
|---|---|
| `mode()` | A CodeMirror mode — syntax highlighting in the passage editor |
| `toolbar(editor, environment)` | A toolbar above the passage editor |
| `commands` | Named functions the toolbar can invoke against the editor |
| `parsePassageText(text)` | Returns an array of passage names referenced by the text |

`parsePassageText` is the interesting one: whatever names it returns are drawn as **dashed arrows** on
the story map. That's how a format makes its own non-`[[...]]` navigation visible in the editor.

All of these must be synchronous and side-effect free — Twine calls them repeatedly while you work.
Functions can't be expressed in JSON, so they're supplied via the format's `hydrate` property.

A user can switch all of this off, via the **story format extensions** preference. Don't build
anything that depends on it being on.

---

## Sources

Everything above is from these. If something here looks wrong, they win.

- [Twee 3 specification](https://github.com/iftechfoundation/twine-specs/blob/master/twee-3-specification.md)
- [Twine 2 HTML output specification](https://github.com/iftechfoundation/twine-specs/blob/master/twine-2-htmloutput-spec.md)
- [Twine reference — Linking Passages](https://twinery.org/reference/en/editing-stories/linking-passages.html)
- [Twine reference — Editing Passages](https://twinery.org/reference/en/editing-stories/editing-passages.html)
- [Twine reference — Tagging Passages](https://twinery.org/reference/en/editing-stories/tagging.html)
- [Twine reference — Navigating the Story Map](https://twinery.org/reference/en/editing-stories/navigating.html)
- [Harlowe 3 manual](https://twine2.neocities.org/)
- [SugarCube 2 documentation](https://www.motoslave.net/sugarcube/2/docs/)
- [Tweego documentation](https://www.motoslave.net/tweego/docs/)
- [twinejs EXTENDING.md](https://github.com/klembot/twinejs/blob/develop/EXTENDING.md)
