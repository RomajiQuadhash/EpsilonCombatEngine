## Current:
### Development Structure
The order of projects is now set: `CoreMetrics -> Timeline -> Meters -> Combatants -> Combat -> TestMachine`

This means that when implementing Meters, eveything is done in the context that it is used by Combatants. If something would be useful to a higher level, implement it there so every Meter has been tested when Combatants are implemented.

Development is to be done in branches that each implement a concrete idea. 
Since the framework is "design as code", sometimes they use an overly abstract class for a concept.
Replacing those with a more specific class now that concrete classes exist is **ALL** you should do in any later project before your current project is implemented **and** tested.
### Function of Each Project
#### Meters
Holds anything where values change over timeline time.
Nothing should be done about the values besides compare them and fire off events.
Don't think about concepts like "KOs", "Abilities", "specific stats", or "Status effects".

Speed is a stat that is treated differently from other stats since it is an "Aggregate meter". Meters whose values participate in combat-wide aggregates (max, min, sum, etc.) are Aggregate meters and register with a corresponding registry object. The registry is shared across the combat and lives at Meters, and all the meters reference it. Objects owning an aggregate meter hold a reference to the registry and register with it on construction.

`RateManagedMeter` is the meter for anything that has several sources of change at once. It is by far the most complicated one, and `Meters/RateManagedMeter.md` explains why it is the way it is. Read that before changing it.

Things that whatever owns meters needs to know:
- **A `RateManagedMeter` has to be cloned by whatever owns it, before the timeline's events are rewired.** Usually nothing on the timeline refers to the meter itself (its events only know its spillover meter), so cloning the timeline alone doesn't reach it, and rewiring throws if it was missed.
- **A `LinearContinuousMeter` never holds an integer type.** Use `double` or a fraction. Whole-number meters are `LinearDiscreteMeter` or `RateManagedMeter`.
- **Meters are changed by events.** `InstantChangeEvent` makes one change. The temp changes (`TempInstantChange`, `TempContinuousChange`, `TempRMMChange`) make a change and take it back off later. `TempContinuousChange.CreateEventFromLerp` makes the right one for "this much over this long", and `TempRMMChange.CreateEventFromTickedLerp` does the same in a set number of ticks. All of them are an `IMeterChangeEvent`, which says which meter they change and whether they have finished. None of them put themselves on the timeline.
- **A threshold outside a meter's minimum and maximum never occurs.** One exactly on a limit does. Moving a limit so that the meter is pushed counts as an instant change.
- **Anything that listens to an event has to be a method of an object that gets cloned too.** Rewiring can't carry any other kind of listener over to a clone.

To run the tests, use `dotnet run --project` with `Timeline-Test`, `Meters-Test`, `Combatants-Test` or `Combat-Test`. `dotnet test` doesn't work with the test packages on the current SDK.
#### Combatants
Combatants hold meters and set up flags of itself and hold intrinsic specialties.

The one thing to be aware of is that they don't commit actions. That is created by the Commanders, they just sit there and raise events if conditions happen to them like killed or KO.

The rules they follow, and the reason for each one, are in `Combatants/Combatants.md`.
#### Combat
This one is mostly "everything else", but there is still an exclusion: UI handling.

You should surface what is going to be needed to draw a UI, but the whole point is that this works whether you're in a terminal, Godot, a web server, anything. Try to keep things flexible so a config file could be used to set names of actions, attack values, modifications of stats, durations, all that.

The rules it follows, and the reason for each one, are in `Combat/Combat.md`.
#### TestMachine
This project is the UI (but not a GUI), a way to test the engine as a system, a sandbox. It is at the top of the list and nothing else should depend on TestMachine.

It is not a game.

What I mean by this is that any games that implement this engine should not do it by sending things into TestMachine. They should do it by interacting with Combat, and build any objects they need as subclasses of those in Combat and read their information from Combat.

### Customization points
While almost everything needs to be built on top of what comes in, there are some intrinsic elements based on what games I plan to make with it. If you are making your game, evaluate with these.

The numbers that tune how battles feel (how much a slow combatant's delays can stretch, the lowest Defense can count as, and so on) are all in `BattleTuning` in CoreMetrics, as exact fractions. This is an exception to the lower projects not knowing what the higher ones do: the file names concepts from Meters and Combatants, but it is at the bottom so that everything can read it and so the numbers can be adjusted together. Only the numbers go there. They are core to the engine, so a fight's config doesn't set them (that is for attack values and enemy properties).

They can be swapped for a whole ruleset, `TuningValues`, read from a file in `tuning/` (`TuningConfig` in ScenarioLoading). Whatever runs the fights chooses the set before building them, with `BattleTuning.Use`: the engine itself never sets it. **That is for testing only:** it lets variants be tried without a build for each. The final version is meant to hardwire one set in, and a game shouldn't offer rulesets to its players. `TuningValues.Initial` is the set the engine was made with. A ruleset can't change while a fight is going on: a real combat holds the tuning from when it is made until its fight ends, and `BattleTuning.Use` is refused in between.

A list of these include (and things you may need to modify)
- `PriorityRank` in `IOkPriority` in Timeline: Reference game specific information. Only add to this list. Don't remove or reorder any of the priorities it comes with: by now the engine itself uses most of them (knock out, death, bleeding, reviving, damage phases, meter changes, meter triggers, bundles, and giving control back), and where each sits relative to the others is part of how those work. `None` is what an event with no priority counts as. `MeterBookkeeping` is what meters use for their own upkeep (a `RateManagedMeter` starting or ending a leap year, or changing its rate at a tick), and it has to stay after the meter limit and trigger priorities, so that a trigger set off by a tick still sees the rate that caused it. A new priority can go anywhere in the order that suits what it is for.
- `MeterTypes` in `Enums` in Combatants: These currently have no functional meaning (just being lookups), but they need to be set before using Actions (in Combat) that are specific to those meters. May have others added.
- `StatusEffects` in `Enums` in Combatants: The names are generic, but most of them do something now, and `Combatant` is where that is: Intangible (can't be dealt damage), Cursed (can't be healed), Paused (what it is dealing stops and its turn is held, and both carry on afterwards), Nullified (its attacks keep running but deal nothing) and Unaware (its turn passes without it, and it gets one when this ends). Silence is only recorded, for Combat to enforce. Sleep counts as incapacitated and does nothing else, and has no waking mechanic. Unlike `PriorityRank`, the order of this list means nothing, so new ones can be added anywhere. A new status is recorded and removed like any other as soon as it is in the list. What it does goes in `OnStatusStarted` and `OnStatusEnded`.
- `CombatStats` in `Enums` in Combatants: Likely, these don't need to be changed unless you're fundamentally changing elements of the system
- `ReasonForRNG` in `ICombatRng` in Combat: I suspect these will not need adding to, except maybe more specificity
- `HitQuality` in `ICombatRng` in Combat: Currently planned as a core part of the mechanics. Do not modify, since it is linked to core game mechanics.
- `PickReplacementTarget` in `BaseCombat` in Combat: who an attack lands on when the one slot it was aimed at is empty. It comes as "the next slot up on that side, looping round", which a game will likely want to replace with a clearer rule of its own.
- Choices, combatants and AI settings: these are what a config file sets (`CombatConfig` in Combat reads them from JSON). A game supplies its own.
- `Effect` in Combat: the kinds of thing a beat of an attack can do, as config describes them. To add one, add an `EffectAction` that does it, and an `Effect` record that makes that action. Only add an action for something no mix of the existing actions can do.
## OLD/Historical:

Why are we looking at copying all of these classes?
It is so that we can duplicate a "combat" (later holding class) to simulate events if a user picks some option. 

To do that smoothly, we'll need to ensure that all the classes involved in the combat simulation can all be duplicated and re-linked to each other systematically.
The interfaces added will tell later classes how to duplicate those classes and how to re-link them.