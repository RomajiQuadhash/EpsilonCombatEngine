# Plan: Combat

Nov 30, 2026 · drafted by Claude from `Handoff Summary Combat.md` and the repo as it is on `official` · no code was changed to write this

> **This is a draft.** Nothing in it is decided until Romaji says so. Section 3 lists what has to be answered. Each step in section 5 says which answers it waits on. Type names are working names.

> **Status, Nov 30, later:** every step here is written and committed in a clone of the repo at `..\EpsilonCombatEngine-ClaudeWork`, on its `official` (steps A, B, C and two fixes) and `Combat` (everything else) branches. Nothing has been brought into this repo yet. Two things were added that this plan didn't have, both found by scratch testing: a bundle ended by a pause now stops listening once it is let go of, and turns at the same moment go by their combatants' UUIDs.

## 1. Where this starts

- **Combatants is merged.** `official` is the merge of pull request #7, and local and `origin` agree for both `official` and `Combatants`. The handoff says it isn't merged; that part is out of date.
- **Combat is seven files of design as code:** `AbstractCombat`, `AbstractCommander`, `ICommander`, `Action`, `ICombatRng`, `InvalidActionException`, and the project file. Nothing concrete exists.
- **TestMachine** is a hello-world. Its project file references nothing, so it can't see Combat yet.
- **Rules this plan keeps** (from the handoff, section 8):
  - Lower projects stay as they are. Any change to Timeline, Meters or Combatants is a question first, never a step.
  - `HitQuality` is not changed. `PriorityRank` is only added to.
  - Clone constructors only set. Subclassable cloneable classes get `CreateEmptyForClone` and `CopyPropertiesForClone` from the start.
  - No lambdas on anything that is cloned.
  - Only durations are refused when negative.
  - Each new file gets `/// <remarks>Claude written, Romaji </remarks>`.
  - The project is written first and `Combat-Test` after. Romaji commits.
  - Anything odd found on the way is reported before it is fixed.

## 2. What reading the code added

The handoff and the docs don't say these. Each one changes the design below. None of them is fixed here: they are reported.

| # | What the code does | Where | What it means for Combat |
|---|---|---|---|
| F1 | `Terminate` called inside an event's `Trigger` doesn't stick. The step loop sets the phase to `PostEffect` right after the trigger. `TerminationReason` stays set, but the timeline carries on | `Timeline/Timeline.cs:181-184`, `:208-211` | An event can't end the fight by itself. It can only note the reason. The combat's loop terminates once the pass is over |
| F2 | `Timeline.Clone` throws unless the phase is `Open` | `Timeline/Timeline.cs:428` | A commander needs a clone, so a commander can't be asked inside `TurnStarted`. This settles the handoff's first question from the code |
| F3 | Instant actions are picked from `PossibleEvents` only. So an event added with `AddPossibleEvent` at no time runs before events of the same moment that are already in the main list, whatever its priority. The one way out is `HaltsInstantAction`: then it waits, is sorted with the rest, and priority decides | `Timeline/Timeline.cs:246-282` | The end-of-fight check has to halt instant action. Otherwise "all players are knocked out" would be judged before a revive card due at that same moment. This is my reading; a test should pin it down |
| F4 | There is no event for every way of going down. A bleed ending at 0 or below knocks out directly. `Kill` tells nobody. A revive tells nobody either | `Combatants/Combatant.cs:724-747`, `BaseCombatant.cs:262`, `:285` | Combat can't learn of these by listening. It has to read each combatant's state |
| F5 | Only damage phases and bleeds are stopped when their attacker is knocked out, Paused or Nullified. An `InstantDamageEvent`, a status event or a stat change that was scheduled ahead still lands | `Combatants/Combatant.cs:449-554` | An attack scheduled in full when it is chosen would half-land after its attacker went down in the windup |
| F6 | A damage phase's damage is fixed when the event is made | `Combatants/DamagePhaseEvent.cs:51` | "The attacker's side is fixed when the damage phase starts" can't be done by making the phase when the move is chosen |
| F7 | A bundle's members are fixed when it is made | `Combatants/EventBundle.cs:155` | If parts of an attack are made later than the bundle, they can't join it |
| F8 | `ICommander<T>` is empty, and `CombatantsAndCommanders` stores `ICommander<T>?`. `TakeTurn` is on `AbstractCommander<T, C>` | `Combat/ICommander.cs`, `AbstractCommander.cs:25` | The combat can't call `TakeTurn` through its own dictionary. It needs a typed holder per registration, or a method on the interface |
| F9 | Inside namespace `Combat`, `Action<...>` means `Combat.Action<T>`. `TurnStarted` is a `System.Action<Combatant<T>>` | `Combat/Action.cs:16`, `Combatants/Combatant.cs:792` | Subscribe with a method name and never write the delegate type. A class called `Combat<T>` in namespace `Combat` compiles but reads as `Combat.Combat<int>` |
| F10 | A clone keeps UUIDs, but an event made after the clone gets a new one | every event's `UUID` initialiser | Where same-moment order falls to UUID, a prediction and the real run can differ. The more an attack makes late, the more this can happen |
| F11 | Nothing public drops a combatant's turn card or its knock out event. Its speed can be told not to count, but the combatant sets that again whenever its state changes | `Combatants/Combatant.cs:897`, `BaseCombatant.cs:242`, `:222` | `RemoveCombatant` leaves those behind. A removed combatant's turn would still come |
| F12 | The timeline has no clock. Every time is "from now" | `Timeline/StepReport.cs` | The combat keeps its own: the sum of every `AdvanceAmount` |
| F13 | A multi-target hit can knock out two combatants at the same moment with the same priority | handoff section 7, `DiscreteReachThresholdEvent` | The trap the handoff describes becomes likely once Combat exists. Expect it in scratch testing. It is in Meters, so it is reported, not fixed |

## 3. What Romaji has to answer

"I'd do" is a recommendation, not a decision. **Hard** means the step can't start without the answer. **Soft** means I'd go ahead with the recommendation and it is cheap to change. **Answered** rows hold what Romaji said on Nov 30, and 3.1 lists what those answers left open.

### 3.1 Answered on Nov 30, and what each answer still needs

| About | Romaji said | Still needed |
|---|---|---|
| F1, `Terminate` inside a trigger | Asked whether Timeline needs an edit | Romaji said yes to the edit (**A1**). It is on `official` (local, not pushed) and in `Combat`: step T |
| F2 | Timelines are only cloned when `Open`, and commanders aren't cloned | Nothing. Q1 is settled |
| F4, going down with no event | Most don't raise one, and they should | Step B. **A2:** answered. Going down normally is already a reach threshold event (health at 0 for a knock out, health at the negative limit for a bleed death). If someone calls `Kill` or `KnockOut`, that becomes a card on the timeline |
| F5, statuses scheduled ahead | Asked if this is right for statuses | Checked. A `StatusCard` never looks at its owner. The one thing that stops it is `EndWhenDown`, which also ends it if the owner goes down *after* it applied. So there is no way to say "don't land if I go down first, but stay once landed". A pause doesn't hold it either. With Q14 as answered this stops mattering: nothing of an attack exists before it starts |
| Q2 | Correct | Nothing |
| Q14 | Attack based | My reading: one event per attack, at the moment it starts, reads the attacker once and then makes what each target gets. Not one per target. **A3:** confirmed |
| Q15 | Do it first and bring it into `official`, as an update to what a bundle means | Step A |
| Q16 | Precision ÷ the target's Evasion, through a smooth function with asymptotes into (1/`ACC_BONUS_MAX`, `ACC_BONUS_MAX`). The move's accuracy is multiplied by that, then kept between 1% and 200%. A miss is as if the damage phase never happens | **A4:** answered, a provisional 3. **A5:** the function. Romaji liked the steep curve at 3 but wants one that doesn't depend on the cap: close to `r` when `r` is close to 1, capping smoothly near the maximum, with a parameter for how late the capping starts. Proposed: with `x = ln r` and `L = ln(max)`, `bonus = exp(x / (1 + |x / L|^p)^(1/p))`. `p` is the sharpness. Answered: `p` = 7/2, and each log is taken of a fraction's top and bottom separately and subtracted. **A6:** answered. If the target has no Evasion, `r` is the attacker's Precision multiplier. If the attacker has no Precision, `r` is 1 ÷ the target's Evasion multiplier. **A7:** answered: a miss does none of the attack's additional effects on that target either |
| Q17 | Barely is about 70% of the power. Direct adds about 40% of the power as instant damage. Both go in CoreMetrics, with a note on where to change it if Direct should be settable per attack | **A8:** answered: about 10% up or down, so between 90% and 110% of the 40% |
| Q25, Q26 | A player is `IsPlayerControlled`. In order: a player is dead, the fight ends. Else a player is bleeding, the fight stays open. Else all players knocked out. Else all enemies knocked out | **A9:** confirmed, a dead enemy counts as knocked out for this. Q26 reads as answered: a revive still coming doesn't hold the fight open |
| Q31 | Combatants handles leaving the fight, re-targeting included. Buffs go to the team mate taking the slot. Single target attacks pick by a selection priority. Multi-hits ignore it | Step C. Refined later the same day, below |

What Romaji said about leaving the fight, later on Nov 30:

- **A10, a slot:** the combat defines slots as places a combatant can be. For now a slot is a UUID, as the comment under `RemoveCombatant` says.
- **A12 and A14, what is already there:** by default nothing that already exists carries over to whoever enters the slot. This replaces "buffs go to the team mate taking the slot" for buffs that are already running.
- **What is upcoming:** it affects whoever is in the slot when it happens.
- **A11, a single target whose slot is empty:** provisionally the next UUID, looping back around, that is the right kind (player or enemy). A game will likely want a clearer rule, so this is one method a game can replace.
- **A multi-hit** skips an empty slot.

Confirmed by Romaji:

- **A13:** what is already running on the one who leaves ends with it.
- **A15:** if nobody of the right kind is left, a single target attack does nothing.
- **A16:** "next UUID" means the next higher number, wrapping to the lowest.

### Running and turns

| # | Question | I'd do | Kind | Step |
|---|---|---|---|---|
| Q1 | Where is a turn handled? | After the pass, while `Open`. The turn card halts instant action, so the timeline reaches `Display` right after. F2 forces this for anything that clones | Answered | 3 |
| Q2 | How does a player's turn wait? | The combat has `Step()`, which runs one pass and says "advanced", "waiting for a turn" or "ended". `SubmitTurn(actions)` answers a waiting turn. `Run()` is a loop over those that asks the commander itself. A terminal uses `Run()`. Godot or a web server calls `Step()` and answers when the player has chosen | Answered | 3 |
| Q3 | What happens on a turn with no commander? | A combatant with no commander is never given a turn. If one comes anyway, the holder is cleared and nothing is scheduled. Romaji had thought of a "Null Commander" that never does anything, and said it isn't needed if a null commander does the same. It does, so there is no such class | Answered | 3 |
| Q4 | What happens on a sleeping combatant's turn? | The turn is skipped and nothing is scheduled. When it is active again it gets a turn after the Standard Delay (see 4.2) | Answered | 3 |
| Q5 | What if the commander's actions don't schedule the next turn? | It is an error. If the combatant is up when its turn's actions are done and has no turn card, the combat throws. *Why:* it is unclear whether that combatant would ever act again, which is wrong for one that is up | Answered | 3 |
| Q6 | When is the first turn? | Like the Standard Delay with its own constant: `BattleTuning.FirstTurnDelay`, provisionally 30, stretched by the delay multiplier. *Why bigger:* so speed at the start of the battle matters more | Answered | 3 |
| Q7 | How long after a revive is the next turn? | The Standard Delay, unless the revive effect's definition says otherwise | Answered | 3, 5 |
| Q8 | Can a turn's actions be for a different combatant? | No. An action whose UUID isn't the one whose turn it is throws `InvalidActionException` | Soft | 3 |
| Q9 | Several actions in one turn? | Any number that don't end the turn, then exactly one that does | Soft | 3 |
| Q10 | What priority does Combat give the card for the end of the attack (the `TurnRetimeCard` that `CreateTurn` makes alongside the turn card)? | `ComplexInstant` | Answered | 3 |

### Simulation

| # | Question | I'd do | Kind | Step |
|---|---|---|---|---|
| Q11 | What listens to `TurnStarted` in a simulation? | Nothing. The loop reads the turn holder after each pass, real or simulated. In a simulation every commander is null, so each turn is noted, the holder is cleared, and nothing is scheduled | Answered | 3, 7 |
| Q12 | How does a simulation end? | It runs until it runs out of events. `NoEvents` is permitted in a simulation, and is how one normally ends. In a real fight it still means a bug | Answered | 7 |
| Q13 | In a simulation, what do rolls other than the hit roll give? | A range gives its middle. `AIDecisionMaking` stays really random. `FuzzyOutcome` gives the chance as the share that happens, for an effect that can be partial (a smaller stat change, say). An effect that can't be partial happens when its chance is at or above a threshold the simulation RNG is made with. The threshold starts at 9/10: "pretty sure this will happen" | Answered | 1 |

### Attacks

| # | Question | I'd do | Kind | Step |
|---|---|---|---|---|
| Q14 | How is the attacker's side fixed when the damage phase starts (F5, F6)? | Attack based: one event per attack, made by Combat, at the moment the attack starts. See 4.4 and A3 | Answered | 5 |
| Q15 | How does one bundle cover an attack whose parts are made when it starts (F7)? | `EventBundle` learns to take a new member. Done first, in Combatants, and merged | Answered | A |
| Q16 | How do Precision and Evasion become the hit rate, and what does a miss do? | See 3.1 and 4.4. A4 to A7 are left | Answered | 5 |
| Q17 | The Barely multiplier, the Direct bonus and its variance? | 7/10 and 2/5, with the Direct bonus varying 10% either way, in `BattleTuning` | Answered | 5 |
| Q18 | A soft cap on damage? | Not built unless asked | Soft | 5 |
| Q19 | How is a total turned into whole damage per tick? | The move says how many ticks. Per tick is the total over the ticks, rounded to nearest, and at least 1 | Answered | 5 |
| Q20 | When is MP paid? | When the action is committed. Not enough MP means the action is refused | Answered | 6 |
| Q21 | What does the attacker's state do to an attack that is starting? | Down: it never lands. Paused: it waits, like the turn. Nullified: its instant damage deals nothing (damage phases already do this). Unaware: it carries on | Answered | 5 |
| Q22 | Two attacks starting at the same moment? | The attack events go largest total first, the same rule damage phases have, so a Guard Break still happens whenever it can | Answered | 5 |

### Meters

| # | Question | I'd do | Kind | Step |
|---|---|---|---|---|
| Q23 | Vibe: what numbers, does time move it, how does it gate actions? | Some choices need the Vibe to be in a range. A player can spend time moving it, and gets the turn back when it reaches the point aimed for, or after however long that was estimated to take. Vibe is for the second game on this engine, so it doesn't have to be complete now | Answered | 6 |
| Q24 | Charge and Progression: what builds them, and what do they do? | Charge is like MP: it builds over time and some actions take from it. Progression goes up, usually through actions, and at certain thresholds some actions start or stop being possible | Answered | 6 |

### The end of the fight

| # | Question | I'd do | Kind | Step |
|---|---|---|---|---|
| Q25 | Who decides, and what is a player? | A player is `IsPlayerControlled`. The order is in 4.5 | Answered | 4 |
| Q26 | Does a knocked out enemy with a revive still coming hold the fight open? | No, by the order Romaji gave | Answered | 4 |
| Q27 | Escape: who can? | Players, enemies, both or neither. The combat says which | Answered | 4 |

### Structure

| # | Question | I'd do | Kind | Step |
|---|---|---|---|---|
| Q28 | How does the combat call a commander (F8)? | A typed seat per registration, made in `RegisterNewCombatant<C>` where `C` is known. No existing file changes. The other choice is a method on `ICommander<T>` | Soft | 2 |
| Q29 | Where do a combatant's moves live? | With the combat, per combatant. Definitions never change, so clones share them. The other choice is a `Combatant` subclass that holds them | Soft | 5 |
| Q30 | Config: which format, and who loads it? | JSON. The loader allows `//` comments, so a number can have its reason next to it. The definitions and the loader live in Combat so a game can use them (confirmed) | Answered | 10 |
| Q31 | `RemoveCombatant`, tagging out (F11)? | Combatants handles leaving. Combat owns slots and re-aims upcoming attacks. Step C | Answered | C |
| Q36 | Spawning, and an enemy cap? | The cap is set on the combat | Answered | 2 |
| Q32 | The concrete class's name? | `BaseCombat<T>` first, then `Combat<T>` built on top, the way `Combatant` is built on `BaseCombatant` | Answered | 2 |
| Q33 | Does any status need more from Combat? | Only what Q21 lists, plus Silence and Unaware. A waking mechanic for Sleep is not planned | Soft | 5 |
| Q34 | Buffs to Guard healing or Break length? | Not planned. DeepSeek suggested them; Romaji didn't ask | Soft | none |
| Q35 | Scratch testing again, and when? | Once after step 5 and once after step 8 | Soft | 11 |

## 4. The design in short

### 4.1 Running

```
Step()        one pass of the timeline, then SetOpen, then the bookkeeping in 4.2
SubmitTurn()  applies the actions for the turn that is waiting
Run()         loops Step; when a turn is waiting, asks the commander and submits
```

- **Why steps:** the same combat then works from a terminal, a game loop and a server. `Run()` keeps the contract `AbstractCombat` already has.
- **The clock** adds up `AdvanceAmount` from every step report. It is cloned with the combat (F12).
- **A pass can't be interrupted.** Everything the combat does to the timeline happens while it is `Open`.

### 4.2 A turn

After each pass, while `Open`:

1. **If the timeline is terminated, stop.**
2. **If the turn holder has someone, take them out of it.** Clearing first means every clone starts with an empty holder.
3. **Decide what the turn is:**
   - not registered, or no commander: nothing more;
   - not active (asleep): skipped, and nothing is scheduled;
   - otherwise it is waiting for actions.
4. **For a waiting turn,** `Run()` clones the combat, finds the clone of the combatant by UUID, and calls `TakeTurn`. Each action is committed in order. A refused action is reported and the rest carry on.
5. **Sweep.** Any combatant that is active, has a commander, isn't Unaware and has no turn scheduled gets one. One that was registered before the fight started and has never had a turn gets it after the First Turn Delay. Anyone else gets it after the Standard Delay: after a revive, after waking up, and (my reading) after joining mid-fight.

**A turn that schedules nothing is an error** (Romaji, Nov 30). Between steps 4 and 5, if the combatant whose turn it was is up and has no turn card, the combat throws. The sweep never covers for it. *Why:* otherwise it is unclear whether that combatant would ever act again. One that went down during its own turn is not an error.

**The First Turn Delay** is `BattleTuning.FirstTurnDelay`, provisionally 30, used the same way as the Standard Delay below. It is bigger so that speed at the start of the battle matters more.

**The Standard Delay** (Romaji, Nov 30) is how long it takes to get back up after becoming active again. It is a constant, `BattleTuning.StandardDelay`, provisionally 10, multiplied by the combatant's delay multiplier. In code that is `CreateTurn(0, 0, StandardDelay)`, since `CreateTurn` stretches the delay by speed already. It is the default for a revive and for waking up.

*Why a sleeping combatant is left out of the sweep:* it isn't active. The sweep after the pass in which it wakes finds it.

*Why Unaware is left out of the sweep:* Combatants already gives an Unaware combatant a turn the moment it ends. A second one from Combat would stop that from happening.

*Why Paused needs nothing:* a Paused combatant's turn card is held, so it still has one.

### 4.3 Cloning and simulations

- **Order:** make the context, register the combat's own empty clone, clone the timeline, clone every combatant, fill in the combat's clone, then `RewireAllEvents`. *Why the combat goes first:* Combat's events name the combat, and they are cloned with the timeline.
- **The combat is in the context** because it listens to events. Anything else of Combat's that listens is cloned the same way.
- **Not carried over:** commanders (nulled), whoever listens to the combat's UI events, and the RNG (swapped for the simulation one). **Shared:** move definitions.
- **A simulation runs the same loop.** With no commanders, each turn that comes is noted and cleared, and nobody acts again. That is "what happens if nobody decides anything more".
- **It runs until the timeline runs out of events** and terminates with `NoEvents`, which is allowed in a simulation. It doesn't stop when the last damage phase ends. *Why:* health can settle and knock someone out a while after the last hit (handoff section 7).
- **Actions name everything by UUID,** targets included, so one action applies to the real combat and to any clone.

### 4.4 An attack

**Two words Romaji set on Nov 30.** An **Action** is generic and takes parameters: an attack action can be handed any power, accuracy and so on. A **Choice** is an option someone picks. It is set by configuration and is fixed, so nobody picking one can decide how much power or base accuracy it has. Where this plan says "move", it means a Choice.

**How they meet (Romaji, Nov 30):** the commander builds the list of Actions to take. It does so from the Choices it has. So a Choice is what makes an Action with the right parameters for a given user and targets, and `TakeTurn` hands back Actions as `AbstractCommander` already says.

When the move is chosen (while `Open`):

1. Check it is allowed (step 5 and 6 list the checks). Pay its costs.
2. Work out `start = SpeedAdjusted(windup)`. This is the same call `CreateTurn` makes, so the attack's start and its end stay lined up.
3. Make one attack event for each beat of the move, at `start` plus the beat's offset. It names its targets by UUID.
4. `CreateTurn(windup, the attack's own time, the delay after)` and add both cards.
5. Bundle it with a face that says which move, who, and at whom. What the attack makes later joins this bundle (step A).

When an attack event occurs:

1. If the attacker is down, nothing happens (Q21).
2. Read the Attack stat as it is now, once, for every target.
3. Find who is in each target slot now. An empty slot is replaced or skipped as step C says.
4. For each target, work out the hit rate and roll:
   - `r` = the attacker's Precision ÷ the target's Evasion, both with their ratios applied. If the target has no Evasion, `r` is the attacker's Precision multiplier (what its buffs come to, not the stat). If the attacker has no Precision, `r` is 1 ÷ the target's Evasion multiplier. If neither has one, `r` is 1 (my reading of the two rules together);
   - `bonus` = `exp(x / (1 + |x / L|^p)^(1/p))` with `x = ln r`, `L = ln(AccuracyBonusMax)` and `p = AccuracyBonusSharpness` (7/2). It is close to `r` near 1 and stays inside (1/`AccuracyBonusMax`, `AccuracyBonusMax`) whatever the maximum is;
   - the logs are taken of each whole number separately and subtracted: `x = ln(Precision's top) − ln(Precision's bottom) − ln(Evasion's top) + ln(Evasion's bottom)`, and `L` the same way. *Why:* the stats and the constant are fractions, and dividing them first can overflow or lose the small part before the log is taken;
   - `hit rate` = the move's accuracy × `bonus`, kept between 1% and 200%;
   - roll to hit at the hit rate (anything of 100% or more always hits), then `GetHitQuality(hit rate)`.
5. A miss: nothing is made for that target, additional effects included. It is as if the damage phase never happened.
6. A hit: `total = power × attack × quality multiplier`, where Barely is `BattleTuning.BarelyMultiplier` (7/10) and Normal and Direct are 1. Per tick as in Q19.
7. Make what the beat does to that target, to start at once, through the combatant's own creators: `CreateDamagePhase`, `CreateBleed`, `InstantDamageEvent`, `InstantHealEvent`, `TempRMMChange`, `StatChange.Create`, `StatusCard`, `CreateReviveCard`. Hand to `EndWhenDown` what the move says should end with its user.
8. A Direct Hit adds an `InstantDamageEvent` of `power × attack × BattleTuning.DirectBonus` (2/5), multiplied by a roll between 9/10 and 11/10 (`ReasonForRNG.BonusDamage`). It is before Defense like everything else, and the Guard has no say, so it usually comes to more than 40% of what the damage phase deals.

*Where to change it if Direct should be settable per attack:* the move's definition gets an optional Direct bonus of its own, and step 8 reads that when it is there and `BattleTuning.DirectBonus` when it isn't. The comment on `DirectBonus` says so.

*Why an attack event:* it is the one place that reads the attacker at the moment the damage starts. That gives the rule in the handoff (F6), stops an attack landing after its attacker went down (F5), and covers moves that are instant only.

*What it costs:* more is made after a clone, so F10 applies more often. Attack events need their own same-moment rule (Q22).

*What the hit rate gives, for checking:* at exactly 100% every attack hits, and a quarter are Barely, half Normal, a quarter Direct. At 200% every hit is Direct.

*A check on the numbers (my inference):* with Attack equal to Defense and no Guard, a move deals its power in total.

### 4.5 The end

- **The order Romaji gave:**
  1. A player is dead: the fight ends (`Killed`).
  2. Otherwise, a player is bleeding: the fight stays open, whatever else is true. *My reading of why:* the bleed can still kill, and `Killed` has to win over the other endings.
  3. Otherwise, all players are knocked out: `DefeatedKO`.
  4. Otherwise, all enemies are knocked out: `Victory`. A dead enemy counts as knocked out.
- **Two watching events** sit on the timeline for the whole fight. Each has no time (Never) until its condition is true and is due at once while it is. One watches for a loss with priority `AllPlayerKO` (1 and 3). One watches for a win with `NoEnemiesRemain` (4). Neither is due while 2 holds. Both halt instant action (F3). This is the same shape as `EventBundle`.
- **They read state,** which covers every way of going down. Once step B exists they don't depend on it, but the UI events in step 9 do.
- **When one occurs it terminates the timeline** (step T). Nothing after it in that moment occurs, so the first to occur wins, which is "lose before win" as `PriorityRank` orders it.
- **Escape, `InstantWin` and `InstantLoss`** are cards with those priorities that terminate the same way.
- **In a real fight `NoEvents` still means a bug.**

## 5. The work, in order

Everything is written in the `Combat` branch, steps A, B and C included. Romaji decides what is brought into `official` and when. Each step builds and leaves the three existing test projects passing.

Steps A, B and C change Combatants. Romaji asked for all three on Nov 30. They come before Combat, each is its own piece of work that can be brought into `official` by itself, and each updates `Combatants/Combatants.md` and `Combatants-Test`.

### Step A. A bundle can take new members

- **Builds:** a way to add an event to an `EventBundle` after it is made. The bundle listens to it like any other member.
- **Rules:**
  - Adding to a bundle that has ended is refused. *Why:* it has already occurred for its end.
  - Adding one that is already under way starts the bundle, as `CreateFollowUp` does.
  - A bundle with nothing in it yet has not ended. *Why:* an attack's bundle is made when the move is chosen, and at that point it may hold nothing that finishes.
- **What changes about a bundle's meaning:** it is no longer a fixed set. It is "everything this action sets going, as it sets it going". The doc's "Bundles" section says so.
- **Waits on:** nothing.
- **Done when:** a damage phase added after the bundle started keeps it open until that phase ends, through a pause, and in a clone.

### Step B. A combatant says when it goes down or comes back

- **The rule (Romaji, Nov 30):** going down normally is a reach threshold event, which exists already: health at 0 for a knock out, health at the negative limit for a bleed death. Going down because someone called `Kill` or `KnockOut` is a card.
- **Builds:**
  - A card that occurs when `Kill` is called directly, with the death priority.
  - A public `KnockOut` on the combatant, which doesn't exist today (only the health meter has one), and its card, with the knock out priority.
- **Confirmed by Romaji (A17):** a bleed ending at 0 or below is the combatant knocking itself out, so it gets the same card. And a revive called directly, not through a revive card, gets a card too.
- **Rules:** the card is for showing and for listening. The state changes when the call is made, as now. *Why:* callers rely on `Kill` and `Revive` returning whether it worked.
- **Waits on:** nothing.
- **Done when:** every way of going down or coming back has exactly one event on the timeline that occurred for it.

### Step C. Leaving the fight

- **Builds, in Combatants:** a way for a combatant to leave. Its turn card, retime card and knock out event are dropped, its speed stops counting for good, what it was dealing ends, and what is running on it ends (A13). Nothing is handed to anyone else.
- **Builds, in Combat (part of steps 2 and 5):** slots. A slot is a UUID for now. An attack event names slots, and looks up who is in each one when it occurs:
  - someone new in the slot is hit like anyone else, since the attack was upcoming;
  - an empty slot sends a single target attack to the next UUID of the right kind, looping round (A15, A16);
  - an empty slot is skipped by a multi-hit.
- **Rules:**
  - Picking the replacement target is one overridable method. *Why:* Romaji expects a game to want its own rule.
  - *Why this split works:* an attack makes everything when it starts (4.4), so the only upcoming things are attack events, and those are Combat's. Combatants never has to re-aim anything.
- **A limit:** an event made with a waiting time by something other than an attack is aimed at a combatant, not a slot. It ends with that combatant.
- **Waits on:** nothing.
- **Done when:** a combatant can leave mid-fight with a turn scheduled and buffs on it, nothing of it occurs afterwards, and an attack already wound up against its slot lands on whoever the rules above pick.

### Step T. `Terminate` works inside a trigger. Done Nov 30

- **Built:** `TakeSteps` leaves the phase alone after an event or an instant action that terminated the timeline. Two tests in `Timeline-Test`, one for each. Both fail without the edit.
- **What it changes here:** an event that ends the fight can call `Terminate` itself. Nothing later in that pass occurs. F1 no longer applies once this is merged.

### Step 1. The RNG

- **Builds:** `SeededCombatRng` (a real one, from a seed, so a rerun gives the same answer) and `SimulationRng` (hits always, quality always Normal, the rest as Q13, made with the threshold for "guaranteed"; `AIDecisionMaking` goes to a real source).
- **Why first:** nothing else is needed for it, and everything after uses it.
- **Waits on:** nothing.
- **Done when:** both implement `ICombatRng` as its comments describe, including `GetHitQuality` at 2 or above always giving Direct.

### Step 2. The concrete combat

- **Builds:** `BaseCombat<T>`, the least a combat can be: the combatants and their seats, slots (a UUID each, for now), the UUID lookup, the shared turn holder, speed aggregator and modifier group counter, the timeline, `IsSimulation`, `SharedRng`, the clock, the enemy cap, `RegisterNewCombatant`, `RemoveCombatant`, `CloneForSimulation` with its two clone hooks. Step 3 adds the loop to it.
- **`Combat<T>` is built on top** in the later steps: the end of the fight, moves, the other meters, predictions and what a UI needs. *Where the line falls is my reading:* `BaseCombat` can run a fight of combatants whose commanders hand back actions, and knows nothing about what a move is.
- **Rules:**
  - Registering refuses a combatant on another timeline, with another turn holder, or with a UUID already in use. *Why:* each of those breaks something silently later.
  - `RemoveCombatant` has the combatant leave the fight (step C) and then forgets it.
  - Registering an enemy past the cap is refused. *Why refused and not thrown:* `EnemySpawn`'s comment says a spawn fails if it would go over the cap.
- **Waits on:** step C, Q28.
- **Done when:** a combat with several combatants can be cloned, and the clone's lookup gives clones with the same UUIDs.

### Step 3. The loop and turns

- **Builds:** `Step`, `SubmitTurn`, `Run`, the bookkeeping in 4.2, the sweep, a public "is this action allowed, and if not why" on `Action` so a UI can grey things out, `TurnAction<T>` (the base for anything that starts something new), and `WaitAction<T>`.
- **Rules:**
  - `TurnAction` refuses an Unaware combatant. *Why:* `CommitAction` only checks `IsActive`, and an Unaware combatant is active.
  - Q8 and Q9.
  - What throws and what returns false follows `Action` as written: throw for what should never have been tried, false for what just can't be done now.
- **Waits on:** nothing. Q8 and Q9 are Soft.
- **Done when:** a fight of combatants that only wait runs turn after turn without the holder ever being left full, on `int` and on `double`.

### Step 4. How a fight ends

- **Builds:** the two watching events, `EscapeAction<T>` and the combat's setting for who may use it (players, enemies, both or neither), cards for `InstantWin` and `InstantLoss`.
- **Rules:** 4.5.
- **Waits on:** nothing.
- **Done when:** `Victory`, `DefeatedKO`, `Killed` and `Escape` can each be reached, and a revive card at the same moment as the last knock out prevents `DefeatedKO`.

### Step 5. Moves

- **Builds:**
  - The definitions, as plain records that never change: a Choice (name, windup, its own time, delay after, costs, who it can target, beats) and the effects a beat can have (damage over time, bleed, instant damage, instant heal, heal over time, stat change, status, revive, meter change). Times are held as exact fractions and turned into `T` when used, so one definition serves `int` and `double`.
  - The generic Actions with their parameters (an attack, a wait, an escape and so on), the way a Choice makes its Actions for a user and target slots, the attack event, the hit and damage working (one class, so the numbers sit in one place), and the face a bundle carries.
  - In `BattleTuning`: `AccuracyBonusMax` (a provisional 3), `AccuracyBonusSharpness` (7/2), `StandardDelay` (10) and `FirstTurnDelay` (30) are added in step 3. Here: `MinHitRate` (1/100), `MaxHitRate` (2), `BarelyMultiplier` (7/10), `DirectBonus` (2/5), and `DirectBonusVariance` (1/10).
- **Rules:** 4.4, plus:
  - A multi-target move is one attack event, which makes one damage phase per target. *Why:* everything that can go differently is per target (`Combatants.md`, "Bundles").
  - The hit rate is worked out as a `double`. *Why:* the smooth function isn't a fraction, and `ICombatRng` takes a `double` anyway. Damage stays exact.
  - Damage amounts are before Defense. Health is only changed through the damage and healing events, never a plain instant change. *Why:* that gets past Intangible and Cursed.
  - New numbers the engine needs (Q17) go in `BattleTuning`. Numbers that belong to a move go in its definition.
- **Waits on:** steps A and C. Q29 and Q33 are Soft.
- **Done when:** a move with a windup, a damage phase and a status lands, is stopped by its user going down in the windup, waits out a pause, and shows as one bundle.

### Step 6. MP, Vibe, Charge and Progression

- **Builds:** making each meter from a combatant's definition, and the costs, gains and requirements a move can have.
  - MP: `LinearDiscreteMeter`, rises by itself, only taken from instantly.
  - Charge: the same as MP. (The handoff guessed an instant meter. Romaji's answer on Nov 30 replaces that.)
  - Progression: a meter that actions add to.
  - Vibe: a `double` meter from full Rage to full Focus.
  - A move can require a meter to be inside a range. That one rule is how Progression opens and closes actions and how Vibe gates choices.
  - For Vibe, later: an action that spends time moving it, with the turn coming back when the Vibe reaches the point aimed for or after the time that was estimated, whichever is first. It is for the second game, so only the meter and the range rule are built now.
- **Rules:**
  - Silence refuses any action with an MP cost. *Why here:* Combat is what knows what MP is.
  - Not enough of a meter refuses the action.
  - A combatant that lacks a meter a move needs can't use that move.
- **Waits on:** nothing.
- **Done when:** a Silenced combatant can still use a move that costs no MP and can't use one that does.

### Step 7. Predictions

- **Builds:** `Forecast`: clone, apply the actions, run until the timeline runs out of events, and report. And the same with no actions, for "doing nothing".
- **What it reports:**
  - each combatant's health against doing nothing;
  - who is knocked out or dies, and when;
  - when each combatant is next able to decide (the first turn noted for it);
  - each Guard's state changes and when, never the meter's number;
  - whether the fight ends.
- **Fatal bleeding:** a bleeding combatant that dies in the do-nothing run is bleeding fatally. Three answers: not bleeding, bleeding, fatal.
- **Rules:** predictions assume every hit lands and is Normal (the simulation RNG does this). There is no separate estimating code.
- **Waits on:** nothing.
- **Done when:** with nobody else acting in between, what a forecast says is what then happens (except where F10 applies).

### Step 8. Commanders

- **Builds:**
  - **A basic AI commander** that picks at random among the Choices its combatant is allowed right now, with a target each allows.
  - **A smarter AI commander,** as below.
  - **A player commander** that hands the choice to something outside (an interface a terminal can implement), for use with `Run()`. A UI that drives `Step()` doesn't need it.
- **Rules:** a commander is only ever given a clone, and hands back Actions it built from its Choices. Every random pick uses `ReasonForRNG.AIDecisionMaking`.

**How the smarter one scores (Romaji, Nov 30).** Everything is in one unit: equivalent loss of HP, as a percentage of maximum HP.

1. **List the candidates:** each allowed Choice with each target it allows. If there are more than a limit, only that many are looked at, picked at random.
2. **Forecast each** (step 7), against doing nothing.
3. **If the forecast ends in victory for the AI's side, that is its whole score,** whatever else happened in it:
   `VictoryValue × DecayScale ÷ (DecayScale + PlayerTurns)`.
   `PlayerTurns` is how many player turns come up in the forecast before the end. *Why it decays:* each turn the players get first makes the predicted win less likely to really happen.
4. **Otherwise, count what is good:**
   - damage dealt to each opponent, as a percentage of that opponent's maximum HP. Healing an opponent is negative damage;
   - the **KO reward** for each opponent it knocks out.
5. **Count what is bad:**
   - damage taken by itself and its side, as a percentage of each one's maximum HP. Healing them is negative, so it counts in favour;
   - the **KO/Death penalty** for each other member of its side that goes down;
   - the **Self penalty** if the combatant being controlled goes down itself.
6. **Scale everything bad by Preservation.** One number scales all of it together, so the penalties keep the same ratio to each other.
7. **Add the Choice's Bias.** It is a tuning value on the Choice: how much more than its literal damage the AI should imagine it is worth. It is for effects whose value isn't obvious from damage. A negative Bias makes an annoying Choice less likely.
8. **Apply the Hard-line, if one is set.** If any candidate scores above it, only candidates at or above it stay in.
9. **Pick with a soft max** over the scores that are left, with a temperature. A low temperature nearly always takes the best. A high one spreads the picks out.

- **Settings come from a config file,** with these defaults:

  | Setting | Default |
  |---|---|
  | VictoryValue | 1,000% |
  | DecayScale | 1 |
  | KO reward | 70% |
  | KO/Death penalty | 70% |
  | Self penalty | 100% |
  | Preservation | 1 |
  | Temperature | 15% (0.15 if the scores are held as fractions and not percentages) |
  | Candidate limit | 20 |
  | Hard-line | not set |

  Bias is on the Choice.
- **Who it is for:** outside of testing, AI commanders only run combatants with `IsPlayerControlled` false. "Its side" is everyone with the same `IsPlayerControlled`.
- **My readings:** "victory for the enemies" is the fight ending in `Killed` or in `DefeatedKO`. A dead player always ends the fight, so there is no KO reward for a death: it is a victory. The soft max takes the highest score away from every score before it works out the weights, so a score of 1,000% can't overflow.
- **Waits on:** nothing.
- **Done when:** two AI sides fight to a `Victory` or a `DefeatedKO` with no player, and with a temperature near 0 the smarter one takes the best-scoring Choice.

### Step 9. What a UI needs

- **Builds:** plain C# events on the combat, and read-only views.
  - Events: something occurred on the timeline (with the clock), a turn began or was skipped, an action was committed or refused (with why), a strike resolved (hit, quality, bonus), a combatant's state changed, the fight ended.
  - Views: per combatant, its name, health, state, statuses and owners, whether it is bleeding and how badly, Guard state, each stat's multiplier as an exact fraction, and its other meters.
- **Rules:**
  - State changes come from the combatant's own events (step B).
  - These listeners are not carried to a clone, the same as `TurnStarted`. So a simulation tells nobody, and lambdas are fine here.
  - Combat gives data, not text. Writing a multiplier as 2:1 is the UI's job; Combat gives the fraction.
  - Bundles with `IsAnim` reach the UI as events that occurred, with their face.
- **Waits on:** nothing.
- **Done when:** a listener can print a whole fight without touching the timeline.

### Step 10. Config

- **Builds:** combatant definitions (name, health, stats and their ratio limits, speed, Guard, meters, moves, `CanBeKilled`, `IsPlayerControlled`, first delay), a factory that does the build sequence from the handoff's section 4, and a loader for moves and combatants.
- **Rules:** `BattleTuning` is not config.
- **Waits on:** nothing.
- **Done when:** a fight can be built from a file with no move or combatant written in code.

### Step 11. Scratch testing (outside the repo)

- **If Romaji wants it** (Q35). At least 50 randomised fights, on `int` and `double`.
- **Checks:** nothing throws or hangs; the holder is empty whenever the timeline is `Open`; every combatant the sweep covers has a turn; a clone taken mid-run ends the same as its original when both use the same RNG; a rerun from the same seed gives the same answer; a forecast matches what follows.
- **Expect:** F13 and F10.

### Step 12. `Combat-Test`

- **Builds:** the project (copied from `Combatants-Test`, added to the solution) and a test file per step above.
- **Rules:** the test style in the handoff. Tests drive `Step` and `SubmitTurn` directly, so no test-only commander is needed.
- **Done when:** it passes alongside the other three with `dotnet run --project Combat-Test`.

### Step 13. TestMachine

- **Builds:** a reference to Combat, a filled-in `attacks.config`, and a terminal loop: build a fight from config, print what occurs, show the player each choice with its forecast, let AI commanders run the rest.
- **Rules:** it is a sandbox, not a game, and nothing depends on it.
- **Done when:** a whole fight can be played from the terminal.

### Step 14. The docs

- **Builds:** `Combat/Combat.md` in the style of `Combatants/Combatants.md`: each rule with its reason, and a "known limits" section. Updates `CombatNotes.md`: the test commands (it lists two of what will be four) and anything in "Customization points" that changed.

## 6. Nothing left out

### What Combat has to build (handoff section 5)

| # | Item | Step |
|---|---|---|
| 1 | A concrete combat | 2 |
| 2 | The turn loop, first turns, turns after a revive | 3 |
| 3 | Actions, what an attack is made of, damage, hit quality, bundles | 3 (base, wait), 4 (escape), 5 (moves) |
| 4 | MP, Vibe, Charge, Progression | 6 |
| 5 | Refusing actions: Silence, Unaware, inactive | 3 (Unaware; inactive is already in `Action`), 6 (Silence) |
| 6 | Commanders: an AI and a way for a player to choose | 3 (`SubmitTurn`), 8 |
| 7 | The RNG, real and for simulations | 1 |
| 8 | How a fight ends | 4 |
| 9 | Fatal bleeding | 7 |
| 10 | What a UI needs | 9 |
| 11 | Config | 5 (definitions), 10 |
| 12 | `Combat-Test`, then TestMachine | 12, 13 |
| 13 | A design doc | 14 |

### Ask before building (handoff section 6)

| Handoff question | Here |
|---|---|
| Where a turn is handled | Q1, F2 |
| How a player's turn waits | Q2 |
| A turn with no commander, or for a sleeping combatant | Q3, Q4 |
| What listens to `TurnStarted` in a simulation | Q11 |
| How a simulation ends | Q12 |
| The open parts of the damage formula | Q16, Q17, Q18 |
| Who decides the end, and what counts as a player | Q25, Q26 |
| Whether other statuses need anything from Combat | Q21, Q33 |
| Timing of the first turn | Q6 |

### The formulas (handoff section 10)

| Rule | Here |
|---|---|
| The attacker's side is fixed when the damage phase starts | 4.4, Q14 |
| `total = power × attack × quality`, then per time | 4.4, Q19 |
| Hit quality from two half rolls | Step 1, 4.4 |
| A Direct Hit adds instant damage, and variance is only on that | 4.4, Q17 |
| Moves can be instant only | Step 5 |
| No elements | Step 5: one Attack, one Defense |
| Predict by running the real thing; assume Normal hits | Step 7, step 1 |
| Damage shown against doing nothing; when each enemy next decides | Step 7 |
| Never show the Guard meter's number | Steps 7 and 9 |
| Stat changes shown as a ratio | Step 9 gives the fraction; the UI writes it |
| Still open from that chat | Q16, Q17, Q18, Q34 |

## 7. Limits this plan carries

- **A prediction can differ from the real run** where same-moment order falls to UUID (F10), and wherever the real run rolls anything other than a Normal hit.
- **`int` and `double` fights can differ** by a few points, and now and then by an outcome. Accepted in the handoff.
- **Health can settle after the last hit.** Simulations run until nothing is left for this reason.
- **Placeholder numbers** in `BattleTuning` stay placeholders. Step 5 may add more.
- **Sleep has no waking mechanic.**
- **The hit rate is floating point,** so the same roll can fall either side of it on different machines only if their arithmetic differs. Damage is exact.

## 8. Not touched

No code, no project file, no existing document and no git setting was changed to write this. This file is new and untracked.

*made with Claude*
