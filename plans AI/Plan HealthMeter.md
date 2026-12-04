# Plan: HealthMeter

Nov 25, 2026 · written by Claude with Romaji's decisions from the HealthMeter planning chat

> **Source of truth for the design:** `timeline-rpg-combat-design.md`. This file is how that design's defender side is going to be built on top of Meters.

## 1. Meters changes (own branch, first)

All five are done. `Meters/RateManagedMeter.md` has the reasons.

1. **Cloning:** `RateManagedMeter.Clone` calls two protected virtual methods, `CreateEmptyForClone` and `CopyPropertiesForClone`, the same shape as `TimedTempChange`. A subclass overrides those and not `Clone`.
2. **`ModifierGroup<T, M>`:** a class holding the keyed modifiers, the exact sum, and the strongest magnitude with its fastest tick rate. `RateManagedMeter` holds one and delegates `Add`, `Remove`, `Replace` and `Modifiers` to it. A meter that needs more than one category of source holds more than one group.
3. **Two virtual values** that the rate computation reads: the rate asked for (`TrueRate`) and the pace (`PaceTickRate`, the tick rate of the strongest source). The defaults come from the one group. `ApplyRateChange` is protected, so a subclass can say "what I ask for has changed".
4. **Protected `Pause()` and `Resume()`:** while paused, advancing changes nothing, threshold questions are answered as a still meter, the spillover's rate is 0 and there is no tick card. The meter stays subscribed to the timeline, since that is what clears `InstantChange`. A change to the sources while paused takes effect on resuming.
5. **`Add` is virtual.** `HealthMeter` doesn't override it after all, since KO is now a pause (section 2).
6. **Protected `StartFresh(newValue)`:** puts the meter at a value with nothing changing it. It removes every source, drops the tick in progress, forgets any blend, leap year and spillover, and ends a pause. `ModifierGroup.Clear` was added for it, and retires the keys the group has given.
7. **`BattleTuning` in CoreMetrics:** every tuning number in one file, as an exact fraction (CoreMetrics references Rationalz for this). It is a deliberate exception to the lower projects not knowing about the higher ones, and `CombatNotes.md` says so. `SpeedMeter` and `HealthMeter` read it directly; they no longer have fields of their own that point at it.
8. **`ModifierGroupCounter` and numbered keys:** a `ModifierKey` is now a key number and a group number. A group made with a counter takes the next number (from 1); one made without is group 0. `RateManagedMeter` takes a counter only if given one.

Not tested in `Meters-Test`, since no class in Meters uses them: the overridable `TrueRate` and `PaceTickRate`, a subclass calling `ApplyRateChange`, `Pause` and `Resume`, an overridden `Add`, and a subclass's clone. Their first tests are `HealthMeter`'s (section 5).

## 2. `HealthMeter<T> : RateManagedMeter<T, int>` (Combatants)

**References:** Defense, and optionally the Guard meter (a `LinearContinuousMeter<T, double>` whose maximum is the Guard stat and whose minimum must be 0) together with GuardStrength. The Guard meter's maximum and the GuardStrength's base stat are both the Guard stat, so the constructor refuses a pair that differ. `HealthMeter.BuildGuard(timeline, guardStat, minStrengthRatio, maxStrengthRatio, out guard, out guardStrength)` makes both from the one number.

**No Guard:** one constructor takes no Guard and one takes both the Guard meter and GuardStrength. Without a Guard the meter acts exactly as it did before Guard was built: `GuardStat` is 0, `BreakReward` is 1, and nothing is chipped.

**Rates**

- The inherited group holds heals and anything else not reduced by DEF.
- A second `ModifierGroup` holds pre-DEF damage, changed through `AddDamage`, `RemoveDamage` and `ReplaceDamage`.
- `HealthMeter` requires a `ModifierGroupCounter` and makes both groups with it. Every key carries its group's number, so a key from `Add` finds nothing in `RemoveDamage` and a key from `AddDamage` finds nothing in `Remove`. One counter per meter is enough; sharing one across a combat also tells the meters' keys apart.
- The counter and both groups are cloned through the clone context (`ModifierGroup` is combat cloneable). A cloned group keeps its number whatever order things are cloned in, and takes none from the counter. So a clone gives the same keys next as its original would, and neither changes the other.
- Damage is given as a positive amount per tick. `HealthMeter` doesn't check the amount; whatever makes the damage does.
- `DamagePhaseEvent` is what checks: it refuses damage of 0 or less and a duration of 0 or less when it is made. Damage that takes no time is instant damage, which would be a different event class (not built).
- Rate asked for = heal sum + damage sum ÷ `EffectiveDefense`.
- Pace = the stronger of the two groups after dividing, with a tie going to the faster tick rate.
- Damage tick rates come from the attack. What a tick can't deliver is paid back by the spillover, so damage over time is not rounded.

**Defense**

- `EffectiveDefense = max((DEF + guard_term) × mult, MinDefense)`, with `guard_term` 0 when Broken or without a Guard.
- `BaseDefense = max(DEF × mult, MinDefense)`.
- Until Guard is built, `EffectiveDefense` is the same as `BaseDefense`.
- `MinDefense` is 1 for now. That is a placeholder, not a chosen value. It is set in `BattleTuning`.
- A Defense ratio change calls `ApplyRateChange` once. No modifier is touched.
- The Defense meter's `InstantChangeEvt` is a meter event, which rewiring doesn't carry, so `HealthMeter` subscribes in both of its constructors.

**Instant damage:** `ApplyInstantDamage(magnitude)` divides by `BaseDefense` and rounds up.

**Guard**

Sources of damage affect the Guard by themselves. Whatever calls `AddDamage` and `RemoveDamage` does nothing for it.

- **`AddDamage` chips the Guard.** The chip is the source's rate before DEF × `GuardScale` ÷ the GuardStrength multiplier. A Guard above 0 stops at 0 (Staggered). A Staggered Guard is Broken: its floor drops to `GuardBrokenFloor` and the chip goes below 0. A Broken Guard is chipped further.
- **The meter remembers what each source owes back,** by its damage key: `min(what the Guard had, chip)` for a Guard above 0, the whole chip otherwise.
- **`RemoveDamage` starts the heal.** It puts a `GuardHealEvent` for that amount over `GuardHealDuration` on the timeline. Each heal runs on its own. `GuardHealEvent` is a rate change on the Guard meter that can be cancelled.
- **`ReplaceDamage` changes the chip at once,** by the difference between what the new source chips and what the old one did. A stronger one takes more off (stopping at 0 unless the Guard is Broken). A weaker one gives back at once, up to what that source still owed. What is owed changes by what was actually taken or given. It can Stagger the Guard but never Breaks it, since only a source starting does that.
- **`Revive` resets the Guard entirely:** full, not Broken, not healing, with nothing owed to it. Heals that were running are cancelled and the Guard's rate is set to 0, so nothing from before touches it later.
- **Every change of the Guard's state occurs on the timeline.** When the state changes, the meter puts a `GuardStateCard` on the timeline to occur right then, so it is in the StepReports of whatever is running (the real combat or a clone simulating a choice). Its face is a `GuardTransition`: `BecameStaggered`, `LeftStaggered`, `BecameBroken` or `LeftBroken`. It also names the health meter. Staggered to Broken is two cards, and cards made at the same moment occur in the order they were made.
- **Leaving Staggered by healing** is caught by the same threshold event that ends a Break: it is on the timeline whenever the Guard is at 0 or below.
- **A Break ends through a threshold event:** a `ReachThresholdEvent` on the Guard at `GuardRestoreThreshold` (small and positive), direction Up. The floor goes back to 0 and the rate is worked out again. `CurrentGuardState` gives Up, Staggered or Broken.
- **Whole-number timelines:** that event's time has its fraction dropped, so it can occur up to one time unit before the Guard is above 0. Ending the Break then would push the Guard up to 0 for free. So if the Guard isn't above 0 when it occurs, a card looks again one time unit later. A Break can therefore end up to one time unit late, never early.
- `IsGuardBroken` is read from the Guard meter's minimum being below 0. `IsGuardStaggered` is a Guard at 0 that isn't Broken.
- `EffectiveDefense`, `GuardStat` and `BreakReward` are as the design gives them. Instant damage ignores the Guard and doesn't chip it.

**KO and death:** `KnockOut()` pauses the meter, so nothing over time lands afterwards, including a tick that was already in progress. This is why a heal over time can't restore from KO. A dead combatant is knocked out and never revived.

- `Revive(newHealth)` empties the damage group and calls `StartFresh`, so the combatant comes back at that health with nothing changing it. Events that end later remove a key that is gone, which does nothing.
- `IsDown` and `IsIntangible` are tracked separately, and the meter stays paused while either holds.
- Instant changes still go through while down, so whoever applies an instant heal has to check `IsDown` themselves. Whether `HealthMeter` should refuse them instead is not decided.

**Intangible:** public `PauseRates()` and `ResumeRates()`, which call the inherited `Pause()` and `Resume()`. Instant changes still happen while paused, so whoever deals instant damage checks for Intangible themselves.

**`AbstractCombatant.HealthMeter`** is now a `HealthMeter<T>` instead of an `AbstractMeter<T, int>`.

**Clone:** overrides `CreateEmptyForClone` (takes the damage group, the counter, Defense, GuardStrength and the Guard meter from the clone context) and `CopyPropertiesForClone` (copies the down and intangible flags, and takes any pending threshold event from the clone context).

## 3. Events (Combatants)

- **`DamagePhaseEvent<T> : TimedTempChange<T, int>`:** `AddDamage` on apply, `RemoveDamage` on remove. It does nothing for the Guard; the meter handles that.
- There is no `GuardChipEvent`. The chip and the heal are inside `AddDamage` and `RemoveDamage`.
- Heals over time use the existing `TempRMMChange`. Healing never touches Guard.
- **`HealthMeter.CreateKnockOutEvent(threshold, priority)`:** a `DiscreteReachThresholdEvent` for health falling to the threshold (0 for a KO, the minimum for a death while bleeding). When it occurs the meter calls `KnockOut()`. It occurs once, so a revived combatant needs a new one.
- **`HealthMeter.CreateReviveCard(timeToEvent, newHealth, priority)`:** a `Card<T, int>` with the health to come back at as its face. When it occurs the meter calls `Revive`.
- Neither is a new class, since cards aren't meant to do anything but tell their listeners. The meter listens with its own methods, so rewiring carries both to a clone. Like other events, neither is put on the timeline by the method that makes it.

## 4. Build order

1. Done: Meters changes (section 1 and its tests).
2. Done: `HealthMeter` with Defense only, `DamagePhaseEvent`, and `Combatants-Test` (22 tests, run with `dotnet run --project Combatants-Test`).
3. Done: KO and death (`KnockOut`, `Revive`), `StartFresh`, and `BattleTuning`. `Combatants-Test` is at 30 tests.
4. Done: Guard inside `HealthMeter`, the knock out event and the revive card. `Combatants-Test` is at 60 tests.

## 5. Tests for HealthMeter

Each self-contained, checking `MidAdvanceRateChanges` is 0.

`HealthMeter` is the first class with a second `ModifierGroup`, so these are also the first tests of the overridable `TrueRate` and `PaceTickRate` and of a subclass calling `ApplyRateChange`. `Meters-Test` only tests `ModifierGroup` by itself, since no class in Meters has two groups.

- One damage source delivers exactly `rate × duration / DEF`, including a rate that doesn't divide evenly.
- +1 ATK against +1 DEF gives neutral damage.
- Two damage sources with different tick rates: the stronger sets the pace, and removing it hands the pace to the other.
- A heal is not divided by DEF, and a heal stronger than the damage after dividing sets the pace.
- A DEF change mid-tick changes the remaining damage, touches no modifier and starts no blend.
- A DEF change that makes the other group the stronger one hands the pace over.
- Damage that doesn't divide evenly by DEF is still delivered exactly over time, through the spillover.
- The `MinDefense` floor holds.
- Instant damage uses base DEF, ignores Guard and rounds up.
- `KnockOut()`: nothing over time changes the health afterwards, including the tick in progress.
- `Revive()`: the health jumps to the given value, every source and the leftover tick are gone, a leap year is forgotten, a threshold on the way occurs, and late removes are harmless.
- Down and Intangible together keep the meter paused until both have ended.
- Pause and resume: the tick resumes at the same point, the spillover doesn't move, and no threshold event fires while paused.
- An instant heal while paused that crosses a threshold fires that threshold's event once.
- A source added or removed while paused changes nothing until the resume, and then takes effect.
- A pause that starts while a rate change or leap year is waiting for a tick still makes that change at the right tick after resuming.
- A clone taken while paused is paused, and resumes separately from the original.
- A clone mid-damage continues identically, and a DEF change on the clone doesn't touch the original.
- With Guard: the bonus applies while up, a Break multiplies running damage by exactly `BreakReward`, and it reverts when the restore threshold is reached.

## 6. Tuning values still to choose

All of these go in `BattleTuning` in CoreMetrics as they are chosen.

All five are in `BattleTuning` now. These are placeholders, not chosen values: `MinDefense` (1), `GuardScale` (1) and `GuardHealDuration` (20, provisional: long enough to work on a whole-number timeline). `GuardBrokenFloor` (-1,000,000,000) and `GuardRestoreThreshold` (1/1,000,000) only need to be "very low" and "just above 0".

*made with Claude*
