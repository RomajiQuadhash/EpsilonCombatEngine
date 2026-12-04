# Plan: going back to hardwired tuning

Dec 2, 2026 · drafted by Claude from `test-machine` as it is after the time scale step · no code was changed to write this

> **A draft, for later.** Rulesets are for testing variants, and the final version is meant to hardwire one set in. This says how to get there once one set is chosen, and how to tell whether one set is really right for every situation first.

## 1. First: is one set right everywhere?

Hardwiring only makes sense if every scenario plays well under the same numbers. Before starting, with the chosen set saved as a ruleset (a fusion is fine, `guard-heal-slow+hits-glancing`, saved as one file):

- **Every Example:** pipe in its winning line and a losing line under the chosen set, the way `CLAUDE.md` describes. Each was made for `initial`, so one that loses its lesson needs its fight changed (its numbers, not the ruleset).
- **Every Battle:** `--auto` on seeds 1 to 10 under the chosen set, and compare with the counts in `scenario/Difficulty.md`. Update the stars where they move.

If some scenario only works under different numbers, that is the answer to the question: one set isn't right everywhere. Then don't hardwire. Move the numbers that differ into that fight's own `fight.json` instead, the way `directBonus` already can be per attack, and hardwire the rest.

## 2. The cheap way (recommended)

The engine reads every number through `BattleTuning.X`, which reads `BattleTuning.Current`. Fix `Current` and take away what changes it, and nothing that reads it changes.

1. **The chosen numbers become the initial ones.** Write each into its default in `CoreMetrics/TuningValues.cs` (`{ get; init; } = new(...)`). `TuningValues.Initial` is then the chosen set. The "from 10" style comments in the rulesets stop meaning anything, but the rulesets go in step 4.
2. **Nothing can change them.** In `BattleTuning`: remove `Use`, `Hold`, `IsHeld`, `_holders` and `_lock`, and make `_current` `static readonly`. Delete `IHoldsTuning`, and take it off `BaseCombat` (`BattleTuning.Hold(this)` and `IsHoldingTuning`). The summary and remarks lose "whichever are in use" and "for testing only".
3. **The tests that switched rulesets go.** `Combat-Test/TuningHoldTests.cs` goes. In `Meters-Test/BattleTuningTests.cs`, the `Use` tests go, and the leach test that tried several `SpilloverLeachTime`s keeps only the hardwired one. Keep the test that `TuningValues.Initial.Problems()` is empty, so a bad hand edit is still caught.
4. **TestMachine stops offering rulesets.** Delete `Rulesets.cs`, `TuningConfig.cs`, the `tuning/` folder, `--tuning`, the rules choice on the options screen, `rules` in `TestMachine.defaults.json`, the goal line at the start of a fight, and the ruleset tests (`RulesetFilesTests`, `RulesetFusionTests`, `TuningConfigTests`, and the part of `TimeScaleTests` that loads them). Take the `tuning:` line out of the 16 `about.txt` files, and the warning for playing an Example under other rules.
5. **The tools and docs.** `tools/rescale-time.py` keeps working on `TuningValues.cs`; take out its `tuning/*.json` part. Update `README.md` ("Customization points" and `--tuning`), `CombatNotes.md`, `Combat/Combat.md` ("Rulesets", and the rounding note that names it), `CLAUDE.md` and `scenario/Difficulty.md` (the "under the initial rules" note and the rulesets section at the end).

Done like this, it is one commit on `official` for steps 1 to 3 (CoreMetrics, Meters-Test, Combat, Combat-Test) and one on `test-machine` for 4 and 5.

## 3. The full way (only if wanted)

Go further back, to the 17 `static readonly` fields `BattleTuning` had before rulesets: delete `TuningValues`, and write each value straight into its field. Every `BattleTuning.X` still reads the same.

*What it gains:* one file instead of two, and no record. *What it costs:* `Problems()` goes too, so a bad value is only caught where it is used. `RateManagedMeter.LeachTickRate` can go back to being worked out once, but it doesn't need to. `rescale-time.py` has to be pointed at `BattleTuning.cs`. Not worth it unless the record is in the way.

## 4. What stays

- `GuardBrokenFloor` and `GuardRestoreThreshold` are constants already, and stay as they are.
- `--time-scale` and `TimeDisplay` have nothing to do with rulesets, and stay.
- The double timeline stays an option.

## 5. To decide

- **Q1:** which set: `initial`, or something tried here?
- **Q2:** if a scenario only works under different numbers (section 1), per-fight numbers in `fight.json`, or change the scenario?
- **Q3:** keep `current.json` and the ruleset machinery in TestMachine only, for trying numbers out after release? Then only step 1 of section 2 is done: `Use` stays, and the game itself never calls it.
