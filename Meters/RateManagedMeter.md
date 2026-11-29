# Why RateManagedMeter is the way it is

`RateManagedMeter` is by far the most complicated meter. This explains what it is for, the rules it follows, and why each rule is what it is, including the simpler versions that were tried and didn't work.

## The goal

A discrete meter (`LinearDiscreteMeter`) changes by a whole number every so often: 5 every 2 time units, say. That is one source of change with one schedule.

A real meter has several sources at once, each with its own schedule: a regeneration of 1 every 5, a poison of 7 every 3, a buff that adds 2 every 25. `RateManagedMeter` merges them into the one schedule a discrete meter can have, in a way that:

- **feels reasonable.** The meter ticks at the pace of whatever is affecting it most, and a change to the sources shows up when you would expect it to.
- **loses nothing.** Merging rounds things, and the rounding is paid back smoothly rather than dropped or dumped all at once.
- **stays deterministic and cloneable**, like everything else in a combat.

## The pieces, in one place

| Piece | What it is |
|---|---|
| `ModInstance` | One source: an amount per tick and a tick rate. It can't change. To change a source, replace it. |
| `ModifierKey` | What `Add` hands back, used to `Replace` or `Remove` that source later. |
| `ModifierGroup` | The bookkeeping for one category of sources: which there are, their exact sum, and which is strongest. The meter has one. |
| True rate | The exact sum of every source's amount ÷ tick rate. What the meter should average. |
| Tick rate | How often the meter actually ticks. Taken from the strongest source. |
| Per tick | What each tick adds: the true rate × tick rate with the fraction dropped, plus a leap year's 1, plus a blend's share. |
| Spillover | A continuous meter holding what has been earned but not added yet. |
| Leap year | A stretch of ticks that add (or take) 1 more, to bring the spillover back to 0. |
| Blend | A fixed extra on each of the next few ticks, paying out what a cancelled tick had built up. |
| Tick card | A card that stops the timeline at a tick the meter is waiting for. |

## Sources

### A source is replaced, never changed

`ModInstance` has no setters and can't be altered with `with`. Its `Magnitude` (amount ÷ tick rate) is worked out once in the constructor, which is also where a tick rate of zero or less is refused.

*Why:* the meter caches things about its sources (their sum, which is strongest). If a source could change under it, those would silently go stale. Having only a constructor also means the check on the tick rate can't be skipped.

### The meter hands out the keys

`Add` returns a `ModifierKey`. Callers keep it and never make their own.

*Why:* sources are anonymous on purpose. Two effects can add identical sources, and the meter has to be able to remove one without touching the other. Keys made by the meter can't collide and don't tie a source to whatever created it.

### The sum is exact

The sum of the sources is kept as an exact fraction and is never rounded. If adding a source would need a fraction too big to store, `Add` throws before changing anything.

*Why:* if the sum were rounded on the way up, removing every source might not bring it back to exactly 0, and the meter would never stop. Refusing in `Add` is a safe place to fail, since nothing has been changed yet. When the last source is removed the sum is set to 0 directly, without any arithmetic.

### The strongest source sets the tick rate, and ties go to the fastest

The meter ticks at the tick rate of the source with the largest |Magnitude|. If two are equally strong, the one that ticks more often wins.

*Why the strongest:* it is the one the player is watching. A heavy poison every 3 should still look like something happening every 3 when a small regeneration is added.

*Why ties matter at all:* 20 every 2 and 10 every 1 are the same rate, but a discrete meter only changes when a tick lands, so they behave differently. Faster was chosen because it shows the change sooner and in smaller steps.

The strongest source is cached. Adding only compares the new one. Removing only looks through the rest if the removed one was as strong as the strongest, compared by value since two different sources can be equally strong.

### The tick rate is stretched if a tick would round to nothing

If the true rate is so small that a tick at the strongest source's pace would add less than 1, the tick rate is made long enough that a tick adds exactly 1.

*Why:* a meter that ticks and adds 0 isn't doing anything. This comes up when sources nearly cancel: 1 every 3 against -1 every 4 is 1/12, so the meter ticks 1 every 12.

### The rate can't be set directly

`SetDerivative` throws. On an ordinary discrete meter it is how you set the rate, but here the rate comes from the sources, so setting it isn't "not allowed right now", it is the wrong thing to ask for.

### The bookkeeping is its own class

The sources, their exact sum and the cached strongest source live in a `ModifierGroup`. The meter has one, and `Add`, `Replace` and `Remove` pass through to it. The group knows nothing about ticks. The meter only asks it two things: what the total is (`TrueRate`) and how often the strongest source ticks (`PaceTickRate`).

*Why:* some meters have more than one category of source, where one category counts differently from another (damage that is divided by a defense, next to healing that isn't). Such a meter is a subclass that holds a second group, overrides `TrueRate` and `PaceTickRate` to say how the groups go together, and calls `ApplyRateChange` whenever that answer changes for a reason other than adding, replacing or removing. Putting two categories inside `RateManagedMeter` itself was considered and turned down, since most meters only need one.

Three things follow:

- **Changing how a group counts touches no source.** The sources stay as they were added, and the meter works out its rate again once. The rules below for a change partway through a tick apply as they do to any other change.
- **A key belongs to the group that gave it.** A subclass needs separate methods for each group, and it should make its groups with one `ModifierGroupCounter` so that a key handed to the wrong group's method finds nothing (below).
- **A subclass has to clone its own groups when it is cloned,** by getting each one's clone from the clone context and handing it to its clone constructor. It never makes a new group for a clone.

### Groups are numbered, and the number is in the key

Every group counts its own keys from 0, so two groups both give "key 0" first. To keep a key from one group from matching a source in another, a `ModifierKey` also carries the number of the group that gave it. The numbers come from a `ModifierGroupCounter`: each group made with a counter takes the next number, starting at 1. A group made without one is group 0.

A `RateManagedMeter` only takes a counter if it is given one. By itself it has one group, so there is nothing to tell apart and group 0 is fine. A meter with more than one group requires a counter and makes all its groups with it. Sharing one counter across a whole combat also tells apart the keys of different meters.

*Why not one static count for every key:* a clone is used to try out what would happen, and that adds sources. With a shared static count, how many times that had been done would change which keys the real combat gets next. The counter is an object that is cloned with the combat instead, so a clone carries on from the same count as its original and neither can change the other.

*Why a group is cloned and not made again:* the clone's group has to answer to the same keys as the original's. If a cloned meter made new groups from the cloned counter, which number each got would depend on the order the meters happened to be cloned in. So a `ModifierGroup` clones itself through the clone context, keeping its number and taking none from any counter, and the meter's clone constructor is handed that clone. The cloned counter's count stays the same as the original's.

## When the sources change

The hard part of merging is what to do when the sources change partway through a tick. A tick that is 4 into a 10 has built up 40% of what it was going to add. Something has to happen to that.

The rules, in the order they are checked:

| Situation | What happens |
|---|---|
| No tick in progress | The new rate just starts. |
| New tick rate is sooner than the tick in progress | The tick in progress is cancelled. What it had built up is blended into the next ticks. |
| Anything else: the same tick rate, a new one that isn't sooner, or nothing left to tick (the sum is now 0) | The tick in progress keeps its place and lands with what builds up over the whole of it: what it had built up so far, plus the new rate for the time it has left. The ticks after it add the new amount, on the new tick rate if that changed, or the meter stops if nothing is left. |
| That tick would add 0 | It is cancelled instead, since there is no point waiting for a tick that adds nothing. |

"Sooner" means the new tick rate is strictly less than the time the tick in progress has left. If they are equal, it waits.

### Why not just restart the tick every time

That was the first version, and it is what a plain `LinearDiscreteMeter.SetDerivative` does: reset the tick and report what was built up. For this meter it meant every change to the sources threw away the tick's place. A source added and removed quickly could keep the meter from ever ticking, and each time there was a lump of built-up value to deal with.

Keeping the tick's place wherever possible means most changes don't build anything up at all. The tick was going to land at a certain time and it still does. Only its amount changes.

### Why a tick is only cancelled for something sooner

Waiting for the tick in progress is the least surprising thing to do, as long as it doesn't delay anything. If the new schedule would have ticked before the old tick lands, waiting would make the meter slower to react than the new sources ask for, so that is the one case where the old tick is given up.

### A tick lands with what built up over it

10 every 4, replaced 3 into a tick by 40 every 4: the tick has built up 7 and 1/2, and the 1 it has left is worth 10 at the new rate. It lands at 4 with 17, and the 1/2 goes where every dropped fraction goes, the spillover. The ticks after it add 40. If the sources change several times during one tick, each rate counts for the time it lasted.

The meter keeps two things for this: what the tick in progress had built up at the last change (`BuiltUpAtLastChange`) and how far into the tick that was (`TimeIntoTickAtLastChange`). From that point the tick builds up evenly to the amount it will land with, and the spillover's rate is the true rate minus that. A tick that nothing changed during builds up evenly from 0 over its whole length, which is the ordinary case and works out to the same thing as before.

*Why:* the version before this landed the tick with whatever the rate was at that moment and corrected nothing. That is simple, but how much a source delivered depended on where the ticks fell. One added just before a tick landed got a full tick. One added and removed between two ticks delivered nothing. One swapped for something weaker late in a tick lost most of what it had built up. In a combat that meant pausing an attack partway through a tick added a tick of damage, and nullifying one partway through a tick took nothing away.

*Why this doesn't bring back the jolts:* a version before that one did correct, by putting the whole difference into the spillover at once. Every change to the sources jolted the spillover, sometimes by several whole units, and those jolts caused the hardest bugs (leap years starting and stopping in a loop). Here the correction goes into the tick itself. A change to the sources never moves the spillover at once. It changes the spillover's rate, and over the rest of the tick the spillover only takes in the fraction that tick drops, which is less than 1.

*What it costs:* a tick that the sources changed during is a one-off amount, and the ticks after it are different. So every change partway through a tick waits for that tick to land, and the meter keeps a tick card on the timeline more often than it used to.

### When the sources go away

When the sum becomes 0 partway through a tick, the tick lands when it was due with what it had built up, and then the meter stops. 50 every 10, removed at 4, adds 20 at 10. Going to 0 never starts a blend. If what had built up is less than 1 there is nothing to land, so it goes to the spillover and the meter stops straight away.

"Stops" has one exception: if the spillover holds 1 or more by then, the meter leaches it (see "Leaching what is left").

*Why it lands when it was due and not at once:* it is the same rule as for every other change that isn't sooner. The tick keeps its place and only its amount changes.

## Spillover and leap years

### What the spillover holds

Dropping the fraction from each tick loses a little every tick. At 7/25 ticking every 5, each tick should add 1 and 2/5 and adds 1.

The spillover is a `LinearContinuousMeter` whose rate is the true rate minus the rate the ticks are actually applying. It rises (or falls, for a negative rate) steadily as time passes, with no bookkeeping needed per tick. It also receives the part of a cancelled tick that didn't divide evenly into a blend.

*Why a real meter:* it keeps itself up to date as the timeline advances, and threshold events can be put on it like on any other meter. An earlier version held it as a plain number, which meant the meter had to do all of that by hand.

### How a leap year pays it back

Three threshold events watch the spillover, each with a fixed threshold:

- **+1, rising:** start a positive leap year.
- **-1, falling:** start a negative leap year.
- **0:** end the leap year that is running.

During a positive leap year every tick adds 1 more. That makes the ticks apply more than the true rate, so the spillover's rate turns negative and it comes back down to 0, where the end event fires.

With 7/25 ticking every 5:

| Time | What happens | Spillover |
|---|---|---|
| 5, 10 | Ticks of 1 | 2/5, 4/5 |
| 12 | The start event fires (see "early" below). Nothing changes yet | 24/25 |
| 15 | A tick of 1 lands and the leap year starts | 6/5 |
| 20 | Leap tick of 2 | 3/5 |
| 25 | Leap tick of 2. The spillover is back to 0 and the leap year ends | 0 |

That is 7 over 25, exactly.

### Why an event only sets a flag

When a leap year event fires, the meter only notes which leap year the ticks *should* be in (`UpcomingLeapYear`). The amount per tick changes when the tick in progress lands (`CurrentLeapYear`), or straight away if no tick is in progress.

*Why:* the tick in progress stays in the leap year it started in. The earlier version changed the tick in progress the moment the event fired and corrected the spillover for it, and that correction could itself push the spillover back across the threshold that had just fired, so the events could set each other off forever.

### Why 1 per tick, and never 0

A leap year adds or takes exactly 1 per tick, which keeps the meter's movement as even as it can be.

If adding the leap year's 1 would make a tick add exactly 0, it is bumped one further in the leap year's direction. This only happens when a leap year is running the opposite way to the sources (after the sources flip sign partway through one). The rule is that a meter with something acting on it never has a tick that adds nothing. The same rule applies after a blend's share is added.

### The events are made when needed and forgotten when they fire

- A start event exists unless its own leap year is the upcoming one.
- The end event exists only while a leap year is upcoming.

When one fires, the meter forgets it and makes whatever the rules above now say is missing. They are `LeapYearEvent`s, which are `ReachThresholdEvent`s that tell the meter through `Occurring` and add only their place next to the tick card (see "The tick card").

*Why:* every event the meter cares about is on the timeline, so the timeline's own cloning and rewiring covers all of them. A design with permanent events that went quiet between uses was considered, and so was a special event type that called the meter directly. Both needed the meter to depend on events that weren't on the timeline, or needed their own cloning rules.

Three things follow from using plain threshold events:

- **A start event isn't relied on when the spillover is already past its threshold and not on its way back.** A threshold event fires on a crossing, so there it would wait forever. The meter starts the leap year itself and works out the events again. This is checked whenever the events are worked out and whenever the rate changes, since a new rate can turn the spillover around while it is past a threshold.
- **If the spillover is past a start threshold but on its way back, no leap year is started.** It is being paid back without one. This comes up on a whole-number timeline with a tick rate of 1: a leap year running against sources that have since flipped pays back faster than 1 per time unit, so its end event can occur (early, below) while the spillover is still at or past the start threshold. Starting the leap year again there would make a new end event that also occurs at once, and so on forever.
- **An event the meter still refers to is trusted when it fires.** The meter doesn't check the spillover's value first. On a whole-number timeline an event can legitimately fire a little early (below), and a check would reject it, make a new one, and loop.
- **When a leap year flips straight to the opposite one, the old end event is dropped,** not reused: the meter stops listening to it and marks it as unable to occur, which also leaves it with no time, so the timeline throws it away. One big jump in the spillover can flag both the end event and the opposite start event, and without this the old end event could end the new leap year.

### Early on a whole-number timeline

A threshold event's time is turned into the timeline's number type. On a whole-number timeline that drops the fraction, so an event can fire up to one time unit before the spillover really reaches the threshold. In the table above the spillover reaches 1 at 12.5 and the event fires at 12.

Since the event only sets a flag for the next tick, this changes which tick a leap year starts on by at most one, and the totals still come out exact. On a `double` timeline the time is the closest representable value and this doesn't happen.

### One leap year event per moment

On a whole-number timeline, once one of a meter's leap year events has occurred, the meter's other leap year events are held until the timeline moves. That covers the ones already waiting and any the meter makes before then. A held event whose time would be now counts as 1 time unit away instead. When the timeline has moved the hold is over, and a held event whose threshold the spillover has got to by then is due at once.

*Why:* one event occurring early is harmless, but what it changes can leave the next event under 1 time unit away too, and that one's change the one after. All of those times round down to now, so the events set each other off forever without the timeline moving. Two ways into that were found:

- A start event occurs early while the spillover is still on the far side of 0. The leap year looks already over, so it is ended on the spot, the start event is made again, and it is due now again.
- The spillover is moving by more than 1 per time unit both in the leap year and out of it (a blend can do this), so the start and the end are each under 1 time unit apart and take turns.

A source of 3 every 3 that is joined at 1 by a source of -2 every 1 is enough to do it.

Holding makes the later events late by under 1 time unit where the first was early by under 1. An event still only sets a flag for the next tick, so this also moves a leap year by at most one tick, and the meter plus its spillover is still exact. The meter itself can read 1 off for a tick while that happens.

- **An instant change that jumps the spillover over a threshold isn't held.** That isn't rounding, and it can't feed itself.
- **A held event that is due when time moves is marked due the way an instant change marks it.** A threshold event that was passed during an advance can't be left to notice by itself on a whole-number timeline: how long ago it was passed rounds to 0, and the next advance of 0 (another event at the same moment occurring first) makes it forget.
- **On a floating point timeline nothing is held.** Times aren't rounded down there, so an event that is due now really is.

### Leaching what is left

A leap year only pays the spillover back while there are ticks to add its 1 to. When the sources go away there are none, so whatever the spillover held would sit there until something next acted on the meter. That is often 1 or more: a leap year cut short leaves between 1 and 2, and a cancelled tick that was too small to blend can leave several.

So a meter with nothing acting on it leaches. While its sources ask for nothing, no blend is being paid out, and its spillover holds 1 or more either way, it ticks 1 toward the spillover every `BattleTuning.SpilloverLeachTime` (provisionally 50). The spillover gives that 1 up evenly over the tick, the same way it follows any other tick. When a leach tick lands the meter looks again, and stops once the spillover holds less than 1. `IsLeaching` says whether it is doing this.

-21/4 left with nothing acting: -1 at 50, 100, 150, 200 and 250 from then, and -1/4 stays in the spillover.

- **A leach tick always has a tick card,** since whether there is another is decided when it lands.
- **A source that arrives during a leach tick is treated like any other change partway through a tick.** If it ticks sooner, the leach tick is cancelled and what it had paid off goes back to the spillover (it is under 1, so it can't be blended). If not, the leach tick keeps its place and lands with what both built up.
- **Anything that changes the rate without making it something other than 0 leaves a leach alone.** A subclass can ask for the rate to be worked out again for its own reasons, and that shouldn't start the leach tick over.
- **A paused meter doesn't leach.** It carries on from where it was if it is resumed.
- **A subclass can refuse a leach in one direction** by overriding `CanLeach`. A leach tick that is running when it becomes refused is cancelled like any other, so what it had paid off goes back to the spillover, and the leach starts again from nothing once it is allowed. `HealthMeter` uses this for Intangible and Cursed.
- **Setting the leach time to 0 or less turns leaching off.**

*Why slowly:* this is value that was earned while something was acting on the meter, arriving after that thing has gone. One at a time and far apart, it reads as the meter settling. All at once it would be a jump with nothing visibly causing it.

## Blends

### What they are for

When a tick is cancelled, what it had built up is owed. Putting all of it into the spillover would work, but the spillover is paid back at 1 per tick. Cancelling a 50-per-10 tick at 9 would put 45 there and take 45 ticks to deliver, and if the new sources point the other way the meter would visibly creep the wrong way the whole time.

A blend delivers it quickly but not too quickly.

### How the amount is split

1. The amount is what the cancelled tick had built up: its amount × how far through it was.
2. The number of ticks is the time the cancelled tick had left ÷ the new tick rate, rounded up.
3. Each of those ticks adds the whole-number part of amount ÷ ticks.
4. Whatever is left over, including any fraction, goes into the spillover for an ordinary leap year to deliver.

50 every 10, cancelled at 4 by a source ticking every 4: 20 is built up, the tick had 6 left, so that is 2 ticks adding 10 extra each, the second at 12.

*Why rounded up:* so that none of it lands sooner than the cancelled tick would have. The last of it can land up to one new tick later than the cancelled tick was due.

If the amount is too small to give every tick at least 1, there is no blend and all of it goes to the spillover.

### Why the blend is kept out of the spillover

The blend's share is part of what each tick adds, but it is left out when working out the spillover's rate, and the amount being blended is never put into the spillover.

*Why:* if it were, the spillover would sit far above +1 for the length of the blend. A leap year would start on top of the blend, delivering faster than intended, and then overshoot. Kept apart, the leap year events only ever see the small leftover, and their thresholds keep their meaning.

### Changes during a blend

- **The tick rate changes and waits:** the tick in progress lands with its share. What the blend still owes is then spread again on the new tick rate, over the time the blend had left.
- **The tick rate changes and cancels:** what the blend still owes and what the cancelled tick had built up are spread together, up to when the blend would have ended.
- **The sources go away:** the tick in progress lands with what it had built up and its share of the blend. The rest of the blend is still paid out on the current tick rate, with ticks that add only the blend's share. Then the meter stops.

In each case the rule is the same as for the first blend: nothing lands sooner than it would have.

## The tick card

Several things wait for the tick in progress to land: any change to the sources partway through it (the ticks after it add a different amount, maybe on a new tick rate, or the meter stops), and a leap year starting or ending. A blend also ends on a particular tick.

A leach tick is one more: what happens after it is decided when it lands. Whenever any of those is pending, the meter keeps a card on the timeline at that tick. When it occurs, the meter starts its next tick with whatever is now due. The card's face is the meter itself, so in a debugger the card's description is the meter's, which says what is waiting.

*Why a card and not handling it inside the advance:* if the timeline moved past the tick, the meter's rate would change between two events. Any other event on this meter (reaching a maximum, say) predicts its time from the current rate, so it could be missed, or could fire for something that was no longer going to happen. Stopping the timeline at the tick lets every event work out its time again from the new rate.

*Why not make the other events aware of the coming change:* that would have meant the meter's threshold predictions looking ahead through a rate change, and the data that orders events firing at the same time (`TransitionData`) would no longer describe what actually happened.

A card that is no longer needed is taken off the timeline if the timeline allows it at that moment. If not, it stays, is reused if something waits again, and is ignored if it occurs first.

The cards and the leap year events use the `MeterBookkeeping` priority. It comes after the threshold triggers so that a threshold event set off by a tick still sees the rate that caused it.

When a meter's tick card and one of its leap year events are due at the same moment, the tick card goes first. `LeapYearEvent` says so through `IOkTiebreaker`.

*Why the card first:* the card starts the next tick with whatever is due by then, which changes how fast the spillover is moving. A leap year event that was due under the old rate (on a whole-number timeline, perhaps only because its time had its fraction dropped) may not be due any more. Going second, it only occurs if it still is.

*Why set an order at all:* without one the two fell to their UUIDs, which are random. The same combat could go either way by 1, and so could a clone and its original, since events made after the clone was taken get their own UUIDs on each side.

## Advancing

### Asking is separate from doing

`AdvanceTicks` takes a state and a length of time and returns the state afterwards. It changes nothing. `CommitTickState` is what makes a result real.

*Why:* simulating needs to be able to ask what would happen. The first version of the override changed the meter's value partway through working it out, which made that impossible.

### The fallback inside the advance

The tick card should always stop the timeline at the right tick. If something else moves the meter past it anyway (calling `OnAdvance` directly, or removing the card), the advance is split at that tick: the time before uses the old schedule and the time after uses the new one. `MidAdvanceRateChanges` counts how often this happens. Every test checks it is 0, which is how they show the timeline really did stop.

### Landing exactly on a tick

On a `double` timeline, adding the elapsed time to the tick's progress and taking the remainder can come out a hair to either side of a tick. So `LinearDiscreteMeter` has one method, `TimeUntilTick`, that every prediction of a tick's time comes from, and the advance compares the elapsed time against that same calculation. If they are equal it lands exactly on the tick.

*Why:* subtracting a number from itself is always exactly 0, but only if both sides are worked out the same way. Before this, about 2.3% of random floating point cases missed their tick.

An advance can also stop a hair short of a tick, when some other event was due at what should have been the same moment and its time came out a hair smaller. The tick is then still in progress, a hair from landing, and the next advance lands it. (An earlier version of the remainder calculation rounded that hair away and put the meter on the tick without counting it, which lost the tick.)

## Pausing

`Pause` and `Resume` are protected, for a subclass that needs time to stop moving the meter for a while. `IsPaused` says which state it is in.

`Pause` is what `HealthMeter` uses when its combatant is knocked out or killed, so that nothing over time changes the health of someone who is down. `Resume` carries a paused meter on from exactly where it was. Nothing calls it at the moment: a revived combatant comes back through `StartFresh` (below), and being Intangible, which used to pause and resume, is now a change of rate instead. It is kept for a meter that needs a true pause-and-carry-on later, and it has no tests until something uses it, since it can only be reached from a subclass.

While paused:

- **Advancing changes nothing.** The meter keeps its sources, its place in the tick in progress, its leap year and its blend.
- **Threshold questions are answered as a meter that isn't moving.** `LinearDiscreteMeter` asks `IsStill` instead of checking the derivative for 0, and this meter says it is still while paused.
- **The spillover's rate is 0,** and it gets its old rate back on resuming.
- **There is no tick card.**
- **Instant changes and changes to the limits work as normal.**
- **Sources can still be added, replaced and removed.** The schedule doesn't change until the meter is resumed, and then it changes as if the sources had just changed.

*Why not unsubscribe the meter and its spillover from the timeline:* that was the first idea, and it does freeze both values. But three things on the timeline predict from the stored rates and would keep waiting for a meter that isn't moving: threshold events on the meter, the leap year events on the spillover, and the tick card. And `InstantChange` is only cleared when a meter advances, so an instant change made while unsubscribed would look like it had just happened for the whole pause. Staying subscribed and doing nothing on an advance avoids all four, and there is no advance order to put back afterwards.

*Why a change while paused waits:* working out a new schedule starts ticks, moves the tick card and sets the spillover's rate, which is everything a pause has stopped. Noting that something changed and doing it once on resuming keeps the pause simple.

### Starting fresh

`StartFresh` (also protected) puts the meter at a given value with nothing changing it, as if it had just been made. It removes every source, drops the tick in progress without landing it, forgets any blend, leap year and spillover, and ends a pause. The jump to the new value is an instant change, so thresholds between the old value and the new one notice it.

*Why it exists:* a pause keeps everything for later, which is wrong when the meter should come back clean (a combatant brought back from a KO shouldn't be hit by the rest of a tick from before it). Removing the sources isn't enough, since the rule is that the last tick still lands when the sources go away. Only this class can drop a tick, because its public `SetDerivative` refuses.

*Why it clears the sources too:* anything still holding a key from before would otherwise remove or replace a source later. `ModifierGroup.Clear` retires the keys it has given, so those calls find nothing.

A subclass with groups of its own clears those before calling it. Whatever they still hold starts ticking from that moment.

## Cloning

`Clone` follows the same pattern as the other meters: a clone constructor that only lets values be set, with `Clone` finding and filling in everything.

Things specific to this meter:

- **It takes its spillover, its group of sources, its events and its tick card from the clone context,** and makes none of its own. Whichever of them the timeline has already cloned are found there. If the clone made new ones, there would be two spillover meters and the events would be watching the wrong one.
- **It doesn't listen to its events.** Rewiring the original's events does that, as for anything else that listens to an event.
- **It registers itself before cloning the tick card,** since the card's face is the meter.
- **It moves its spillover after itself in the advance order.** The meter has to advance before its spillover, and if the timeline cloned an event first, the spillover's clone was made first.
- **A subclass overrides two methods, not `Clone`.** `CreateEmptyForClone` makes one of the subclass with its own clone constructor, and `CopyPropertiesForClone` copies whatever the subclass adds (after calling the base). `Clone` itself keeps the order of the steps above, so a subclass can't get them wrong. This is the same shape as `TimedTempChange`.

**Whatever owns the meter has to clone it before the timeline's events are rewired.** Unless a tick card happens to be on the timeline, nothing on the timeline refers to the meter itself. The leap year events only know its spillover. If the meter was never cloned, rewiring throws.

## Fractions

Everything exact in this meter is a `Rational<long>`, and all conversions go through `RationalConversion`:

- A number becomes the simplest fraction that converts back to exactly that number, so 3.3333333333333335 is 10/3 and not a sixteen-digit fraction.
- Results other than the sum are rounded to a denominator of at most 10,000,000, after being worked out in a wider type so the working itself can't overflow.
- The spillover's own value is kept to that denominator too. A meter of fractions moves over time with `RationalConversion.AddOverTime` and takes instant changes with `RationalConversion.Sum`, which both work in the wider type and round the result. They are exact whenever the exact answer's denominator is small enough.

*Why:* the fraction library reads a `double` through its decimal digits and wraps silently on overflow. With its own conversion, a rate of 3/10 at a tick rate of 10/3 gave a spillover rate of 1/66666666666666670 where it should be exactly 0.

*Why the spillover's value too:* on a `double` timeline most lengths of time aren't simple fractions, so each advance multiplied the spillover's denominator by another large number. Comparing a fraction like that with the spillover's limit of a billion overflowed, the comparison came out wrong, and the spillover was thrown to the limit.

## Known limits

- **On a floating point timeline, things meant for the same moment can come out a hair apart.** A threshold event occurs when the timeline has moved by exactly the time it worked out, whatever rounding did to its meter's value, so awkward values no longer leave it a hair off zero and refusing to fire. But a tick and something else due at the same time (a source being added or taken away, say) can land a hair apart and in either order. Since a tick lands with what built up over it, that changes the tick by no more than a hair of time is worth, though `MidAdvanceRateChanges` goes up when the tick lands a hair before its card.
- **With awkward values the spillover is rounded, not exact.** Once its exact value would need a denominator above 10,000,000 it is rounded to the closest fraction that fits. With kind values on a whole-number timeline the denominators stay small and it stays exact.
- **At the meter's minimum or maximum, the spillover keeps running.** A meter pinned at its limit with an inexact rate keeps starting and ending leap years, so a simulation of it never runs out of events by itself.
- **Asking what would happen covers the meter, not its spillover.** The answer gives the value and schedule. It doesn't say what the spillover would be.

*made with Claude*