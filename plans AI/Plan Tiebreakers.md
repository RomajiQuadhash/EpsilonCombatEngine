# Plan: events that tie, and which ties need an order

Dec 3, 2026 · written by Claude from a survey and Romaji's decisions in the chat about it

This is a note for later, not work that is under way. It says which events on the timeline are put in order by their UUIDs, which of those ties could change a fight now or once more is built, and what to do about each. Nothing here has been built.

## What happens

When two events are due at the same moment, `OkazoComparator` puts them in order by priority, then by transition data, then by a tiebreaker of their own (`IOkTiebreaker`), and last by UUID. A UUID is `Guid.NewGuid().GetHashCode()`, so it is different every time a fight is run, whatever the seed. A clone keeps its original's UUID, so within one run a fight and the AI's copies of it agree. Two runs of the same seed don't.

Every roll comes from `SeededCombatRng`, and nothing else in the engine is random. The UUID is the only thing a seed doesn't reach.

## Decisions (Romaji)

- **A UUID is not to mean anything for combat.** It isn't drawn from the seeded RNG, it isn't counted up from a shared counter (that is shared state), and it isn't saved in a replay.
- **A tie that could change the fight gets a set order.** A tie that can't is left to the UUID: one of the two just has to go first.
- **A replay is then a seed and the inputs.** That holds once every tie left to the UUID is one that can't change the fight.
- **Not every tie that matters should get a tiebreaker.** Some need more handling than an order, and turns that overlap are the main one (below).

## What was measured

All 27 scenarios, seeds 1 to 5, both timelines, with the AI playing both sides: 270 fights.

- **34 kinds of pair** had their order settled by UUID. 94 of the fights, all of them Examples, had none.
- **No fight ended differently.** Each of the 270 was played three more times, and the last lines (everyone's health, how it ended and when) were the same every time. So nothing below changes a fight today, as far as these scenarios show.
- **The log does differ** from run to run, in the order of lines at the same moment. Coven with seed 3 shows it: the two parts of a Zap land on Mira as 10 then 4 in one run and 4 then 10 in the next.

To see a difference, run this twice and compare:

```
1..400 | ForEach-Object { 1 } | dotnet run --project TestMachine -- scenario/Battle/02-coven --seed 3
```

The counts below are how often the comparator was asked, the AI's simulated fights included. They say how common a tie is, not how many times it happened in a fight.

## The ties, by what to do

### 1. Could change the fight: give them an order, or check and then decide

| Pair | Asked | Why it could matter | What to do |
|---|---|---|---|
| Two `InstantDamageEvent` on one health meter | 163 | Both take health away, so the health after both is the same either way. What differs is how much each is credited with when the meter reaches its minimum part of the way through: the second one's `AppliedDamage` is cut short. | Largest first, as damage phases and beats do, then the order they were made in. It matters for damage numbers shown now, and for KO credit later. |
| Two `DamagePhaseEvent` ending on one health meter | 6,805 | Each removal makes the meter work its rate out again, and each ending makes a `GuardHealEvent`. The sum is the same, but whether blending, spillover and the tick in progress come out the same in both orders hasn't been checked. | Check with a test that ends two phases in both orders and compares the meter. If they differ, order them (largest first, to match starting). If not, leave. |
| Two `GuardHealEvent` on one Guard meter, ending (47,420) or starting (501) | 47,921 | The Guard meter counts in `double`. Rates added or removed in a different order can differ in the last bits, and that moves when the Guard reaches 0 by a hair, which can flip some other tie. | Check the same way. If the bits differ, order them by rate and then by when they were made. |
| Two `TempInstantChange` ending on one meter | 9,709 | These are buffs and debuffs on a stat meter with a range of -3 to 3. If the meter clamps as each one is removed, a +3 and a -1 coming off at once end in different places depending on which goes first. | Check what the meter does at its limits when two opposite changes come off together. Order them only if it clamps one at a time. |
| Two `TempRMMChange` ending on one health meter | 10 | Heals over time ending together. Same question as the damage phases. | Decide with the damage phases. |
| Two `BleedEvent` ending on one health meter | 514 | The combatant counts its bleeds, and the last one to end is what lets it be knocked out or die again. The count comes out the same either way. Only which bleed, and so whose, was "the last" differs. | Leave, unless KO credit is built. |
| Two `LeapYearEvent` on one spillover meter | 30 | `LeapYearEvent` has an order against its meter's tick card but not against another of itself. | Read why two can be due together before deciding. It is rare. |

### 2. Don't change a fight now, but will once something reacts to them

| Pair | Asked | What would make it matter |
|---|---|---|
| Two KO thresholds (`DiscreteReachThresholdEvent`, `EnemyKO`) on different health meters | 81,941 | **KO watchers.** Anything that reacts to a KO (an ally that enrages, a count of who is left, a spawn that fills an empty slot) sees the two in an order. Today nothing reacts, and `NoEnemiesRemain` comes after both by priority. The same goes for two players' KOs. |
| Two `InstantDamageEvent` on different health meters | 3,437 | Only through the KOs they cause, which is the row above. |
| Two `GuardStateCard` on different health meters | 3,007 | The card does nothing. It matters when something reacts to a Guard changing state, such as a counter on Stagger. Cards for the same health meter are already in the order they were made. |
| Two `StatusCard` ending | 983 | Nothing reads across statuses now. It matters if one status ending is ever a condition for another. |
| Two `DamagePhaseEvent` starting on different meters | 5,405 | Starting is what Staggers and Breaks a Guard, so it matters if a Break on one fighter is ever watched by another. |

**Suggested order for these, when one is needed:** by the slot of the fighter each is about, lowest first, which is what `TurnCard` and `BeatEvent` already fall back to. It is the same every run and means nothing beyond "someone goes first".

**KO credit** (who gets a KO when two hits land together) is not planned. If it is ever wanted, the first row of section 1 is where it starts.

### 3. Turns that overlap: more than a tiebreaker

Two `TurnCard`s at the same moment already have an order: priority puts players and AI apart, and then the lower slot goes first. So this tie never reaches the UUID. It is here since an order may not be enough:

- **The second to choose sees what the first chose.** With two players that is an advantage for whoever is in the higher slot, and with a player and an enemy it is one for whichever priority goes second.
- **The first one's action can land before the second chooses**, if it takes no time. The second turn is then at the same moment on the clock and in a different fight.
- **The AI scores a turn by playing the fight forward**, so it already plays out the other turn in slot order. If the order is ever changed, its forecasts have to change with it.

What could be done, none of it decided: leave it as slot order and say so in the rules; have both choose before either acts; or keep turns from landing on the same moment at all, by nudging the later-set one. The last two are changes to how turns work, not to the comparator.

`TurnRetimeCard` (51,604 asked, the most widespread: 17 scenarios) is the card that sets a fighter's turn again when its attack ends. Two for different fighters at once each read only their own fighter's speed and change only their own turn card, so either order gives the same result. Leave it.

### 4. Unlikely to matter: leave to the UUID

| Pair | Asked | Why |
|---|---|---|
| Two `LeapYearEvent` on different meters | 137,935 | Each is its own meter's bookkeeping. |
| Two health tick cards (`MeterBookkeeping`), or a tick card and another meter's `LeapYearEvent` | 94,251 | The same. A meter's own tick card and leap year event already have an order. |
| Two `GuardHealEvent` ending on different Guard meters, or one with a `TempInstantChange` or `TempRMMChange` on another meter | 217,621 | Different meters, and nothing reads from one to the other. |
| Two `DamagePhaseEvent` ending on different health meters | 133,744 | The same. |
| Two `BeatEvent` | 104 | `BeatEvent` orders any two beats that will do something. What is left is beats that were abandoned, which occur and do nothing. |
| Animation cues and bundles | 31 | For drawing only. |
| Other temporary changes, bleeds and Guard heals on different meters | 5,991 | Different meters again. |
| Two health cards at `MeterTriggerProgressive`, one with a `ReachThresholdEvent`, or two `ReachThresholdEvent`s on different meters | 15,280 | Not looked into. They were counted as cards with a health meter for a face, and the survey couldn't tell whether the two were for the same fighter. Look before trusting this row. |

## How to prove a tie is harmless

Reading the code says a tie looks harmless. A switch would show it: a debug setting on the comparator that turns the UUID comparison around. Play each scenario and seed with it off and with it on, and compare how the fights end. Any fight that ends differently has a tie that matters, and the two logs show where they part.

This is stronger than playing a fight several times, since it flips every tie at once, where chance only flips some. It belongs in a test and not in a ruleset, and it doesn't make the UUID mean anything: it only checks that it doesn't.

The survey itself was a temporary line in `OkazoComparator`, just before the UUID comparison, that wrote down the two events' types, priorities and whether they were on the same meter. It was done in the scratch copy and taken out again. If it is wanted again, a tie on cards should also record which fighter each card is for, which the first one couldn't.

## What is left out

- **The log's order.** Even with every tie that matters given an order, lines at the same moment can come out in a different order from run to run. If the log has to be the same too (to compare two runs as text, or for a replay that shows the same thing), that is for whatever writes the log to settle, by sorting what happened at one moment. It isn't a reason to order events in the engine.
- **Where the changes go.** Almost all of it is in `Meters`, `Combatants` and `Timeline`, so it goes on `official`.
