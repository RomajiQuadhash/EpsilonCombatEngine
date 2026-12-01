# Plan: BattleTuning variants

Dec 1, 2026 · drafted by Claude from the repo as it is on `test-machine` (`f01a8e6`) · no code was changed to write this

> **This is a draft.** Nothing in it is decided until Romaji says so. Section 5 lists what has to be answered. Each step in section 6 says which answers it waits on.

## 1. What this is for

Romaji wants variants of the engine: the same fights under different tuning (how long a Guard takes to heal, how far a slow combatant's delays stretch, how much a Direct Hit adds). Today `BattleTuning` is 17 `static readonly` fields in CoreMetrics, so a variant means a different build.

This plan picks **one program, with the tuning chosen before a fight starts and fixed while it runs**. It gives what separate executables would (one variant per fight), without a build per variant, and it lets TestMachine offer variants from its menu.

## 2. Where this starts

What reading the code found:

| # | What the code does | Where | What it means |
|---|---|---|---|
| F1 | The engine reads `BattleTuning` in 29 places: 4 in Meters, 10 in Combatants, 15 in Combat. Each reads the field when it needs it | `RateManagedMeter`, `SpeedMeter`, `HealthMeter`, `Combatant`, `AttackWorking`, `Choice`, `BaseCombat`, `CombatConfig`, `CommanderHelp`, `AttackParameters` | If `BattleTuning.X` becomes a property with the same name, none of those lines change |
| F2 | **One place copies a value once and keeps it:** `RateManagedMeter.LeachTickRate` is `private static readonly T`, worked out from `SpilloverLeachTime` the first time the type is used | `Meters/RateManagedMeter.cs:69` | It would never see a changed value. It has to read `BattleTuning` each time instead. This is the only change below Combat besides CoreMetrics |
| F3 | `SpeedMeter.DelayMultiplier` reads `MaxDelayMagnitude` each time it is asked | `Meters/SpeedMeter.cs:93` | Follows a change by itself |
| F4 | The tests read `BattleTuning` in 57 places and never write a number in | Meters-Test, Combatants-Test, Combat-Test | They keep passing on the defaults. None of them needs to run under a variant |
| F5 | xUnit runs test classes in parallel | all test projects | A test that changes the tuning would race every other test. Only one kind of test may do it, kept apart (step A) |
| F6 | There is already a per-attack override: `AttackParameters.DirectBonus` is used in place of `BattleTuning.DirectBonus` when given | `Combat/AttackParameters.cs`, `Combat/Choice.cs` | Precedent for config overriding a tuning value. It stays as it is |
| F7 | Times in tuning are turned into the timeline's number type where they are used (`FromRational<T>`, `ToTime<T>`) | `BaseCombat`, `CommanderHelp`, `HealthMeter`, `RateManagedMeter` | On an int timeline a time that isn't whole is cut down. A variant file should be warned about that, not refused, since it is fine on a double timeline |
| F8 | Two values aren't design numbers: `GuardBrokenFloor` stands in for "negative infinity" and `GuardRestoreThreshold` is "a hair above 0" | `CoreMetrics/BattleTuning.cs:39`, `:44` | Question Q1: they probably shouldn't be in a variant file at all |
| F9 | README says the tuning numbers "are core to the engine, so they are not what a config file would set" | `README.md`, "Customization points" | A variant file is a ruleset, separate from a fight's config. The wording needs to say so (step D) |

## 3. The options, and why this one

| | Separate executables | **One program, tuning chosen at start** | A tuning object per combat |
|---|---|---|---|
| Engine change | none | CoreMetrics, one line in Meters, a check in Combat | constructors in Meters and Combatants, cloning, many tests |
| Variants in one run | no | one at a time, switched between fights | several at once |
| A designer can add a variant | needs a build | adds a file | adds a file |
| Lower projects touched | no | CoreMetrics, Meters (F2) | Meters, Combatants, heavily |

The third is only worth it if two variants have to run side by side in one process. A sweep comparing variants can run them as separate processes, so this plan doesn't need it. Nothing here makes it harder to do later.

## 4. The design

### 4.1 CoreMetrics: the values and the one that is in use

- **`TuningValues`**, a new sealed record holding the 17 values (or 15, see Q1), each a `Rational<long>`, with the names they have now. `TuningValues.Standard` holds today's numbers.
- **It checks itself when it is made,** and refuses a value that can't work, with the reason: `MinDefense` above 0, `GuardHealDuration` above 0, `MinHitRate` at most `MaxHitRate`, `AccuracyBonusMax` above 1, `BarelyMultiplier` between 0 and 1, `MaxDelayMagnitude` at least 1, and so on.
- **`BattleTuning` stays,** and each field becomes a property that reads `BattleTuning.Current`: `public static Rational<long> GuardHealDuration => Current.GuardHealDuration;`. Every `BattleTuning.X` in the engine and tests reads the same as it does now (F1).
- **`BattleTuning.Current`** is the values in use, `TuningValues.Standard` unless set. **`BattleTuning.Use(TuningValues)`** sets it.

*Why a record and a facade, not an instance passed around:* the record is what a file becomes and what a combat can remember (4.3). The facade keeps 29 call sites and 57 test reads as they are.

*Why CoreMetrics only holds numbers:* that rule stays. Reading a file is Combat's job (4.2).

### 4.2 Combat: reading a variant file

- **`TuningConfig.Load(path)`** reads a JSON file into a `TuningValues`, with the same reader `CombatConfig` uses: `//` comments, trailing commas, and exact numbers as whole numbers, decimals or fractions in a string.
- **A file only says what it changes.** Everything else comes from `TuningValues.Standard`, the way a named AI set only says what it changes from `DEFAULT`.
- **Keys are the value names with a small first letter:** `guardHealDuration`, `firstTurnDelay`. An unknown key is refused, so a typo doesn't silently do nothing.
- **A time that isn't whole gets a warning,** since an int timeline cuts it down (F7).

```jsonc
// Hard: Guards heal back slower, and the slow stay slow for longer.
{
  "guardHealDuration": 30,
  "maxDelayMagnitude": 4,
  "directBonus": "1/2",
}
```

### 4.3 Combat: a fight keeps the tuning it started with

- **A `BaseCombat` remembers `BattleTuning.Current` when it is made.** Its clones share what it remembered.
- **`Step` refuses to run** if `Current` is no longer that, and says the tuning changed during a fight. So switching variants between fights works, and switching in the middle fails loudly instead of giving a fight that is half one ruleset and half another.

*Why a check and not a lock:* CoreMetrics can't know whether a fight is running, since it knows nothing of Combat. The combat does know, so it is the one that checks.

### 4.4 Tests

- The existing tests run on `TuningValues.Standard` and are unchanged (F4).
- The few tests that call `Use` go in one test collection with parallel running turned off, and put `Standard` back when they finish (F5).

### 4.5 TestMachine: picking a variant

- **Where variants live:** a `tuning/` folder next to `scenario/`, one file per variant, named by its file. The folder is copied next to the program on build and publish, as `scenario/` is.
- **How one is picked:**
  - a new line on the options screen, "Rules: standard / hard / ...";
  - `--tuning hard` on the command line;
  - and, if Q4 says so, `tuning: hard` in a scenario's `about.txt`.
- **What is shown:** the menu's "Playing with:" line names the ruleset, and so does each fight's header line.

## 5. Questions for Romaji

| # | Question | My suggestion |
|---|---|---|
| Q1 | Should `GuardBrokenFloor` and `GuardRestoreThreshold` be in a variant file? They are implementation constants, not design (F8) | No. Keep them as constants in `BattleTuning` and leave them out of `TuningValues` |
| Q2 | Names: `TuningValues`, `BattleTuning.Use`, `TuningConfig`, the `tuning/` folder, `--tuning`. Any you want different? | — |
| Q3 | Is "a fight refuses to step if the tuning changed" (4.3) right, or should a combat simply carry on with whatever is current? | Refuse. A half-and-half fight would be a silent wrong answer |
| Q4 | Can a scenario name its ruleset? The Examples are proven on the standard numbers, and some depend on them exactly (First Turn Delay 30, Guard heal 20, Standard Delay 10) | Yes. A scenario that names one always plays with it, and the options screen only picks for scenarios that don't. Examples say `tuning: standard` |
| Q5 | Branches: CoreMetrics, Meters and Combat changes on `official`, TestMachine on `test-machine`? | Yes, as with `firstTurnDelay` and `deathWins` |
| Q6 | README's "not what a config file would set" (F9): reword to say a variant file is a ruleset, separate from a fight's config, and only holds these numbers? | Yes |

## 6. Steps

Each step is a commit of its own, handed over uncommitted.

| Step | Branch | What | Waits on |
|---|---|---|---|
| A | `official` | CoreMetrics: `TuningValues` with its checks, `BattleTuning` as a facade, `Current` and `Use`. Meters: `LeachTickRate` read from `BattleTuning` each time (F2). Tests: `TuningValues` refuses bad values, `Use` changes what the properties read, and a leach in a `RateManagedMeter` follows a changed `SpilloverLeachTime`, in a collection that doesn't run in parallel | Q1, Q2 |
| B | `official` | Combat: `TuningConfig.Load`, and `BaseCombat` remembering its tuning and refusing to step after a change. Combat-Test: reading a file (defaults, fractions, an unknown key refused, a warning for a time that isn't whole), and the refusal | A, Q3 |
| C | `test-machine` | TestMachine: the `tuning/` folder copied to the output, `--tuning`, the options line, `tuning:` in `about.txt` if Q4 says so, the ruleset in the menu and each fight's header. Plus a `tuning/hard.json` to try it with. Then every Example rerun on standard to check nothing moved, and the Battles on both rulesets | B, Q4 |
| D | with A and C | Docs: `CombatNotes.md` and README's customization points (Q6), `Combat.md` for 4.3, CLAUDE.md for picking a ruleset in a scenario | Q6 |

## 7. What it costs, and what it doesn't do

- **Reads go through a property and a record,** not a field. The change is tiny next to a forecast, which clones the whole fight.
- **One ruleset per process at a time.** Two fights under two rulesets at once still needs the third option in section 3.
- **The tuning is global state.** It is safe because a combat checks it (4.3) and tests that change it are kept apart (4.4). Anything that runs fights on several threads at once would need the third option too.

*made with Claude*
