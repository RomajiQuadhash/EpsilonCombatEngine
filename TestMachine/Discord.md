# TestMachine's buttons for EpsilonDiscordHolder

This is for whoever changes EpsilonDiscordHolder so that players press buttons instead of typing numbers. It says what TestMachine writes when it is started with `--discord`, and what the bot is meant to do with it. TestMachine doesn't depend on any of this being done: without the bot's change, the button lines are just text, and typing still works.

## Turning it on

TestMachine writes the buttons only when it is started with `--discord`. It is a command line flag and not one of TestMachine's options, since it is for the program that starts TestMachine, not for a player. In `holder.json`:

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

## Discord's limits to plan for

- **5 buttons in a row, 5 rows, so 25 in one message.** The menu keeps under that by having no buttons for its scenarios (25 of them, and more to come), but the rules list grows with every ruleset. Past 25, split the buttons over more than one message, or use a select menu (a dropdown, up to 25 choices each) for the long lists.
- **A button's label is at most 80 characters**, and its custom ID at most 100. Names here are short, but cut a long one rather than fail.
- **Order matters:** keep the buttons in the order the line gives. Choices come before their "About" buttons, so the plain ones fill the first rows.

## Things to keep as they are

- **`.` is "continue".** Discord won't send an empty message, and any line works where TestMachine says to press Enter. The key `.` is just a line that isn't empty.
- **`-` is "the scenario's own seed"**, for the same reason: an empty line would mean it at a keyboard.
- **A line the program doesn't understand is harmless.** It says so and asks again, with a new button line.
