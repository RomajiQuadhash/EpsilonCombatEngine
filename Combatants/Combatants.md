# Why Combatants is the way it is

Combatants is where meters and timeline events turn into things a fight is made of: health that can be hit, a Guard that can break, statuses, turns. This explains what each part does, the rules it follows, and why each rule is what it is.

It does not decide what an attack or any other kind of action is. Anything about which attack was chosen, how strong it is, or who is allowed to act belongs to Combat.

## The pieces, in one place

| Piece | What it is |
|---|---|
| `HealthMeter` | A `RateManagedMeter` with a second group of sources for damage, a Defense, and optionally a Guard. |
| `DamagePhaseEvent` | The part of an attack that deals damage over time. Adds a source of damage when it starts and removes it when it ends. |
| `BleedEvent` | A damage phase that also makes its target bleed. |
| `InstantDamageEvent`, `InstantHealEvent` | Damage or healing that happens all at once. |
| `StatChange` | Makes a temporary change to one of a combatant's stats. |
| `IStatusEvent` | What the three kinds of status effect event share. Each applies a status and later removes it. |
| `BaseCombatant` | The least a combatant can be: health, speed, knocked out, dead, revived. Enough for a target dummy. |
| `Combatant` | Everything else: statuses, bleeding, what it is dealing, turns, bundles. |
| `TurnCard`, `TurnRetimeCard` | A combatant's next turn, and the card that corrects when that turn is. |
| `CombatantStateCard` | Shows a knock out, death or revive that no event on the timeline caused. |
| `EventBundle` | A set of events shown as one thing. It changes nothing. |

## Health

### Damage is kept as it was before Defense

A source of damage is stored as the attack gave it. The health meter divides the total by the Defense each time it works out its rate.

*Why:* Defense changes during a fight, and so does whether the Guard counts. If each source were divided once when it was added, every Defense change would mean finding every source and replacing it. Kept this way, a Defense change is one recalculation and no source is touched.

### Healing is separate from damage

Damage goes in through `AddDamage` and healing through the ordinary `Add`. They are two groups of sources in one meter.

*Why:* healing isn't divided by Defense and never touches the Guard. Keeping them apart is also what lets Intangible switch off one group and Cursed the other.

### Instant damage and instant healing

`ApplyInstantDamage` divides by the Defense alone (never counting the Guard), rounds up so that any damage at all takes at least 1, and doesn't chip the Guard. `ApplyInstantHealing` isn't divided by anything.

Use those two, or the events that call them, and not a plain `AddInstantChange`. A plain instant change knows nothing about Intangible or Cursed.

### Health can settle after the last source has gone

A health meter rounds each tick, and keeps what the rounding lost to pay back later. If every source of damage and healing ends while it still holds 1 or more of that, the health moves by 1 every `BattleTuning.SpilloverLeachTime` (provisionally 50) until less than 1 is left. That is the meter's doing, not the combatant's, and `Meters/RateManagedMeter.md` has the detail under "Leaching what is left".

It does mean a combatant can lose its last health, and be knocked out, some time after anything last hit it. Health that is knocked out doesn't do this, since time doesn't move it at all.

Intangible and Cursed hold it back the same way they hold back everything else: the health doesn't settle downward while Intangible, or upward while Cursed. What is owed waits, and the settling starts over when the status ends.

### The Guard

A health meter can be given a Guard: a meter of its own, plus a GuardStrength stat. `BuildGuard` makes both from one number so that they can't disagree. A health meter without a Guard behaves as if none of this existed.

- **While the Guard is up,** damage over time is divided by Defense plus the Guard stat.
- **A source of damage chips the Guard when it starts.** The chip comes from how fast the damage is, not how much there is in total, and a higher GuardStrength makes it smaller.
- **A chip stops at 0, which is Staggered.** A Staggered Guard still counts towards the Defense.
- **A source that starts while the Guard is Staggered Breaks it.** From then all damage over time is divided by the Defense alone, the first source included.
- **When a source ends, the Guard heals back what that source chipped,** over `GuardHealDuration`, not all at once.
- **The source that Staggers the Guard holds it at 0 until that source ends.** Heals that are running or about to start stop, and what they had left is added to what that source heals back. A source that ends while the Guard is held adds its heal there too, instead of starting it.
- **A Broken Guard is restored when it heals above 0.**
- **Replacing a source** chips or gives back the difference at once. It can Stagger the Guard but never Breaks it. A replacement that Staggers holds the Guard the same way.

*Why the events do nothing special:* everything above happens inside `AddDamage`, `RemoveDamage` and `ReplaceDamage`. An attack only adds and removes its damage, and the Guard follows.

*Why Break needs a second source:* it rewards lining attacks up. One hit however large only Staggers. This is so that it requires strategy to make overlaps, not just strength.

*Why a Stagger holds the Guard:* a heal still running from an earlier hit would lift the Guard off 0 at once, so a hit that came too soon after another got a Stagger that ended almost as it started. Holding it makes a Stagger last as long as the hit that caused it, however the hits before it were timed. Nothing is lost: all of it is healed back, later. The hold ends with that hit, so a Break still needs a second source that overlaps it.

*Why largest first:* when several damage phases start at the same moment, the one with the most damage in total starts first. The biggest hit is then the one that Staggers, so whatever starts with it Breaks the Guard whenever that is possible at all. Without this the order fell to chance.

Each change of the Guard's state puts a `GuardStateCard` on the timeline at that moment, so it shows among the events that occurred.

### Going down and coming back

`KnockOut` pauses the meter. Nothing over time lands afterwards, including a tick that was already in progress. `Revive` starts the meter fresh at a given health: every source is gone, the tick in progress is dropped, and the Guard is full again as if it were new.

*Why a pause and a fresh start, and not a resume:* a combatant brought back shouldn't be hit by the rest of something from before it went down. This is also why healing over time can't bring anyone back: it isn't moving a paused meter.

### Intangible and Cursed

Intangible means damage can't reach the health. Cursed means healing can't.

| | Intangible | Cursed |
|---|---|---|
| Damage over time | counts for nothing | carries on |
| Healing over time | carries on | counts for nothing |
| `ApplyInstantDamage` | does nothing | works |
| `ApplyInstantHealing` | works | does nothing |
| A new source of damage | doesn't touch the Guard until Intangible ends, then chips it as if it had just started | chips as usual |

Neither is a pause. Both are a change of rate, like a Defense change.

*What that costs:* a tick that was partway through keeps its place and lands with what it had built up. So damage from before Intangible started can land after it starts, and the same for healing and Cursed.

*Why not a pause:* Intangible used to pause the whole meter, which also froze healing. One meter can't pause its damage while its healing keeps ticking, so splitting the two meant giving up the pause.

## The combatant classes

`AbstractCombatant` says what a combatant has. `BaseCombatant` implements the least of it and gives do-nothing stand-ins for the rest. `Combatant` builds on that with everything else. Classes are split by what a combatant can do, never by whose side it is on.

### Who controls it

`IsPlayerControlled` is set as the combatant is made and is false unless said otherwise. It only picks priorities: the timeline orders a player's knock out, death, bleeding, revive and turn differently from anyone else's.

### Up, knocked out, dead

- **Knocked out** happens when the health reaches 0. An event on the timeline does it, so it shows among the events that occurred.
- **`KnockOut`** knocks a combatant out directly, whatever its health. It only works on one that is up.
- **Dead** happens through `Kill`, which only works if `CanBeKilled` is true. Nothing can happen to a dead combatant: it takes no notice of events, and its statuses and bleeds are cleared.
- **Revive** only works on a knocked out combatant. It comes back with nothing on it.
- **`Health` shows 0 while it isn't up,** whatever the meter says. A knocked out combatant's meter can be changed (an instant heal goes through), but that doesn't change the combatant's state.

*Why the mask is on the combatant:* the meter doesn't know what knocked out means. The combatant does.

### Every way down or back is an event that occurred

Going down the usual way is already an event: the knock out event when health reaches 0, and the event for health reaching the lowest it can go while bleeding. A revive card is an event too.

Anything else gets a `CombatantStateCard` at that moment: a direct call to `KnockOut`, `Kill` or `Revive`, and a bleed ending with the health at 0 or below. The card has the priority the timeline has for that change, for a player or for an enemy.

- **The combatant has already changed when the card occurs.** The card changes nothing. It is there to be seen and to be listened to.
- **A call that changes nothing makes no card:** `Kill` on one that can't be killed or is already dead, `KnockOut` on one that isn't up, `Revive` on one that isn't knocked out.
- **No card is made if the timeline can't take one** at that moment (it has terminated, say).

*Why the state doesn't wait for the card:* whoever calls `Kill` or `Revive` is told at once whether it worked, and may go on to act on it.

`PendingKnockOut` and `PendingDeath` are the two events for going down the usual way, for anything that wants to listen to them.

### Exactly one of four

At any time a combatant is exactly one of these, and the four flags say which:

- **`IsActive`:** up and able to act. An Unaware combatant is still active: it carries on with what it is doing and only can't start anything new.
- **`IsOtherwiseIncapacitated`:** up, but asleep, Paused, or gone from the fight.
- **`IsKOd`:** knocked out, whatever statuses it still has.
- **`IsDead`.**

*Why being knocked out comes first:* statuses stay on a knocked out combatant until it is revived. Without this rule one that was Paused when it went down would count as two things at once.

### Leaving the fight

`Leave` takes a combatant out of the fight for good, whatever state it is in. `HasLeft` says it has.

- **Everything of it ends:** its turn and the card for the end of its attack are dropped, what it was dealing ends, whatever was handed to `EndWhenDown` ends, its statuses and bleeds are cleared, and its knock out event is dropped.
- **Nothing more happens to it.** Time stops changing its health. It can't be knocked out, killed or revived, it takes no turns, and it takes no notice of events aimed at it.
- **Its speed stops counting** towards who is fastest.
- **Its state stays what it was.** One that was up counts as incapacitated from then on. One that was knocked out or dead stays that.
- **Nothing is handed to anyone else.** Whatever takes its place is a different combatant and starts with none of its statuses, stat changes or damage.

*Why nothing carries over:* what was done to one combatant was done to that one. What is still to come is the business of whatever decides who an attack lands on, which is Combat.

*What is left behind:* events aimed at it that are already on the timeline still occur, and do nothing. An instant change to its health meter still changes the meter, which no longer means anything.

## Bleeding

Bleeding is not a status effect. A bleed is a damage phase that the target also keeps a list of.

- **While at least one bleed is on it,** the health can go below 0, down to a tenth of its maximum (rounded up).
- **It isn't knocked out at 0 while bleeding.** If it is at 0 or below when the last bleed ends, it is knocked out then.
- **Reaching the lowest it can go kills it.**
- **A combatant that can't be killed doesn't bleed.** The bleed's damage still happens.
- **A knocked out combatant that starts bleeding stays knocked out.** Its meter is started fresh at 0 so that it can fall from there.

*Why it is on the combatant:* whether the health may go below 0, and what happens at the bottom, depend on whether this combatant can die. A status effect couldn't hold that.

## Status effects

A status effect event occurs twice: once to apply the status and once to remove it. There are three kinds, which differ only in what decides the removal: a set time, a meter reaching a value, or a discrete meter reaching a value. Both times, the event tells the combatant it is for, and the combatant decides what to do.

- **No stacking.** A combatant that already has a status refuses a second event for it, which is then cancelled.
- **An owner.** The status records who owns it (possibly nobody), and only an event with the same owner removes it.
- **Takeover.** `TakeOverStatus` changes the owner and nothing else. The old owner's event no longer removes the status. The new owner either ends it at once with `EndStatus`, or puts its own event for the same status on the timeline, which doesn't apply it again but removes it when its time comes.
- **A revive or a death clears them all.**

What each one does:

| Status | What it does |
|---|---|
| Intangible | Damage can't reach its health (above). |
| Cursed | Healing can't reach its health (above). |
| Paused | What it is dealing stops, and its turn is held. Both carry on afterwards for the time they had left. |
| Nullified | Its attacks keep running on their own times but deal nothing, so what they would have dealt in that time is lost. |
| Unaware | If its turn comes, nobody is told and the turn is gone. It gets a turn the moment Unaware ends. |
| Silence | Only recorded. Combat is what refuses the action. |
| Sleep | Counts as incapacitated and nothing else. There is no waking mechanic. |

*Why Paused and Nullified differ:* Paused means the combatant isn't doing anything, so everything waits and the full damage is eventually dealt. Nullified means its attacks happen and don't work.

*Why Paused doesn't protect it:* Paused is about what the combatant does, not what is done to it. Its own health carries on as usual.

To add a status, add it to the enum (the order means nothing) and put what it does in `OnStatusStarted` and `OnStatusEnded`.

## What a combatant is dealing

A combatant makes its damage phases and bleeds through `CreateDamagePhase` and `CreateBleed`, and remembers them.

- **Knocked out or killed:** they all end, and what was left is never dealt.
- **Paused:** they end, and each is carried on by a new one when the pause is over.
- **Nullified:** they are suppressed and unsuppressed in place.

*Why the combatant keeps the list:* the events on a target's health don't know who made them. The one who made them has to be the one who can stop them.

### Ending other things when it goes down

`EndWhenDown` hands the combatant a status effect event or a stat change. If the combatant is knocked out or killed, those are ended then. Anything not handed over runs its full time.

*Why only the chosen ones are stored:* being in the list is the whole of the choice. There is no flag on the events.

## Turns and Speed

### Turns are cards

A combatant's next turn is a `TurnCard` on the timeline.

*Why not a meter that fills at the combatant's speed:* Speed only affects phases that haven't started yet. Nothing that is already counting down is ever rescaled, so there is nothing for a meter to do that a card doesn't.

### How Speed is applied

`SpeedAdjusted` stretches a length of time by how much slower than the fastest the combatant is right now. `CreateTurn` uses it twice:

- **The windup** is stretched by the speed when the action is chosen, and is fixed from then on.
- **The attack's own time** isn't affected by speed at all.
- **The delay after the attack** is stretched by the speed when the action is chosen, as an estimate. A `TurnRetimeCard` sits at the end of the attack, and when it occurs the turn card is set again from the speed at that moment.

*Why:* a speed change can come from an ally. If it moved an attack that was already wound up, it would break a line-up for a Guard Break. So it only changes what comes after.

On a whole-number timeline each stretched time is rounded to the nearest whole number, halves up, and each piece is rounded by itself so the estimate is always the sum of times that can really happen.

### Who counts as the fastest

A combatant that can't act (knocked out, dead, Paused or asleep) doesn't count towards who is fastest. The others aren't measured against someone who isn't taking part.

### What happens to a turn

- **Paused** holds the turn card and the retime card, and releases them with the time they had left.
- **Knocked out or killed** drops both. A revived combatant has no turn until one is made for it.
- **Unaware** lets the turn pass in silence, and gives a new one the moment it ends.

- **Turns at the same moment** with the same priority go in order of their combatants' UUIDs, lowest first.

*Why:* without a rule the order fell to the cards' own UUIDs, which are different every time a fight is run. Whoever is asked first rolls first, so the same fight could go differently from one run to the next.

When a turn card occurs for a combatant that isn't Unaware, the combatant puts itself in the turn holder and then raises `TurnStarted`. The holder is shared across the combat and is cleared by whatever runs the turn. A second turn starting before it is cleared throws.

*Why `TurnStarted` isn't carried to a clone:* it is what a combat listens to in order to ask a commander what to do. Commanders aren't cloned, so a cloned combatant starts with nobody listening, and whatever runs the simulation decides what listens there.

## Events a combatant hears

- **`OnOccur`** is for events made by anyone that involve this combatant: status effect events and bleeds aimed at it. It is public, and those events subscribe it themselves.
- **`OnOccurSelf`** is for events the combatant made for itself: its turn card, the retime card, its knock out event, the event that kills it while bleeding, and revive cards. It is protected, and the combatant subscribes it when it makes them.

## Bundles

An `EventBundle` is a set of events that belong together, such as everything one attack does. It changes nothing about them. It is an event of its own that occurs twice: when the first of its events occurs, and when the last of them has finished. It doesn't work out when either will be. Its time is Never until one of the two has just happened, and then it is due at once.

- It occurs with the Complex priorities, or with the animation priorities if `IsAnim` is set.
- A bundle can be one of the events in another bundle.
- A bundle can be given more events after it is made, with `Add`, until it has ended. It is everything its action sets going, as it sets it going, and not a set fixed at the start.
- A bundle with nothing in it yet hasn't ended. It waits for its first event.
- When a combatant is Paused its bundles end, and new ones with the same face are made when the pause is over.

*Why it exists:* a multi-target attack is several events, one per target, since everything that can go differently is per target. The bundle is what lets them be shown and played back as one thing.

*Why it can be added to:* an attack fixes its attacker's side at the moment its damage starts, so its damage phases don't exist when the attack is chosen. The bundle is made then and filled in as the attack goes.

*What that asks of whoever adds:* a bundle ends when the last event it has at that moment finishes. An event that makes more for its own bundle as it occurs has to add them before it tells its listeners.

## Cloning

Everything here can be cloned with its timeline, and a clone carries on exactly as its original would. Every class that might be subclassed has `CreateEmptyForClone` and `CopyPropertiesForClone`.

One rule matters more here than elsewhere: an event that names a combatant must not clone that combatant while it is being made. It starts with the original and swaps it for the clone once it is registered. Otherwise the combatant's clone, which also clones that event, makes a second copy.

## What is left to Combat

- What an attack is made of, and turning its power and the user's Attack into an amount of damage.
- Making and using MP, Vibe, Charge and Progression. A combatant only holds them.
- Enforcing Silence.
- Giving a revived combatant its next turn.
- Listening to `TurnStarted`, asking the commander, and clearing the turn holder.
- Working out whether a bleeding combatant will die if nothing is done.

## Known limits

- **Placeholder numbers.** `MinDefense` and `GuardScale` in `BattleTuning` are placeholders, and `GuardHealDuration` and `BleedLimit` are provisional.
- **Whole-number and floating point timelines can differ by a few points.** Ticks and rounding fall differently. This is accepted.
- **Things at the same moment with the same priority fall to their UUIDs** unless a rule here says otherwise. The rules so far: damage phases start largest first, a meter's tick card goes before its leap year events, and turns go by their combatants' UUIDs.
- **A plain instant change gets past Intangible and Cursed.** Only the two `ApplyInstant` methods check.

*made with Claude*
