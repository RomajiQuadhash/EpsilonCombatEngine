# EpsilonCombatEngine
Please see LICENSE.md for licensing information. At the bottom are trademark notices.

## What it is

A turn-based combat engine in C# (.NET 8) where everything happens on one timeline. Damage, healing, buffs, status effects and turns are all events with a time, so an attack can take a while to land, two things can overlap, and a fast combatant simply gets its next turn sooner.

It has no graphics and no game in it. It works out what happens and says so through events, so the same engine can sit behind a terminal, a game engine or a server.

Two things it is built around:

- **Everything can be cloned.** A fight can be copied mid-way and run forward to see what a choice would lead to. Predictions shown to a player and the scoring AI both work this way.
- **Exact numbers where it matters.** Stats, multipliers and tuning values are fractions, not floating point, so the same fight from the same seed comes out the same every time.

## The projects

Each project only knows about the ones before it:

`CoreMetrics -> Timeline -> Meters -> Combatants -> Combat -> ScenarioLoading -> TestMachine`

| Project | What it holds |
|---|---|
| `CoreMetrics` | What everything shares: cloning, and `BattleTuning`, the numbers that tune how battles feel. Variants of those numbers can be tried from files in `tuning/`, for testing only. |
| `Timeline` | The timeline and its events: what occurs when, and in what order at the same moment. |
| `Meters` | Values that change over time and fire events at thresholds: health, stats, speed. |
| `Combatants` | One fighter: its meters, its Guard, being knocked out, bleeding, dying, reviving, status effects, its turn. |
| `Combat` | The fight: turns, actions, attacks, hit rolls, how it ends, predictions, commanders (AI or player), and reading a fight from JSON. |
| `ScenarioLoading` | Scenario discovery and metadata, tuning/ruleset files, and non-console combat setup. The host supplies the commander for `PLAYER` combatants. |
| `TestMachine` | A terminal sandbox that uses `ScenarioLoading` to play a fight from a JSON file. It is not a game, and nothing depends on it. |

`Timeline-Test`, `Meters-Test`, `Combatants-Test`, `Combat-Test`, `ScenarioLoading-Test` and `TestMachine-Test` are the tests for the project each is named after.

## Trying it

You need the .NET 8 SDK.

Pick a scenario from the menu: Examples that each teach one mechanic, and Battles that are full fights. They are in `scenario/`:

```
dotnet run --project TestMachine
```

Play the sample fight, choosing for the two players:

```
dotnet run --project TestMachine -- TestMachine/fight.json
```

Let an AI play the players too, and get the same fight again from a seed:

```
dotnet run --project TestMachine -- TestMachine/fight.json --auto --seed 1
```

Play a fight of your own by giving its file:

```
dotnet run --project TestMachine -- path/to/your-fight.json
```

`--exact` shows stat multipliers as the exact fractions they are (`2:3`) and not rounded against 1 (`1:1.50`).

`--double` plays on a timeline of floating point times (`double`) instead of whole numbers (`int`). The two can come out a few points apart.

`--lanes` draws each combatant's timeline at each of your turns, like a subway map, to fit 80 columns: the stops are the moments where something happens, labelled with how far away they are, with a character for each key moment (a turn, a hit, a Guard Staggered or Broken, a knock out) and several at once written in `[ ]`. Damage running on a fighter is drawn above its lane as `/===\`, and one that overlaps it below as `\===/`, so an overlap that Breaks a Guard is plain to see.

`TestMachine.defaults.json`, at the repository's root, is what every run starts with: the timeline, whether the AI plays your side, lanes, a seed, and the ruleset for scenarios that name none (`current`, from `tuning/current.json`, which starts out the same as `initial` and is the one to edit when trying numbers out). A flag changes one run; `--int` picks the whole-number timeline when the file says `double`.

`--describe` writes the timeline as a list of what is on each fighter's lane and how far away each thing is, and not as a chart in characters. It is for a program that draws the timeline its own way, and EpsilonDiscordHolder does. Like `--discord` it isn't on the options screen.

`--discord` writes a line of `[name|key]` buttons wherever the program waits for input, for EpsilonDiscordHolder to turn into Discord buttons. It is only for the bot, so it isn't on the options screen. `TestMachine/Discord.md` describes the format for whoever changes the bot.

`--tuning hard` plays under the ruleset in `tuning/hard.json` instead of the numbers the engine was made with (`initial`). Rulesets are for testing variants only: the final version is meant to hardwire one in. Examples are made for `initial` and warn when played under anything else.

Every one of these can also be changed from the menu (`o` for options), so nobody needs to know about them.

To give it to someone who will just double-click it, publish it with .NET included:

```
dotnet publish TestMachine -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

Zip `TestMachine.exe`, `fight.json` and the `scenario` folder from `publish` (the `.pdb` files aren't needed). They don't need .NET installed.

Run the tests one project at a time. `dotnet test` doesn't work with the test packages on the current SDK:

```
dotnet run --project Combat-Test
dotnet run --project ScenarioLoading-Test
dotnet run --project TestMachine-Test
```

## Writing a fight

A fight is a JSON file with three parts. `TestMachine/fight.json` is a complete example with comments.

- **`choices`**: what a combatant can pick. Each has its timing (`windup`, `ownTime`, `delayAfter`), an `accuracy`, what it costs, what a meter has to be for it to be allowed, and one or more `beats`. A beat is a moment in the attack with a list of `effects`: damage over time, instant damage, bleeding, healing, a stat change, a status effect, a revive, or a change to a meter.
- **`combatants`**: each one's stats, meters, which choices it has, and its `ai`.
- **`ai`**: named sets of settings for the scoring AI. The set called `DEFAULT` is what the others start from. A combatant's `ai` is one of those names, `PLAYER` to be asked, `RANDOM` to pick at random, or `NULL` for no commander.

The file can have `//` comments and trailing commas. An exact number can be a whole number, a decimal, or a fraction in a string (`"7/10"`). Every key is listed at the top of `Combat/CombatConfig.cs`.

## Using it in a game

A game talks to `Combat` and possibly `ScenarioLoading`, not to `TestMachine`.

- Build a `Combat<T>`, add combatants (from a `CombatConfig` or in code), and drive it with `Run`, or with `Step` and `SubmitTurn` if your loop can't wait inside a call.
- Listen to the combat's events to show what happened. Ask it for a forecast to show what a choice would do.
- A commander decides for a combatant. `ScoringCommander`, `RandomCommander`, `PlayerCommander` and `ListCommander` come with it, and a game can write its own.

`CombatNotes.md` lists the places the engine expects a game to change or add to.

## Where things are explained

| File | What it covers |
|---|---|
| `CombatNotes.md` | How the projects fit together, what each is for, and the customization points. |
| `Combat/Combat.md` | Every rule Combat follows, with the reason for it. |
| `Combatants/Combatants.md` | The same for Combatants: Guard, knock out, bleeding, death, status effects. |
| `Meters/RateManagedMeter.md` | Why the most complicated meter is the way it is. Read it before changing that meter. |
| `CLAUDE.md` | How Claude/Other coding agents should work in this repository when building scenarios. |

## State of things

The engine is in development and its interfaces still change. `TestMachine` and its sample fights are for trying the engine as a whole, and are where most of the current work is.

# Trademarks

"Epsilon", "Epsilon Combat Engine", and any related names or marks, are trademarks of Romaji Milton Amulo (GitHub username: RomajiQuadhash). This license grants no rights to use these marks.

**Permitted (descriptive/attribution use):**
You may use the name "Epsilon Combat Engine" in a factual, descriptive
way to credit the engine you are using — for example, in your game's
credits, documentation, or store description ("Built on Epsilon Combat
Engine"). This is the required attribution notice and does not require
separate permission.

**Not permitted:**
You may not use "Epsilon", "Epsilon Combat Engine", or any related names or marks:
- as part of your game's title, product name, or logo;
- in a way that suggests your project is an official Epsilon game,
  sequel, spinoff, or is endorsed by or affiliated with Romaji Milton Amulo;
- in your marketing in a way that is likely to cause confusion about
  the source of your product.

**Other uses:**
Any use not expressly permitted above requires prior written permission.
Trademark rights are reserved.
