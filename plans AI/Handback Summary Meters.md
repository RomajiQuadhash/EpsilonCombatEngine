# Handback Summary: Meters

Nov 25, 2026 · written by Claude at the end of the Meters chat, for the chat that starts Combatants

> **Source of truth:** the repo. Read `CombatNotes.md` first, then `Meters/RateManagedMeter.md`. This file only carries what those two don't: what changed since the earlier handoff, what was put off until Combatants, and how Romaji wants the work done.

## 1. Where things stand

- The `Meters` branch is merged into `official` (pull request #6). Meters is implemented and tested.
- Test projects: `Timeline-Test` (98 tests) and `Meters-Test` (436 tests), all passing at the end of the chat.
- The next project in the order is **Combatants**. Nothing in Combatants or Combat was changed in the Meters chat beyond `AbstractCombatant` using the concrete meter types.

## 2. What the earlier handoff got wrong by now

The handoff dated Nov 23 ("Handoff Summary EpsilonCombatEngine") is still right about the goal, the project order and the simulation and clone design. These parts of it are out of date:

| Earlier handoff said | What is true now |
|---|---|
| `RateManager` is a separate class that uses composition, not a meter | It is `RateManagedMeter`, a subclass of `LinearDiscreteMeter`. Its public `SetDerivative` throws; the rate only changes through `Add`, `Remove` and `Replace` |
| The tie rule for equal strength is open | Settled: the strongest source sets the tick rate, and a tie goes to the smallest tick rate (fastest) |
| "Sum semantics" is an open risk | Settled: the true rate is the exact sum of each source's amount per tick divided by its tick rate. What the chosen tick can't deliver goes to a spillover meter and comes back as leap years |
| `ModInstance` is changed with `with` | `with` can't change it. Its properties are set only by the constructor, which also works out `Magnitude` and rejects a tick rate of zero or less |
| The Timeline is not changed | Two small changes were accepted: `MeterBookkeeping` in `PriorityRank`, and `TransitionData.CompareByCrossing` |
| `Rational<long>.CreateChecked` in `ModInstance` is a risk | Conversions go through `RationalConversion`, which was written because Rationalz converts badly (it drops the part below 1 even when converting to a double, and its arithmetic wraps silently on overflow) |
| A clone has no `Occurring` subscribers | Subscribers are carried over by `Timeline.RewireAllEvents`, which throws if a subscriber wasn't cloned. So every subscriber has to be a method of an object that is cloned |

## 3. What Meters gives Combatants

Kept short on purpose; the two documents above have the detail.

- **Meter types:** `InstantChangeMeter`, `LinearContinuousMeter` (never an integer type), `LinearDiscreteMeter`, `RateManagedMeter` (whole numbers, several sources at once), `StatModificationMeter`, `SpeedMeter` with `MaxStatAggregator`.
- **Events that change meters,** all an `IMeterChangeEvent`: `InstantChangeEvent`, `TempInstantChange`, `TempContinuousChange`, `TempRMMChange`. The creators `TempContinuousChange.CreateEventFromLerp` and `TempRMMChange.CreateEventFromTickedLerp` pick the right one for "this much over this long". None of them put themselves on the timeline.
- **Threshold events:** `ReachThresholdEvent` and `DiscreteReachThresholdEvent`.
- **Cloning duty for owners:** whatever owns a `RateManagedMeter` must clone it before the timeline's events are rewired.

## 4. Put off until Combatants

These were raised in the Meters chat and deliberately left for this stage.

1. **The Guard mechanic's temp change.** It starts as an instant drop and then climbs back gradually. Romaji said this is specific to Combatants, so it was not built in Meters. `TimedTempChange` is the base to build it on.
2. **Instant temp changes stacking at a meter limit.** `TempInstantChange` only takes back what actually fit when it applied (`AppliedChange`). Two buffs that both hit the maximum, removed in either order, may not give what a game designer expects. No rule was chosen.
3. **Pass-threshold events.** Meters has `ThresholdPass` on the meters but no `PassThresholdEvent` class. Romaji's call was "if we need to".
4. **A ticked LERP smaller than its tick count.** With `TickRounding.TowardZero`, a change of 3 over 5 ticks gives 0 per tick, so nothing happens. Whether that should throw, or use fewer ticks, was asked and not answered.

## 5. Known limits that were accepted

- On a whole-number timeline a leap year can start up to one time unit early.
- Floating point timelines need "kind" values (whole numbers, or values on a shared binary grid such as 0.5 and 0.25). Awkward values can leave an event a hair off zero.
- The spillover meter's arithmetic is not capped. A capped subclass was offered and declined.
- A what-if `AdvanceTicks` covers the meter but not its spillover.
- `TransitionData` must not be saved when an event is created, because the event is created long before it occurs.
- Not covered by tests: the leap year "bump" past zero when it works against the sources.

## 6. How Romaji wants the work done

**Scope**

- Keep the project order `CoreMetrics → Timeline → Meters → Combatants → Combat → TestMachine`. Meters stay generic: no KOs, abilities, specific stats or status effects.
- Avoid changing Timeline. Don't change `HitQuality`. Don't break existing tests.
- If something about how a feature should work is not written down, ask instead of guessing.
- When a bug is found, fix the bug first.

**Code**

- Cloning: the clone constructor only lets every property be set. `Clone` itself gets the right values (from the `CloneContext`) and fills them in.
- Don't use `init` where a property set in the constructor and read-only afterwards will do.
- No lambdas or other non-object-method subscribers on anything that gets cloned.
- Don't call a floating point type "fractional"; it reads as `Rational`. The word is fine for a part less than 1.

**Tests**

- Each test is self-contained: it builds its own timeline and objects, with minimal helpers, in a file-scoped namespace.
- To wait for one event, subscribe a `MostRecentEventHolder` to it and step until it is filled. Don't scan step reports.
- Don't test things that are true by definition (for example `IsOrdinaryPriority`).
- Run tests with `dotnet run --project Meters-Test` and `dotnet run --project Timeline-Test`. `dotnet test` does not work on this SDK.

**Working together**

- Romaji commits; Claude never does.
- Files Claude writes get exactly `/// <remarks>Claude written, Romaji </remarks>`. Romaji finishes the line after reviewing.
- Romaji writes a project first and its unit test project after, on a branch per concrete idea. Combatants-Test would follow the same pattern as `Meters-Test` (copied from the `Timeline-Test` project file).
- History cleanup: commits starting with `PST` are fixups, a commit's set of files shouldn't grow when things are folded in, each commit keeps one idea, and the plan is given as a rebase list off `official` plus the reasons.

## 7. Files to read for Combatants

- `CombatNotes.md`, especially the Meters section and the customization points (`PriorityRank`, `MeterTypes`).
- `Meters/RateManagedMeter.md` before touching or owning a `RateManagedMeter`.
- `Combatants/`: `AbstractCombatant.cs`, `AbstractTurnCard.cs`, `CurrentTurnHolder.cs`, `Enums.cs`, `TurnClashException.cs`.
- `Meters/IMeterChangeEvent.cs`, `Meters/TimedTempChange.cs` and `Meters/SpeedMeter.cs` for the parts Combatants will use most directly.
- `Meters-Test/` for the test style, for example `TempChangeTests.cs` and `SpeedMeterTests.cs`.
