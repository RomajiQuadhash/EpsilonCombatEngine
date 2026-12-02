# Why Combat is the way it is

Combat is where combatants, a timeline and a set of options turn into a fight that can be run: who is in it, whose turn it is, what an attack does, when it is over, and what any of it is predicted to lead to. This explains what each part does, the rules it follows, and why each rule is what it is.

It does not draw anything. It says what happened and where things stand, as data, and whatever shows the fight decides how. Nothing here knows whether that is a terminal, a game engine or a web page.

## The pieces, in one place

| Piece | What it is |
|---|---|
| `BaseCombat` | The least a combat can be: the combatants and their commanders, slots, the turn loop, a clock, and a clone to simulate on. |
| `Combat` | Everything else: how a fight ends, predictions, and what a UI is told. It only works with actions, and never sees a Choice. |
| `Action` | One thing a combatant does, with parameters. Found by the combatant's slot, so one action applies to a combat or to any clone of it. |
| `Choice` | An Option a combatant can pick. Fixed by config. It makes the several Actions that picking it is. |
| `BeatAction`, `BeatEvent` | One moment of an attack: the action puts the event on the timeline, and the event applies the actions it holds when it occurs. |
| `HitEvaluatorAction` | Rolls to hit one target, and applies the actions it holds for a Miss, a Barely, a Normal or a Direct Hit. |
| `FightEndWatch`, `FightEndCard` | What ends the fight: two watching events for the rules, and a card for an escape or a scripted ending. |
| `SeededCombatRng`, `SimulationRng` | The RNG for a real fight, and the one for a simulation, which isn't random. |
| `ChoiceCommander` | A commander that holds its combatants' Choices and decides by picking among them. |
| `RandomCommander`, `ScoringCommander`, `PlayerCommander` | Three of those. |
| `ListCommander` | A commander that is handed its turns in advance, as actions. |
| `CombatConfig` | Choices, combatants and AI settings read from JSON. |
| `AttackWorking`, `CombatMeters` | The arithmetic of an attack, and the meters a combatant only holds. |

## Slots

A slot is a place a combatant can be. For now a slot is a combatant's UUID: whatever is registered with that UUID is in that slot.

*Why slots and not combatants:* an action or an attack names a slot. That is what lets the same action be applied to a combat and to its clone, and what lets an attack that is already wound up land on whoever is standing there when it arrives.

- **Tagging out** is removing one combatant and registering another with the same UUID.
- **Nothing that already exists carries over** to whoever enters a slot. `RemoveCombatant` has the old one leave the fight (see "Leaving the fight" in `Combatants.md`), so everything of it ends.
- **Anything still to come affects whoever is there.** An attack's beats look up their target slots when they occur.

`EnemyCap` is the most combatants that aren't player controlled a combat holds at once. `TryRegisterNewCombatant` returns false past it. `RegisterNewCombatant` throws, for when being over the cap is a mistake.

*Why registering refuses some combatants:* one made with another timeline, another turn holder or another speed aggregator would go wrong later without saying why.

## Running a fight

```
Step()        runs the timeline to its next stop, then deals with a turn if one started
SubmitTurn()  applies the actions for the turn that is waiting, all or none
Run()         loops Step, and asks the commander whenever a turn is waiting
```

`Step` says one of three things: time moved on, a turn is waiting, or the fight has ended.

*Why steps:* `Run` waits inside a commander for its answer. A terminal can do that. A game's own loop, or a server, can't, so it calls `Step` and answers a waiting turn with `SubmitTurn` when the player has chosen.

### Time

The timeline has no clock: every time on it is "from now".

- **A simulation keeps one,** `Clock`, by adding up how far each step moved. Every clone starts at 0, so a forecast says how long from now something happens.
- **A real combat's `Clock` is always 0.** *Why:* a real fight can go on for a long time, and a count that had been growing all the while would be at its least exact just when a simulation needed to add small times to it. Starting each clone at 0 keeps those times where precision is best.
- **`TimeAdvanced` says how far the timeline moved,** each time it does. Something that wants to know how long a fight has taken adds that up for itself.

### A turn

A combatant's turn card puts the combatant in the turn holder and halts instant action, so the timeline stops right after. Then, with the timeline Open:

1. **The combatant is taken out of the turn holder.** *Why first:* every clone made for this turn then starts with nobody holding it.
2. **If it has no commander, or isn't able to act (it is asleep), the turn passes.** Nothing is scheduled.
3. **Otherwise it waits for its actions.** `Run` clones the combat, hands the commander the clone of its combatant, and applies what comes back.
4. **The actions are applied in order, all or none** (below).
5. **Everyone who should have a turn coming and doesn't is given one** (below).

*Why the turn is handled after the pass and not when `TurnStarted` is raised:* a commander decides by simulating, a simulation needs a clone, and a timeline can only be cloned while it is Open.

- **A turn is all or nothing.** The actions are tried in order on a clone first. If any one of them isn't allowed there, none of them is applied to the real combat, and the turn is still waiting so that something else can be submitted. `TrySubmitTurn` says which action and why. `SubmitTurn` throws.
- **A turn's actions have to be for the combatant whose turn it is.** One that isn't gets the whole turn refused.
- **A turn that schedules nothing is refused too.** If the actions would leave the combatant up with no turn card, `SubmitTurn` throws `MissingTurnException`. *Why:* nothing would ever make it act again, which is wrong for one that is up. One that goes down during its own turn is fine.

*Why all or nothing:* one thing a combatant chooses can be several actions, such as a cost here and damage there. If one part can't happen, the choice as a whole shouldn't half-happen.

*Why on a clone, and not checked one by one:* an action can be refused only because of one before it, such as a second cost that the first left too little for. Trying them in order is what catches that.

This is a last line of defense. What a commander or a player is offered comes from `Candidate.AllFor`, which already leaves out anything that isn't allowed, so a refused turn means something built an action by hand without checking.
- **An Unaware combatant can't take a `TakeTimeAction` or an `AwaitArrivalAction`,** and every Option has one of the two. *Why a separate check:* it is still active, since it carries on with what it was doing, so the check every action has lets it through.

### Who is given a turn

After every pass, any combatant that is able to act, has a commander, isn't Unaware and has no turn scheduled gets one:

- **after the First Turn Delay** (`BattleTuning.FirstTurnDelay`, provisionally 30) if it was there when the fight started and this is its first;
- **after the Standard Delay** (`BattleTuning.StandardDelay`, provisionally 10) otherwise: after a revive, after waking up, or after joining a fight under way.

Both are stretched by the combatant's speed, like any other delay.

*Why the first one is longer:* so that speed matters more at the start of a battle.

**A slot can have a first turn delay of its own** (`SetFirstTurnDelay`, `firstTurnDelay` in config), which replaces the First Turn Delay for the combatant there and is stretched by its speed the same way. It only counts for the first turn of one that was there at the start, and is forgotten when that combatant is removed.

*Why:* combatants with the same speed otherwise all start at the same moment. A fight can stagger them without making speed part of it, which matters where speed is a mechanic to be introduced later.

*Why Unaware is left out:* Combatants gives an Unaware combatant a turn the moment it stops being Unaware. A second one from here would stop that from happening.

*Why a sleeping combatant's turn isn't rescheduled when it passes:* it isn't able to act. It is found in the pass after it wakes.

A combatant with no commander is never given a turn. There is no "do nothing" commander: no commander does the same.

## Actions and Choices

An **Action** is generic and takes parameters: a damage action can be handed any power. A **Choice** is an Option someone picks. It is set by config and fixed, so nobody picking one decides how strong it is. A commander builds the actions it hands back from its combatant's Choices, with `Choice.CreateActions`.

**Options are molecules and Actions are atoms.** An Option is several actions, taken together or not at all. An action does one thing, and no action does what a mix of other actions could.

*Why:* with one action for "an attack", every new thing an attack could do meant changing that action. With atoms, a new Option is a new mix, and a new action is only needed for something really new.

| Action | The one thing it does |
|---|---|
| `TakeTimeAction` | Uses up the turn: schedules the combatant's next one. Every Option has exactly one of this or `AwaitArrivalAction`. Waiting is this alone. |
| `AwaitArrivalAction` | Uses up the turn by waiting on one of the combatant's own meters: it can set the meter moving, and the next turn comes when the meter reaches or passes a target, or when the estimated time is used up. |
| `SpendMeterAction` | Takes an amount from one of the combatant's own meters. |
| `RequireMeterAction` | Changes nothing. Refuses unless a meter is inside a range. |
| `EscapeAction` | Puts the card that ends the fight with `Escape`. |
| `BeatAction` | Holds actions until a moment later on, and applies them then. |
| `HitEvaluatorAction` | Rolls to hit one target, and applies one of four lists of actions. |
| `ChanceAction` | Rolls a chance, and applies the actions it holds if it comes up. |
| `DamageOverTimeAction`, `BleedAction`, `InstantDamageAction` | The three kinds of damage. |
| `InstantHealAction`, `HealOverTimeAction`, `ReviveAction` | Healing, and bringing back someone knocked out. |
| `ChangeStatAction`, `ApplyStatusAction`, `ChangeMeterAction` | A stat change, a status effect, a change to a meter. |
| `AnimationAction` | Changes nothing in the fight. Puts a start card and an end card for something to be played between. |

The ones from damage down are `EffectAction`s: one thing done to whoever is in one slot, at the moment the action is committed.

**Waiting for a meter to arrive.** `AwaitArrivalAction` takes a meter, a target, the direction to arrive from, a rate and an estimated time.

- It schedules the turn for when the estimated time is used up, and puts a watch on the meter (`ArrivalEvent`, or `DiscreteArrivalEvent` for a meter that moves in whole steps). When the meter reaches or passes the target, the watch brings that turn forward to now.
- With a rate other than 0 it sets the meter moving for the estimated time. The change stops when the turn comes, whichever way it came. Only a meter that changes smoothly (Vibe) can be set moving. With a rate of 0 it only waits, which works on any of the meters.
- The estimated time is not stretched by speed. Whatever fills in the rate decides how long it should take.
- **The direction is given, not worked out from the rate:** `Up` for rising to the target or above it, `Down` for falling to it or below it, `Both` for getting there from whichever side. A meter already at or past the target in that direction is refused whatever the rate is, so wanting a certain amount of Rage is refused for one already further into Rage, even if it is growing calmer. It also means nothing can take this turn after turn with no time passing.
- The watch only counts while the turn it would bring forward is still the one the combatant has coming. After that it stays on the timeline and does nothing, as a death watch that is no longer wanted does.

*Why one action:* the change, the wait and the check only make sense as one thing. What ends the change is the turn coming, and what brings the turn is the meter the change is moving. No config builds one yet: `Choice.CreateActions` always ends with a `TakeTimeAction`, so this is for an Option made in code.

`Choice.CreateActions` puts an Option's actions in this order: each range a meter has to be in, each cost, the escape if it is one, a `BeatAction` for each beat, and the `TakeTimeAction` last.

- `WhyNotAllowed` says whether one action could be taken, without taking it and without throwing. It asks the same question `CommitAction` does, so the two always agree.
- `WhyNotAllowedTogether` asks it of several actions in order, and `TryCommitTogether` takes them all or none. These are the ones to use for an Option. Both try the actions on a clone first, the way a turn does.
- **Three actions hold other actions:** `BeatAction`, `HitEvaluatorAction` and `ChanceAction`. What they hold isn't checked until it is applied, since it depends on how things are then. One that isn't allowed at that point is skipped, and the rest still apply.
- **The commander holds the Choices, not the combat.** A `ChoiceCommander` keeps the Choices of each combatant it commands, by slot, and hands back actions. The combat only ever works with actions.
- `Candidate.AllFor` lists everything a combatant could do right now with some Choices: each Choice with each set of targets it could be aimed at, leaving out what isn't allowed. A `ChoiceCommander` picks from that with the Choices it holds (`CandidatesFor`), and something that drives the combat with `Step` calls it with its own.
- **Choices are kept by slot,** since a commander is only handed a clone of its combatant and the slot is what the two share. Whoever puts a new combatant in a slot sets its Choices.

*Why the commander:* a Choice is how something decides, and deciding is the commander's job. Keeping them out of the combat means the combat has one thing to check and apply, and anything that can produce actions can drive it.

## Attacks

"Attack" covers anything made of beats and effects: healing and buffs too.

### Nothing is fixed when it is chosen

Each `BeatAction` puts one `BeatEvent` on the timeline, at the stretched windup plus the beat's offset, holding the actions for that beat. The first one makes the attack's bundle. None of the damage exists yet.

When a beat occurs it applies the actions it holds, which read the attacker as it is at that moment and make what the beat does, to start at once.

*Why:* the attacker's side is meant to be fixed when the damage starts and not when the move is chosen. A damage phase's damage is fixed as the phase is made, so the phase can't be made any earlier than that. It also means an attack doesn't half-land after its attacker has gone down in the windup: only damage phases and bleeds are stopped by their attacker going down, and instant damage, status effects and stat changes scheduled ahead would still have arrived.

### What a beat does when it occurs

If the attacker is down or has left, nothing. Otherwise it applies its actions in order. For a beat that rolls to hit, those are one `HitEvaluatorAction` for each target:

1. **It finds who is in its target slot.** For an attack aimed at one slot that is now empty, `PickReplacementTarget` picks someone else: here the next slot up on that side, looping round. An attack aimed at several slots skips the empty ones.
2. **It rolls to hit** (below), and for the quality of the hit.
3. **It applies the list of actions it holds for that outcome:** one each for a Miss, a Barely, a Normal and a Direct Hit.

What is in the four lists is up to whatever built the evaluator. `Choice.CreateActions` fills them like this:

- **Miss:** nothing, so a miss does nothing at all to that target. If the attack names a miss animation (`missAnimation` and `missAnimationTime` in config), an `AnimationAction`, which puts a card with the `AnimPhaseStart` priority where the miss happens and one with `AnimPhaseEnd` when it is over.
- **Barely:** each of the beat's effects, with the power of any damage multiplied by `BarelyMultiplier`.
- **Normal:** each of the beat's effects.
- **Direct:** each of the beat's effects, and then the instant damage of the Direct bonus.

An effect with a chance of its own is wrapped in a `ChanceAction` in each list.

*Why the outcomes are lists of actions:* an attack that does more than one thing on one roll needs no action of its own. Everything that shares the roll goes in the list. An attack on several targets has one evaluator for each, so each target gets its own roll.

A beat that can't miss, or one on the user itself, holds its effects directly, with no evaluator.

Each effect is made through the combatant's own creators, so that the attacker owns it the way it owns anything it deals.

*Why `PickReplacementTarget` can be overridden:* a game will likely want a clearer rule than "the next slot up".

### What the attacker's state does to a beat that hasn't come yet

| The attacker is | The beat |
|---|---|
| knocked out, dead or gone | is abandoned. It still occurs, at once, and does nothing |
| Paused | waits, and carries on afterwards with the time it had left, like the attacker's turn |
| Nullified | happens, but `InstantDamageAction` deals nothing. Its damage phases are kept from landing by the attacker itself |
| Unaware | happens as usual |

*Why an abandoned beat still occurs:* an event can't always be taken off the timeline right away, and the attack's bundle is waiting to hear from it. This is what a damage phase that is ended early does too.

An attack that is abandoned before its first beat doesn't show at all: the beat ends the attack's bundle before it has started.

### Damage

```
attack   = the user's Attack with its buffs and debuffs, as it is when the beat occurs
total    = power × attack × the quality's multiplier
per tick = total ÷ the number of ticks, to the nearest whole number, and at least 1
```

The health meter does the rest: it divides by the target's Defense and Guard as they are while the damage runs, and chips the Guard.

- **With Attack equal to Defense and no Guard, an attack takes its power in health.**
- **A combatant with no Attack stat counts as an Attack of 1,** so power alone decides.
- **There are no elements.** One Attack and one Defense cover everything.

*Why at least 1 per tick:* a damage phase has to deal more than 0, and an attack that landed should do something.

### The hit rate

```
r        = the attacker's Precision ÷ the target's Evasion, both with their buffs and debuffs
x        = ln r,  L = ln(AccuracyBonusMax),  p = AccuracyBonusSharpness
bonus    = exp( x ÷ (1 + |x ÷ L|^p)^(1/p) )
hit rate = the attack's accuracy × bonus, kept between MinHitRate (1%) and MaxHitRate (200%)
```

- **Near r = 1 the bonus is r itself,** whatever the maximum is. The maximum only sets where the line bends, and the sharpness how late.
- **It never passes `AccuracyBonusMax`** (provisionally 3) or goes below one over it, and swapping the two stats gives exactly one over the bonus.
- **If the target has no Evasion,** r is the attacker's Precision multiplier: what its buffs come to, not the stat. **If the attacker has no Precision,** r is one over the target's Evasion multiplier. If neither has one, r is 1.
- **The logs are taken of each whole number separately and subtracted.** *Why:* the stats and the constant are fractions, and dividing first can lose the small part before the log is taken.

*Why this shape and not a power of the maximum:* a curve like `max ^ ((r − 1) / (r + 1))` only tracks r near 1 for one particular maximum. Change the maximum and the middle of the curve changes with it.

The hit rate is floating point, since the bonus isn't a fraction and the RNG takes a `double` anyway. Damage stays exact.

### Hit quality

The hit evaluator rolls once against the hit rate to hit at all. Anything of 100% or more always hits. Then `GetHitQuality` halves the hit rate and rolls it twice: both miss is Barely, one hits is Normal, both hit is Direct. So 100% and 200% are meaningfully different.

These are what `Choice.CreateActions` puts in the evaluator's lists:

- **Barely** has `BattleTuning.BarelyMultiplier` (7/10) of the power.
- **Direct** adds instant damage of `BattleTuning.DirectBonus` (2/5) × the power of all the beat's damage × Attack. It is before Defense like every other amount, and the Guard has no say in it, so it usually comes to more than two fifths of the damage dealt.
- **The Direct bonus is the only random variance in damage:** `DirectBonusVariance` (1/10) either way. Damage over time is exact, so predictions are.

To make the Direct bonus settable per attack, `AttackParameters.DirectBonus` is used when it is given, in place of the one in `BattleTuning`.

### Same-moment order

- **Beats due at the same moment go largest damage over time first,** the same rule damage phases have, so the biggest is the one that Staggers a Guard and whatever starts with it Breaks it whenever that is possible at all.
- **Equal damage goes by slot, lowest first, then by beat.**

*Why a rule for equal damage:* without one the order fell to the events' UUIDs, which are different every run. The order beats occur in is the order their dice are rolled in, so the same fight from the same seed could go differently.

### The bundle

An attack shows as one bundle, with a face that says which attack, by whom, at whom. The attack's first `BeatAction` makes it, and the others add their beats to it: they find it by the face, which every beat of one attack shares. As a beat occurs, whatever its actions make joins the bundle (`BaseCombat.StartEvent` sees to that, so no action has to know about bundles), before the beat tells its listeners. So the bundle runs from the first beat to the end of the last thing the attack started.

A pause ends the attacker's bundles and makes new ones with the same face. So a beat finds its bundle by the face each time, and never holds on to the bundle itself.

## The other meters

A combatant only holds MP, Charge, Progression and Vibe. Combat is what knows what they are for.

- **MP and Charge** build up over time and are taken from all at once.
- **Progression** only moves when something adds to it.
- **Vibe** runs from full Rage (-1) to full Focus (1).
- **An Option can cost meters:** a `SpendMeterAction` for each. The cost is paid when the Option is chosen, whatever becomes of it. Not enough means the Option isn't allowed.
- **An Option can require a meter to be inside a range:** a `RequireMeterAction` for each. That one rule is how Progression opens and closes Options and how Vibe gates them.
- **Silence means no MP can be used.** A Silenced combatant can't take anything with an MP cost, and can take anything without one.
- **`ChangeMeter`** is the effect that adds to or takes from a target's meter.

Vibe has its meter and the range rule and nothing more yet. An action that spends time moving it, with the turn coming back when the Vibe arrives, is for later.

## How a fight ends

In this order:

1. **A player is dead:** the fight is lost (`Killed`).
2. **Otherwise, a player is bleeding:** the fight stays open, whatever else is true.
3. **Otherwise, every player is knocked out:** the fight is lost (`DefeatedKO`).
4. **Otherwise, every enemy is knocked out or dead, or an enemy whose death wins the fight is dead:** the fight is won (`Victory`).

A player is a combatant with `IsPlayerControlled` true. A revive that is still to come for an enemy doesn't hold the fight open. A combat with no enemies in it is never won, and one with no players is never lost.

*Why bleeding holds it open:* the bleed can still kill, and a death has to win over the other endings.

**An enemy's death can win the fight.** `SetDeathWins` marks a slot (`deathWins` in config), and the moment the enemy there is dead the fight is won, whoever else is still up. It is checked with the usual win, so a loss at the same moment still comes first and a bleeding player still holds the fight open. A player's slot is never counted. Clones keep the marks, so a forecast knows that a kill wins.

*Why:* some fights are won by killing one of them, such as enemies that revive each other faster than they can all be knocked out. Knocking them all out still wins as well.

### Two watching events

A `FightEndWatch` sits on the timeline for the whole fight. It has no time (Never) until its combat says its ending is due, and is due at once while it is. One watches for a loss, with the `AllPlayerKO` priority. One watches for a win, with `NoEnemiesRemain`. When one occurs it terminates the timeline.

*Why they read the combatants and don't listen for knock outs:* a combatant can go down in several ways, and reading covers all of them.

*Why they halt instant action:* the timeline picks instant actions only from the events that became due during the pass. A watch that became due would run right then, ahead of events at that same moment that were already on the timeline, whatever its priority. A revive card due at the moment of the last knock out would come too late to matter. Halting makes the watch wait to be sorted with everything else at that moment, so its priority decides.

### Escaping and scripted endings

`PlayersCanEscape` and `EnemiesCanEscape` say which sides may, each by itself. Neither may unless it is set. `EscapeAction` puts a `FightEndCard` on the timeline after its windup. It doesn't use up the turn by itself: an Option to escape is that and a `TakeTimeAction`. If the escaper is still able to act when the card occurs, the fight ends with `Escape`. If not, nothing happens.

`CreateFightEndCard` makes the same kind of card for an ending a game decides by itself.

`NoEvents` still means a bug in a real fight: every combatant that can act has a turn coming.

## Cloning and simulations

`CloneForSimulation` copies the timeline with its events, every combatant, and what they share.

- **Order:** the combat registers its own empty clone in the context, then the timeline is cloned, then each combatant, then the events are rewired. *Why the combat goes first:* some events on the timeline name the combat, and ask the context for its clone as they are cloned.
- **Commanders are not cloned.** In a clone nobody takes a turn. Each turn that comes is noted (`TurnsNoted`) and passes.
- **The clone's RNG is a `SimulationRng`.**
- **Whoever listens to the combat's own events is not carried over,** the same as a combatant's `TurnStarted`.
- **A clone of a fight that hasn't started hasn't started either.** It sets itself up on its own first step.

A simulation runs until its timeline runs out of events or its fight ends. Running out is how one normally ends, so `NoEvents` is fine there.

*Why not stop when the last damage phase ends:* health can settle a while after the last hit, and that can knock someone out.

### The simulation RNG

It isn't random, so that the same simulation always says the same thing.

- **An attack with one roll to hit always hits, and every hit is Normal.**
- **Each hit of an attack that rolls several times is a chance like any other.** It lands whole if its hit rate is at least `GuaranteedChance`. Below that it counts for its hit rate as a share: its amounts are scaled by it, and anything that is all or nothing (a status effect, a revive) is left out.
- **A range gives its middle.**
- **A chance happens only at or above `GuaranteedChance`,** 9/10 unless set: "pretty sure this will happen".
- **A chance below that doesn't happen, but `FuzzyOutcome` gives the chance as the share to count,** for an effect that can be applied in part. A stat change can. A status effect can't.
- **A commander's own decisions still come from the real RNG.**

*Why one hit of several isn't simply assumed to land:* over several hits, counting each for its share comes to what the attack is expected to do. Calling every one a hit would promise more than a multi-hit attack usually delivers.

## Predictions

A prediction is the real thing run forward on a clone. There is no separate estimating code.

- `ForecastFor` clones, applies some actions, runs to the end, and does the same with no actions. What the actions do is the difference between the two.
- **An outcome says,** for each combatant: its health and state at the end, whether it went down and when, when it would next be able to decide, and each change of its Guard's state. The Guard meter's number is never given.
- **Every "when" is how long from when the forecast was made.**
- **"Next able to decide" is how far a prediction can be trusted.** Past that, someone else gets a say.
- **An outcome says how much damage and healing each combatant took** (`DamageTaken`, `HealingTaken`), read off its health meter every time something occurs. *Why:* health shows 0 for anyone down, so a hit on someone who goes down either way would otherwise leave no trace. Damage and healing running at the same time only count for what they come to together.
- `BleedOutlookFor` says whether a bleeding combatant dies if nothing is done: not bleeding, bleeding, or fatal.
- **The forecast of doing nothing is kept.** Every other forecast is compared with it and `BleedOutlookFor` reads it, so it is asked for far more often than it changes. The combat hands the same one back until something changes: a step, actions applied, an event put on the timeline, a combatant coming or going. A clone made in the meantime starts with it.

*Why it can be trusted:* `BaseCombat.ChangeCount` goes up on each of those, and the kept forecast is only good for the count it was made at. The number of events on the timeline is checked too, which catches an event added without going through the combat. A change made directly that adds no event, such as setting a meter, isn't noticed: `ForgetForecast` is for that.

## Commanders

A commander is only ever handed a clone, and hands back actions.

- **`RandomCommander`** picks at random among what its combatant is allowed to do.
- **`PlayerCommander`** hands the decision to an `IPlayerInput`. It is for `Run`. Something that drives the combat with `Step` needs no commander of this kind.
- **`ScoringCommander`** forecasts and scores.
- **`ListCommander`** is handed its turns in advance, each the actions to take, and uses one up per turn. It holds actions and not Choices, so it isn't a `ChoiceCommander`. When the next turn isn't allowed it hands it back anyway and the combat throws, unless it was told to wait, in which case it waits for the Standard Delay and tries the same turn next time.

*Why throwing is the default:* the list is mostly for tests, and a test whose script has gone wrong should fail where it went wrong and say which action was refused. Waiting is for a set sequence that plays once the fight allows it.

A commander with nothing to choose from, or a list that is used up, waits for the Standard Delay, so that its combatant always has a next turn.

### How the scoring commander scores

Everything is in one unit: equivalent loss of health, as a percentage of maximum health.

1. **List the candidates.** With more than `CandidateLimit`, only that many are looked at, picked at random.
2. **Forecast each,** against doing nothing.
3. **If the forecast ends with its side winning, that is the whole score:** `VictoryValue × DecayScale ÷ (DecayScale + the other side's turns)`. *Why it decays:* each turn the other side gets first makes the predicted win less likely to really happen.
4. **Otherwise the good:** damage to each opponent, and the `KoReward` for each one it takes down.
5. **And the bad:** damage to its own side, the `DownPenalty` for each other one of them that goes down, and the `SelfPenalty` if it goes down itself.
6. **Everything bad is multiplied by `Preservation`.** One number scales all of it, so the penalties keep their ratio to each other.
7. **The Choice's `Bias` is added.** It is for effects whose worth isn't obvious from damage. A negative one makes an annoying Choice less likely.
8. **The hard line, if set:** if anything scores above it, only what is at or above it stays in.
9. **The pick is a soft max** at the `Temperature`. A gap of one temperature between two candidates makes the better one about 2.7 times as likely. 0 always takes the best.

Health counts as 0 for a combatant that isn't up, so a knock out is worth the health that was left as well as the reward.

"Its side" is everyone with the same `IsPlayerControlled`. Outside of testing, AI commanders only run combatants that aren't player controlled.

The defaults: `VictoryValue` 1,000, `DecayScale` 1, `KoReward` 70, `DownPenalty` 70, `SelfPenalty` 100, `Preservation` 1, `Temperature` 15, `CandidateLimit` 20, no hard line.

## What a UI is told

Plain events on the combat:

| Event | When |
|---|---|
| `TimeAdvanced` | The timeline moved on, and by how much. |
| `EventOccurred` | Anything on the timeline occurred. Guard changes, status effects and bundles all come through here. |
| `TurnStarted`, `TurnSkipped` | A turn is waiting for actions, or passed without any. |
| `ActionCommitted` | One of a turn's actions was applied, or the one that got the turn refused, with the reason. Actions held inside another aren't reported here. |
| `AttackResolved` | One hit evaluator's roll: who at whom, hit or miss, the quality, and the hit rate. |
| `CombatantStateChanged` | A combatant went from one of up, knocked out and dead to another. |
| `Ended` | The fight is over. |

`View` gives one combatant as plain data.

- **Combat gives data and never text.** A stat is given as its multiplier, an exact fraction. Writing that as 2:1 is up to whatever shows it.
- **The Guard is given as its state and never as a number.**
- **State changes are found by reading each combatant** after anything occurs. *Why:* that catches every way of going down with one rule.
- **A bundle with `IsAnim` set** is what to play back as one animation.
- **A card with an `AnimationCue` for a face** says to start or stop playing something by name, such as a swing that missed. It comes through `EventOccurred` like anything else.

## Config

`CombatConfig` reads Choices, combatants and named AI settings from JSON.

- **A combatant's `ai` says what decides for it:** the name of a set of AI settings for a commander that scores with them, `PLAYER` for one that asks a player, or `RANDOM` for one that picks at random. One that says nothing gets the set called `DEFAULT`.
- **`NULL` is no commander from the config.** With `AddWithCommander` the combatant has none and takes no turns. It is also what to say for a combatant whose commander the file can't describe (a `ListCommander`, or one a game wrote): add it with `AddTo` and that commander.
- **Combatants with the same `ai` share a commander.** `CreateCommanders` makes one for each different `ai` in the file and `AddWithCommander` hands a combatant the one for its own.
- **The AI settings called `DEFAULT`** are what every other set starts from, so a named set only says what it changes. `DEFAULT`, `PLAYER`, `RANDOM` and `NULL` have to be in capitals, since they are looked up by name, and no set can be called `PLAYER`, `RANDOM` or `NULL`.

*Why shared:* a fight needs one commander for its players and one for each way its enemies decide, not one per combatant, and a combatant a player decides for shouldn't have to carry AI settings. A `ChoiceCommander` keeps Choices by slot, so one can serve any number of combatants.
 The file can have `//` comments and trailing commas. An exact number can be a whole number, a decimal, or a fraction in a string (`"7/10"`). `AddTo` makes a combatant from its definition, registers it in a slot, gives it its name, and gives its commander its Choices if that is a `ChoiceCommander`. `ChoicesOf` says what they are for anything else that holds them.

The numbers that tune the engine itself are not a fight's config. Those are in `BattleTuning`.

### Rulesets

For testing variants, `BattleTuning` reads whichever `TuningValues` are in use. Combat never sets them or reads them from anywhere: whatever runs the fights chooses them with `BattleTuning.Use` before building a fight, since they shouldn't change from one fight to the next. TestMachine reads them from files in `tuning/`. The final version is meant to hardwire one set in.

- **A fight is played under one ruleset.** A real combat holds the tuning (`IHoldsTuning`) from when it is made until its fight ends, and `BattleTuning.Use` is refused in between. A clone never holds it.
- **Made, not started, counts.** The combatants are made under the tuning in use, so changing it before the first step would already be a second ruleset.
- **A combat dropped without ending stops holding it once it is collected,** since the tuning only keeps a weak reference to it.

*Why refused and not merely noticed:* a fight half under one ruleset and half under another gives a wrong answer that looks like a right one.

Times in config are exact fractions and are turned into the timeline's kind of number when used. On a whole-number timeline a time that isn't whole is rounded down to the whole number below it (7/2 is used as 3), so whole numbers are the safe thing to write.

## Known limits

- **A prediction and the real run can differ where same-moment order falls to UUID.** A clone keeps its events' UUIDs, but an event made after the clone gets a new one, and an attack makes most of its events late.
- **A prediction assumes Normal hits,** so the real run differs wherever a roll gives anything else. For a multi-hit attack counted in shares, no real run matches it exactly: each real hit lands whole or not at all.
- **A rerun from the same seed gives the same fight only as far as the same-moment rules reach.** Turns and beats have rules. Events made by the lower projects at the same moment with the same priority still fall to UUID.
- **Whole-number and floating point timelines can differ** by a few points, and now and then by an outcome.
- **Placeholder numbers.** `StandardDelay`, `FirstTurnDelay` and `AccuracyBonusMax` in `BattleTuning` are provisional, as are the ones `Combatants.md` lists.
- **A damage phase's ticks have to divide its length** on a whole-number timeline. One that can't hold the tick rate at all lands as a single tick.
- **Sleep has no waking mechanic.**
- **Tagging out doesn't move events.** An event made with a waiting time by something other than an attack is aimed at a combatant, not a slot, and ends with that combatant.
- **Vibe is only a meter and a range rule so far.**

*made with Claude*
