# TestMachine's buttons and pictures for EpsilonDiscordHolder

This is for whoever changes EpsilonDiscordHolder so that players press buttons instead of typing numbers, and see the timeline as a picture. It says what TestMachine writes when it is started with `--discord`, and what the bot is meant to do with it. TestMachine doesn't depend on any of this being done: without the bot's change, the button and picture lines are just text, and typing still works.

## Turning it on

TestMachine writes the buttons and pictures only when it is started with `--discord`. It is a command line flag and not one of TestMachine's options, since it is for the program that starts TestMachine, not for a player. In `holder.json`:

```json
"arguments": ["--discord"],
```

## What a button line is

Every time TestMachine is about to wait for a line of input, it first writes one line made of nothing but buttons:

```
[Quick Shot|1] [Heavy Blow|2] [About Quick Shot|?1] [About Heavy Blow|?2]
```

- Each button is `[name|key]`, and buttons are separated by single spaces. The line holds nothing else.
- **name** is what the button should say. **key** is the text to send when it is pressed, exactly as if the player had typed it as a message.
- Neither ever holds `[`, `]` or `|`: TestMachine replaces them in names before writing.
- A key can be a number (`3`), a letter (`o`, `h`, `q`), a question mark and a number (`?2`), or `.` or `-`.

A line to treat as buttons is one that matches, from start to end:

```
^(\[[^\[\]|]+\|[^\[\]|]+\])( \[[^\[\]|]+\|[^\[\]|]+\])*$
```

Every other line is ordinary output, to post as it is posted now.

## What the bot should do

1. **Take the button line out of the text it posts,** and post the buttons with that message instead: Discord components under the code block. If a burst of output holds more than one button line, only the last one is live; the earlier ones were for prompts already answered and can be dropped.
2. **When a button is pressed, send its key as one line of input**, the same way a typed message is sent now. Only the player whose session it is should be able to press them, like typing.
3. **Buttons last until the player answers or newer buttons are posted.** Once the player has pressed one or typed an answer, or a new button line has come, the old buttons are for a question already answered: disable them, or ignore presses on them. Not "until the next output": the menu is longer than one Discord message and arrives in parts, and the buttons have to outlive the parts that follow them. (This is what EpsilonDiscordHolder does; its README says so too.)
4. **Typing still works.** Every prompt still accepts the number or letter typed as a message, and some need typing: a scenario is picked from the menu by its number, and a seed is any whole number, so its prompt only has a button for "the scenario's own".

Right after the button line, TestMachine writes the prompt itself (like `   > ` or `Pick a number, o for options, ... : `) with no line ending, and then waits. When a line comes in from the bot, TestMachine ends the prompt's line and doesn't write the player's line back, since the bot already shows the player's message. Run without `--discord` with input piped in, it does write the line back, so a log of a scripted run shows the picks.

## Where they appear

| Where | Buttons |
|---|---|
| The menu | Scenarios (`l`), which lists them again, Options (`o`), How to play (`h`), Quit (`q`). None for the scenarios themselves: a player types a scenario's number, and the menu says so with `--discord` (`Type a scenario's number to play it.`). The list is also written again by itself after the options screen or the guide, which push it out of sight |
| The options screen | each setting by its number, What each does (`?`), Back (`0`) |
| Choosing a seed | Scenario's own (`-`). Any whole number can be typed instead |
| Choosing the rules | Each scenario's own (`0`), then one per ruleset by its number. Typing numbers joined with `+` (`3+12`) fuses those rulesets |
| "Press Enter" moments (to start a fight, back to the menu, to close) | one button: Start, Back to the menu, or Close, whose key is `.` |
| A player's turn: what to do | one per choice, then About a choice (`?`), which opens a list of its own: one button per choice, sending its number, and Back (`0`). Picking one describes it and shows its timeline. Typing `?2` does the same at once. Then Timeline (`l`), which draws everyone's timeline as it stands |
| A player's turn: at whom | one per target, then Preview (`?`), which opens a list of its own: one button per target and Back (`0`). Picking one shows the timeline if the choice were aimed there. Then Back (`0`) |
| After a timeline, wherever it was drawn | one button: Continue (`.`). Only with `--discord` (below) |

## Pictures

A phone wraps a code block wider than its screen, which breaks the timeline's lanes apart, and the colors a console shows never reach a program that reads the output. So with `--discord` the times and lanes of a timeline are written between two marker lines, with their colors in the text:

```
   Timeline (how far away, roughly to scale):
[image:ansi]
             0  [2 ]        12     [18]
   ...the lanes...
[/image]

   > turn  * hit  S Staggered  ...
```

- **`[image:ansi]`** is a line by itself. The lines after it are a picture: text to draw as an image in a font where every character is the same width, light on a dark background, as a terminal would show it.
- **`[/image]`** is a line by itself and ends it.
- **`ansi` is the kind of picture** (the other, `lanes`, is under "The timeline as a list" below): text whose colors are ANSI escape codes. Only the color codes are used: `ESC[0m` for no colors, `ESC[0;37m` and the like to set them (30 to 37 and 90 to 97 for the characters, 40 to 47 and 100 to 107 for what is behind them). Another kind can be added later under another name. The bot posts a kind it doesn't know as text.
- **The bot posts the image under the text that came before it**, in the same message, and starts a new message with what comes after.
- **The legend is not in the picture.** It stays text, so it can be read at any size. So does the line above the lanes.
- **Neither marker holds `|`**, so neither can be taken for a button line.

`DiscordPicture` writes the markers and the colors. Without `--discord` it sets the colors on the console as before and writes no markers.

### Continue after a timeline

In Discord, whatever is written after the timeline goes under it, and the list of choices is long enough to push the picture out of sight. So with `--discord`, after a timeline and its legend TestMachine offers one button, Continue (`.`), and waits for any line before it writes anything more. This is so wherever a timeline is drawn: from Timeline (`l`), from About a choice or Preview, and at the start of each turn when lanes are switched on in the options.

## The timeline as a list: `--describe`

`--describe` is a second flag, for a program that draws the timeline its own way. With it, wherever a timeline would be drawn in characters, TestMachine writes a list of what is on it, and then a key. It works with or without `--discord`, and the list can be read as it is:

```
   Timeline, as a list (how far away each thing is, 0 is now, a..b is from a to b):
   lane Ana
     mark 18 X
     mark 18 *
     faint 18..
   lane Brute
     mark 2 S
     mark 2 *
     band 2..13 yellow
     bar 2..12 red

   > turn  * hit  S Staggered  B Broken  X KO  ^ up  small letter: a status starts
   yellow band: Guard Staggered   red band: Guard Broken   cyan: has a status   faint: down
   red bar: damage running on it (two side by side: they overlap), cut, drawn ending in an X: ended by a KO
```

With `--discord` too, the list is between `[image:lanes]` and `[/image]`, and EpsilonDiscordHolder lays it out and draws it. The header and the key stay outside, as text. The Continue after it is the same.

The words are about a chart and not about a fight, so the bot needs to know nothing of fights:

| line | what it is | what TestMachine uses it for |
|---|---|---|
| `lane Brute` | a lane, by name. The lines after it, until the next lane, are on it | a combatant |
| `mark 2 S` | a mark at a moment | a turn, a hit, a Stagger, a Break, going down, coming back, a status starting |
| `band 2..13 yellow` | a color behind a stretch of the lane | `yellow` while the Guard is Staggered, `red` while it is Broken |
| `tint 5..9 cyan` | the lane itself in a color | `cyan` while it has a status |
| `faint 18..` | the lane faint | while it is down |
| `bar 2..12 red` | something running beside a stretch of the lane | a damage phase. `bar 2..18 red cut` is one cut short by a knock out, which the bot draws ending in an X |

- **A moment is how far away it is**, as times are shown, with 0 for now: a whole number where it is one, and up to three places after the point on a floating point timeline.
- **A stretch is `from..to`.** With nothing before the dots it began before now. With nothing after them, nothing forecast ends it.
- **Marks at the same moment are in the order they happen**, most important first where they happen together.
- **A new mark or color is a change here alone.** A new kind of line is a change in the bot too, and its README lists the ones it reads. It posts a list it can't read as text.

`LaneFacts` works out what is on the timeline, once. `LaneChart` draws it in characters and `LaneDescription` lists it, so the two can't disagree about what is there.

## Discord's limits to plan for

- **5 buttons in a row, 5 rows, so 25 in one message.** The menu keeps under that by having no buttons for its scenarios (25 of them, and more to come), but the rules list grows with every ruleset. Past 25, split the buttons over more than one message, or use a select menu (a dropdown, up to 25 choices each) for the long lists.
- **A button's label is at most 80 characters**, and its custom ID at most 100. Names here are short, but cut a long one rather than fail.
- **Order matters:** keep the buttons in the order the line gives. Choices come before their "About" buttons, so the plain ones fill the first rows.

## Things to keep as they are

- **`.` is "continue".** Discord won't send an empty message, and any line works where TestMachine says to press Enter. The key `.` is just a line that isn't empty.
- **`-` is "the scenario's own seed"**, for the same reason: an empty line would mean it at a keyboard.
- **A line the program doesn't understand is harmless.** It says so and asks again, with a new button line.
