# Working in EpsilonCombatEngine: building scenarios

This is for a session whose job is building and tuning fight scenarios: the JSON files TestMachine plays. The owner is Romaji. `README.md` says what the project is, and `CombatNotes.md` says how the projects fit together.

## What a scenario session does and doesn't touch

- **Yours to write and change:** scenario files (JSON), and `TestMachine` when a scenario needs the sandbox to show or do something more.
- **Ask before changing:** anything in `Combat`, and `BattleTuning` in CoreMetrics. If a scenario can't be written without an engine change, say what is missing and what you would add. Don't build it unasked.
- **Don't change:** `Timeline`, `Meters`, `Combatants`. They are lower projects and a change there goes on `official`, by agreement.
- **Not a scenario's job:** the numbers in `BattleTuning`. They tune the engine itself. A scenario sets attack values and combatant properties. A scenario can name the ruleset it was made for (below), but rulesets themselves, in `tuning/`, are for testing variants and are Romaji's to add.

If something in the engine looks wrong while you build a scenario, reproduce it with a seed, report it with the command that shows it, and carry on with what doesn't depend on it.

## Running a scenario

Play it yourself, for the players:

```
dotnet run --project TestMachine -- path/to/scenario.json
```

Let an AI play the players too, the same way each time:

```
dotnet run --project TestMachine -- path/to/scenario.json --auto --seed 1
```

- `--auto` puts the `DEFAULT` AI in place of every `PLAYER`.
- `--seed N` makes the run repeatable. Without it the seed is random and is printed on the first line.
- `--exact` shows stat multipliers as exact fractions (`2:3`) and not rounded against 1 (`1:1.50`).
- `--lanes` draws each combatant's timeline as a lane at each turn, from what happened and a forecast of what is on its way. It is the quickest way to see whether two attacks overlap.
- `--describe` writes a timeline as a list of what is on each lane, with exact times, in place of the chart in characters. It is what EpsilonDiscordHolder draws from, and it is easier to check a time in than the chart, which squeezes them to fit.
- `TestMachine.defaults.json` is what every run starts with, and its `rules` (`current`) is the ruleset for every scenario that names none. Judge a Battle under the ruleset you mean, by naming it with `--tuning`, since `current` is Romaji's to change for testing.
- `--tuning name` plays under a ruleset from `tuning/` (a file there, without `.json`) in place of each scenario's own. `initial` is the numbers the engine was made with. Names joined with `+` (`guard-brittle+bleed-deep`) fuse rulesets into one that makes all their changes, and are refused if two set the same number. The same works in `tuning:` and the defaults' `rules`.
- `--time-scale k` shows every time multiplied by `k`, on a floating point timeline only, so a bigger or smaller time unit can be tried without changing the fight. `tools/rescale-time.py` bakes a scale into the engine's initial numbers, the rulesets and the scenarios.
- `--double` plays on a floating point timeline (`double`) and not a whole-number one (`int`). Ticks and rounding fall differently, so check an Example on both: it should end the same way on each, even if a few points or moments apart.
- With no path it shows a menu of the scenarios in `scenario/`. A path can be a scenario folder or a config file.

The last lines say how the fight ended (`Victory`, `DefeatedKO`, `Killed`, `Escape`, or `NoEvents` when nothing is left to happen) and when. To judge a scenario, run it with `--auto` on several seeds and compare the endings and their times. One seed is one fight, not the scenario's balance. `python tools/run-battles.py scenario/Battle/08-siege --seeds 1-50` does that and adds up the endings; the top of the file says what else it does (both timelines, rulesets, a changed copy beside the original, counting lines of the log).

Run the tests after any code change, one project at a time. `dotnet test` doesn't work here:

```
dotnet run --project Combat-Test
```

## Writing a scenario file

`TestMachine/fight.json` is a complete example. Every key is listed in the remarks at the top of `Combat/CombatConfig.cs`, which is the reference: read it before writing a file, since it changes with the engine.

The file has three parts: `choices`, `combatants` and `ai`. It can have `//` comments and trailing commas. An exact number is a whole number, a decimal, or a fraction in a string (`"7/10"`). Prefer the fraction for anything that isn't a whole number.

### Where scenarios live

Each scenario is a folder in `scenario/Example/` or `scenario/Battle/`, holding `fight.json` and `about.txt`. The menu lists them in the order of their folder names, so the number at the front of a name sets its place.

`about.txt` starts with `name:`, `description:` (one line for the menu) and, optionally, `seed:`, `tuning:` (the ruleset it was made for) and `difficulty:` (1 to 5, shown as stars in the menu; `scenario/Difficulty.md` says why each is rated as it is, so update it with a new scenario), then a blank line, then the text shown before the fight. A scenario is played under its own ruleset, `initial` if it names none, unless another is picked, and then it warns that it might not work as intended.

- **An Example** teaches one mechanic. Using it wins and ignoring it loses, every time: give it a `seed:` and `tuning: initial` (its solution relies on exact numbers), make every beat `rollsToHit: false` (unless the roll is the lesson, and then the seed holds it), and give enemies one choice they can use or an AI with `temperature: 0`, which draws nothing from the RNG. Prove it with a winning and a losing line of picks piped in: `printf '1
2
' | dotnet run --project TestMachine -- scenario/Example/03-pincer`.
- **A Battle** is a full fight with no clean solution. No `seed:`, hit rolls welcome, enemy AI above temperature 0. Judge it with `--auto` on several seeds.

### Choices

- **`kind`**: `Attack` (the default), `Wait` or `Escape`.
- **`targets`**: `Self`, `OneOpponent`, `OneAlly`, `AllOpponents`, `AllAllies`. `targetState` is `Up` (the default) or `KnockedOut`, which is what a revive needs.
- **Timing**: `windup` before it starts and `delayAfter` until the next turn are both stretched by the user's speed (the fastest combatant gets them as written). `ownTime` is how long it takes once started, and speed doesn't change it.
- **`accuracy`**: the chance to hit before Precision and Evasion. The hit rate stays between 1% and 200%, and 100% or more always hits. A hit's quality is then rolled from half the hit rate, twice: both fail is Barely (less damage), one succeeds is Normal, both succeed is Direct (extra instant damage). So an accuracy above 1 is not wasted: at 200% every hit is Direct.
- **`costs`** take from a meter and refuse the choice if there isn't enough. **`requirements`** only check that a meter is inside a range (`min`, `max`, either or both).
- **`beats`**: each is a moment in the attack, `offset` after it starts, with a list of `effects`. `rollsToHit: false` for something that can't miss (a heal, a revive). `onUser: true` for a beat that lands on the user whatever the targets are, which never rolls to hit.
- **`bias`**: added to the AI's score for the choice, in percent of maximum health. Use it for effects whose worth isn't obvious from damage.

Effects, by `type`: `DamageOverTime`, `Bleed`, `InstantDamage`, `InstantHeal`, `HealOverTime`, `ChangeStat`, `ApplyStatus`, `Revive`, `ChangeMeter`. Their properties are those of the records in `Combat/Effect.cs`, starting with a small letter.

Things that are easy to get wrong:

- **With Attack equal to Defense and no Guard, an attack takes its power in health.** Work out from there.
- **A `ratioChange` is not a multiplier.** A Ratio of `r` multiplies a stat by `1 + r` when it is positive and by `1 / (1 + |r|)` when it is negative. So `"1/2"` is one and a half times, `-1` is a half, and `"-1/2"` is two thirds.
- **Damage over time is what a Guard answers to.** Instant damage only meets Defense. `Combatants/Combatants.md` has the Guard's rules.
- **Only a combatant with `canBeKilled` can bleed or die.** The others are knocked out.
- **Stats that are left out are missing, not default.** With no `attack`, an attack's power alone decides its damage. With no `precision` or `evasion`, only the other side's buffs count. With no `guard`, there is no Guard.

### Combatants

- **`player`** says which side it is on. It doesn't decide who chooses for it.
- **`ai`** says who chooses: the name of a set in `ai`, `PLAYER`, `RANDOM`, or `NULL` for no commander (it takes no turns). Left out, it gets `DEFAULT`. Combatants with the same `ai` share one commander.
- **`DEFAULT`, `PLAYER`, `RANDOM` and `NULL` are capitals only.** They are matched exactly.
- **Meters**: `mp` and `charge` are `{ initial, max, gain, every }`, `progression` is `{ initial, max }`, `vibe` is a number from -1 (full Rage) to 1 (full Focus).
- A choice a combatant lists has to exist in `choices`, or the file is refused with a message saying which.
- **`firstTurnDelay`** replaces the First Turn Delay (30) for that combatant, still stretched by its speed. Use it so that combatants with the same speed don't all start together.
- **`deathWins: true`** on an enemy that `canBeKilled` wins the fight the moment it dies, whoever else is still up.

### AI settings

Every amount is in percent of maximum health. A named set only lists what it changes from `DEFAULT`. `"hardLine": null` turns off a hard line the default has. `Combat/Combat.md` explains how the scoring AI scores, under "How the scoring commander scores".

## What config can't do yet

Say so plainly when a scenario needs one of these. Don't work around it silently.

- **`AwaitArrivalAction`** (wait for a meter to reach a target) can't be written in a file. An Option that uses it has to be made in code.
- **Scripted turns.** `ListCommander` takes its turns in code. A file format for scripts, where each turn names its character, is planned and not designed. Ask Romaji for its shape before building one.
- **A choice with a parameter the picker sets.** Each value is its own choice.

## Working with Romaji

- **Romaji commits.** Leave your work in the working tree, uncommitted and unstaged, so it can be reviewed in Git Extensions. Never push. Never create a branch unasked. Check the current branch and `git status` before you start: TestMachine work is on `test-machine`.
- **Don't overwrite Romaji's edits.** If a file you handed over has changed since, merge into it.
- **Give a commit message with the work**, in a code block, wrapped at 72 columns, ending with the line `Commit message and code by @Claude`.
- **A new code file** gets `/// <remarks>Claude written, Romaji </remarks>`. Romaji fills in the rest on review. One class per file, and no `partial`.
- **Tests build everything inline**, with no shared helpers, and read a tuning value from `BattleTuning` when they depend on one. They never write the number in.
- **Write plainly, with the reason next to the rule**, in comments and docs alike. Don't use "fractional" for floating point numbers: here it would be read as meaning `Rational`.
- **Options are molecules, Actions are atoms.** A new Action is only for something no mix of the existing ones can do. An Option is several Actions, taken all or nothing.
- **Reserved names in config are capitals and matched exactly.** Don't add a new layer to the config when a reserved value on an existing key does the job.
- **Report what you ran and what it showed.** If a scenario didn't end, or a test failed, say so with the command and the seed.
