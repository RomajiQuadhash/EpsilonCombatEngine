# Attack structures

Dec 3, 2026 · drafted by Claude from `test-machine` as it is (`a1a2209`) · no code was changed to write this

A standard list of the shapes a move can take, for building scenarios from known parts instead of from scratch. Part 1 is every shape the scenarios already use, with where each is used. Part 2 is shapes no scenario uses yet: some can be written in a `fight.json` today, and some would need a change to Combat first, which is Romaji's to agree to. Jab and Strike are given at the accuracy they are meant to have (105% and 100%), which is 10% more than the scenarios use today.

The numbers given are what the scenarios use, as a starting point. They assume Attack equal to Defense and no Guard, where a move's power is the health it takes (`CLAUDE.md`, "Things that are easy to get wrong").

## How to read a shape

Every move is made of the same few parts, and an archetype is a common way of filling them in.

- **Timing**, written `windup / ownTime / delayAfter`: how long before it starts, how long it runs once started, and how long after it ends until the user's next turn. Windup and delayAfter stretch with the user's speed. ownTime doesn't.
- **Delivery**: damage over time (a damage phase), instant damage, or a bleed. *Why it matters most:* damage over time chips the Guard as it starts, so it is what Staggers and Breaks. Instant damage ignores the Guard and meets the Defense alone.
- **Target**: one opponent, all opponents, one ally, all allies, self, or a knocked out ally.
- **Gate**: a cost (MP, Charge) that is spent, or a requirement (a meter in a range) that is only checked.
- **Accuracy and chances** are given here as percentages. A `fight.json` writes them as exact fractions (95% is `"19/20"`, 25% is `"1/4"`), since every number in a file is exact.
- **Bias**: what the AI adds to the move's score, for an effect whose worth it can't see from damage. Every status and stat change in the scenarios has one.

A move can have several beats, each `offset` after the move starts, and each beat can land on the targets or on the user (`onUser`).

## Part 1: the shapes already in use

### Damage

**1. Jab: the quick filler.** Timing 1 / 4 / 3, power 10 to 12, accuracy **105%** (the scenarios use 95% today). A small damage phase that is ready again almost at once.
- *Why 105%:* at 100% or more a hit always lands, so at even Precision and Evasion a Jab never misses. The 5% over 100% does two things. A hit's quality is rolled twice from half the hit rate, so it is Direct a little more often than Barely (27.6% against 22.6%). And it takes a small Precision deficit before a Jab can miss at all: the hit rate is the accuracy times the Precision-over-Evasion multiplier, so a Jab still always lands down to a multiplier of about 0.95, where a Strike starts missing below 1.
- *Used in:* nearly every Battle, and TestMachine's `fight.json`.
- *What it is for:* the second source that Breaks a Staggered Guard. It is fast enough to land inside another hit's damage phase, and too weak to Stagger a full Guard by itself.

**2. Strike: the standard hit.** Timing 4 / 8 to 10 / 6, power 30, accuracy **100%** (the scenarios use 90% today), often with a `missAnimation` ("Whiff", 2) so a miss still takes time.
- *Why 100%:* a Strike lands every time at even Precision and Evasion, and is Direct and Barely equally often (25% each), so its damage is predictable. Misses then come only from a real Precision or Evasion gap, which is what the accuracy stats are for.
- *Used in:* every Battle's heroes, and Shellbacks' Cleave and Pierce in larger and smaller sizes.
- *What it is for:* the baseline every other move is measured against. A Battle's numbers start from "how many Strikes does this enemy take".

**3. Heavy hit: Staggers alone.** Timing 5 to 8 / 8 to 10 / 4 to 7, power 28 to 85, against heroes' Guards of 12 to 15.
- *Used in:* Mandible (Shellbacks), Club (Twin Ogres), Slam (Siege), Smash (Coven), Cleave (The Warden), Scourge (We Have to Kill Them), Haunt (Phantoms).
- *What it is for:* an enemy's main attack. At the top of that range its chip takes a hero's Guard to 0 by itself, so two of them overlapping Break it. Twin Ogres is built on exactly that (Club: 85).

**4. Telegraphed heavy hit.** A long windup (14 to 25) and a long delayAfter (30 to 60), so the player sees it coming and has turns to answer it.
- *Used in:* Haymaker (Pincer), Club and Late Club (Out of Step), Club (Drag Your Feet), Crush (Defang).
- *What it is for:* Examples. The windup is the lesson's clock: Freeze it, Nullify it, slow it before it is chosen, or overlap your own hits before it lands.

**5. Sweep: damage over time on everyone.** Timing 5 to 6 / 6 to 8 / 8 to 9, power 12 to 16, accuracy 75% to 80%.
- *Used in:* Sweep (Shellbacks, Swarm, TestMachine's `fight.json`).
- *What it is for:* many weak enemies. Each target is rolled for on its own, and it chips every Guard at once, which sets up several Breaks for the rest of the party.

**6. Bolt: instant damage for MP.** Timing 2 to 6 / 0 / 5 to 8, power 24 or so, MP 4, or no cost at a lower power.
- *Used in:* Bolt (Shellbacks, Coven, Phantoms, We Have to Kill Them), Lightning (The Warden, TestMachine's `fight.json`), Zap, Needle, Volley, Smite.
- *What it is for:* damage that a Guard can't soak. Against a turtle (Tuck, a thick Guard) it is the honest way through, and Silence answers it.

**7. Snap: the Examples' plain hit.** Timing 3 / 0 / 3, instant, no roll.
- *Used in:* Strike in most Examples, Quick Shot, Poke.
- *What it is for:* a hit whose result is exactly known, so an Example's numbers can be counted out ("four Strikes before two Bites").

**8. Countdown: the big instant hit.** A windup of 10 to 40, power 200 (enough to end the fight), no roll, and a delayAfter long enough that it only comes once.
- *Used in:* Haymaker (Quick Draw), Crush (Shell Game), Quake (Pincer), Ruin (Lingering Venom), Doom (Crack the Shell), Wail (Sharp Eye), Backstab (Blindside), Meteor (Phase Out), Overload (Discharge). In Battles, smaller versions: Execute (Red Harvest, 9 / 0 / 8, power 40), Doom (Coven).
- *What it is for:* the deadline in an Example. Win before it lands, or stop it landing (Daze its user's turn, go Intangible, take the Charge it needs).

**9. Area instant.** Wail (Phantoms): 6 / 4 / 8, power 20 on all opponents.
- *What it is for:* pressure on the whole party at once, which no Guard softens.

**10. Bleed.** Rend (Red Harvest, We Have to Kill Them, TestMachine's `fight.json`: 3 to 4 / 6 to 12 / 6), Cleave (Red Harvest), Gash (Bleeding Out: one huge bleed, then a delayAfter of 40).
- *What it is for:* a threat that outlasts the hit. A bleed lets health go below 0, so a combatant that `canBeKilled` can die from it after the fight looks safe. It gives a healer a job with a deadline.

**11. Lingering poison: a long, slow damage phase.** Venom (Lingering Venom): 2 / 2 / 4, power 36 over 30, in 15 ticks.
- *What it is for:* a damage phase that is still running when the next hit comes, which is the overlap the Guard rules reward. Its rate is small, so it chips little by itself.

**12. Opener and follow-through: instant, then a damage phase.** Two beats: instant damage at once, damage over time a little later.
- *Used in:* Sweep (TestMachine's `fight.json`: 5 instant, then 12 over 4 from offset 4), Cataclysm (Siege: 35 instant, then 100 over 6 from offset 1).
- *What it is for:* a hit that hurts even through a Guard, and then chips it. Cataclysm is a Charge spender, so it is also a countdown.

### Damage with something extra

**13. Damage and self-heal.** Pound (Hex): 25 instant to the target, and 60 healing over 20 to the user.
- *What it is for:* an enemy that outlasts a slow party. Hex (Cursed) is the answer the Example teaches.

**14. Escalator: damage that makes its user stronger.** Piston (Clockwork): a damage phase, and a Speed Ratio of +1/10 on the user for the rest of the fight. These add up.
- *What it is for:* a fight that gets harder the longer it lasts, so racing and holding back are both real plans.

**15. Phase finisher: damage gated by Progression.** Finisher (TestMachine's `fight.json`: 8 / 6 / 10, needs Progression 2), Doomsday (The Warden: on all opponents, needs Progression 3 and spends it).
- *What it is for:* a boss's second act. The move is closed until the boss has built up to it, which tells the player when it can come.

### Changing stats

**16. Self buff.** Bellow (Twin Ogres: Attack +1/2), Rally (The Warden, TestMachine's `fight.json`: Attack, plus a point of Progression), Wind (Clockwork: Speed +1/2), Quicken (Head Start: Speed +1), Tuck (Shellbacks: GuardStrength +1, so chip does half).
- *What it is for:* an enemy turn that isn't an attack, which buys the heroes time and threatens later. `endsWhenUserDown` keeps a buff from outliving its user.

**17. Ally buff.** Haste (Swarm: Speed +1, MP 3), Focus (Sharp Eye: Precision +1/2).
- *What it is for:* a support hero. Haste matters because speed is measured against the fastest: a Hasted ally can become the fastest, which stretches everyone else.

**18. Expose: the Guard opener.** GuardStrength −1 for 40 (Shellbacks, The Warden, Siege), −2 (Crack the Shell), or with Defense −1/2 as well (TestMachine's `fight.json`).
- *What it is for:* a turn spent now so that later hits Stagger. It is the setup half of a combo, and the AI only takes it with a bias.

**19. Hobble: the slow.** Speed −1 for 20 to 40, or −3 (Head Start).
- *Used in:* Twin Ogres, Drag Your Feet, Siege, Clockwork, Head Start.
- *What it is for:* timing. It only stretches what the target hasn't started yet, so it is about when it is used. Against the fastest enemy it also takes the stretch off your own side's times.

### Statuses

**20. Freeze (Paused).** The target's turn and the move it has in the air both wait, then carry on. 9 or so, often for MP.
- *Used in:* Twin Ogres, Out of Step.
- *What it is for:* putting two enemies out of step, or pushing one hit out of another's way.

**21. Daze (Unaware).** A turn that comes while it lasts is lost, and comes back when it ends.
- *Used in:* Twin Ogres, Blindside.
- *What it is for:* stopping the next move from being chosen at all. Freeze only holds one, and it still comes afterwards.

**22. Hush (Silence).** No MP can be spent.
- *Used in:* Coven, The Warden, Phantoms, We Have to Kill Them, Hush, Defang, TestMachine's `fight.json`.
- *What it is for:* shutting off a caster: its heals, raises and Bolts. Coven's whole trade-off is who to Hush.

**23. Defang, Wither (Nullified).** The target deals no damage while it lasts.
- *Used in:* Defang, Phantoms.
- *What it is for:* a hit that would land anyway, made harmless. It works on a move already on its way, which a slow doesn't.

**24. Hex (Cursed).** No healing reaches the target.
- *Used in:* Coven, Hex.
- *What it is for:* the answer to a healer or a self-heal.

**25. Fade, Phase, Veil (Intangible).** Damage can't reach the target. Fade and Phase are on the user, Veil on an ally.
- *Used in:* Phantoms, Phase Out.
- *What it is for:* dodging one known hit. A damage phase that starts during it chips the Guard when Intangible ends, and a tick that was partway through still lands with what it had built up, so it is about timing, not about being safe.

### Meters

**26. Drain: take the Charge a big move needs.** Sap (Siege: Charge −3, MP), Drain (Discharge: −5).
- *What it is for:* stopping a countdown before it can be chosen, by taking what its requirement asks for.

**27. Builder: a point of Progression.** Rally (above).
- *What it is for:* a boss that moves through phases at a pace the player can see in the meter.

### Healing and revives

**28. Mend: healing over time.** Timing 2 / 6 to 8 / 6, 30 to 60, MP 2 to 3, no roll. Dark Mend and Patch are the enemy and stronger versions.
- *What it is for:* the healer's main job. It comes in ticks, so a big hit can still land before it is done.

**29. Staunch: instant heal.** Red Harvest: 1 / 0 / 5, 35, MP 3.
- *What it is for:* a save in time, against a bleed that is about to kill.

**30. Raise: revive.** Timing 6 / 0 / 8, MP, back at a set health. Raise Kin (We Have to Kill Them: 2 / 0 / 4) is the fast enemy version, with a bias of 50.
- *What it is for:* making a knock out not the end, which is why `canBeKilled` and bleeds exist: only death is final.

### Not attacks

**31. Wait.** 0 / 0 / 5, or 3 to 4. Passing a turn, to let something else land first.

**32. Escape.** Run Away (TestMachine's `fight.json`). Ends the fight with an `Escape` ending.

## Part 2: shapes no scenario uses yet

### Can be written in a `fight.json` today

**33. Flurry: several small hits.** Three beats of instant damage at offsets 0, 2 and 4, each rolling to hit on its own.
- *What it would be for:* damage that is reliable in total but rarely all or nothing. Against high Evasion it lands some, where one big hit would miss outright.

**34. Fuse: a delayed blast.** One beat at a large offset (12, say), with ownTime to match.
- *What it would be for:* a hit that is on its way for a known time after it starts, with no windup to stretch. Hobble does nothing to it once started and Freeze only holds it, so Intangible, Nullified and knocking out the user are the answers.

**35. Double tap: a self-overlap.** Two damage phases in one move, the second starting while the first still runs (offset 2, each duration 8).
- *What it would be for:* a move that can Stagger and Break by itself. *Why it is risky:* the Guard rules say Break needs two sources so that it takes lining up, and this lines itself up. Keep the first one small, so the Stagger has to come from the Guard already being low.

**36. Rider: a hit with a chance of a status.** Strike with `ApplyStatus` (Unaware, 6) at a 25% chance, or Hobble at 33%.
- *What it would be for:* a Battle's ordinary hits feeling different from each other, without a turn spent on setup.

**37. Blind and Smoke: accuracy changes.** Precision −1 on a target, or Evasion +1 on the user. No scenario changes either.
- *What it would be for:* the accuracy rulesets finally mattering. The rulesets report says Precision and Evasion are close to even in every Battle, so a scenario built around them needs a real gap.

**38. Shield Wall: Defense or GuardStrength for every ally.** `AllAllies`, a ChangeStat on Defense or GuardStrength.
- *What it would be for:* a turtle party, and a reason to Hush or Expose first.

**39. Group heal and group status.** Mend on `AllAllies` at a smaller amount, or Hush on `AllOpponents` at a shorter duration.
- *What it would be for:* a healer or controller that is stronger the more there are to reach, which makes Swarm-like fights about them.

**40. Refill: MP back.** A ChangeMeter on MP, on the user or an ally.
- *What it would be for:* a support that keeps a caster going, and a target worth Hushing.

**41. Wind-up: a Charge builder.** A ChangeMeter adding Charge on the user, so a Charge spender comes sooner than the meter's own gain would bring it.
- *What it would be for:* a countdown the enemy can speed up, which turns Drain from a one-off into a race.

**42. Glass hit: a big Direct bonus.** `directBonus` on one move, or accuracy 200%, at which every hit is Direct.
- *What it would be for:* a move that is all about landing well. With `rollsToHit` it is a gamble, and with accuracy 200% it is a sure thing that costs something else.

**43. Long whiff: missing costs time.** A big `missAnimationTime` (6, say) on a strong move with middling accuracy.
- *What it would be for:* a hit that is worth punishing when it misses, which gives Precision debuffs a second job.

**44. Mood moves: gated by Vibe.** A requirement on Vibe, such as a Rage move that needs Vibe −1/2 or lower.
- *What it would be for:* a hero whose choices open and close with their mood. Vibe is a meter and a range rule so far, and nothing in a file moves it but ChangeMeter, all at once. A gradual shift is 48.

**45. Sleep.** The status exists, but nothing wakes the target: it only ends when its time is up. It also takes the target out of who counts as fastest.
- *What it would be for:* Freeze with a twist, since a sleeping fastest enemy stops stretching everyone else. Use it with a short duration until waking exists.

### Would need a small change to Combat first

**46. Cleanse: take a status over and end it soon.** Combatants already has this: `TakeOverStatus` gives a status a new owner, whose own event then removes it when its time comes, and the old owner's event no longer can (`Combatants.md`, "Status effects"). Combat never uses it. What is missing is a way for `ApplyStatus` to take over a status the target already has, instead of being refused for it: a flag on the effect, say `"takeOver": true`.
- *How it would be written:* Cleanse is `ApplyStatus` (Silence, 1, take over) on an ally. The Silence it finds is the Cleanse's from then on, and ends after 1. One effect per status, so a Cleanse that clears Silence and Cursed has two.
- *What else the same flag gives:* taking over with a long duration is **Extend** (an enemy keeping its own Freeze on a hero longer), and an enemy taking over a hero's buff-like status, such as Intangible, with a duration of 1 is **Dispel**.
- *What it doesn't reach:* stat changes. They have no owner and add up instead of refusing a second one, so ending one early would need something else.

**47. Better riders on a Direct hit.** A status or stat change with a chance (36) has the same chance whatever the hit's quality. A Direct hit landing it more often would make Precision worth more than its damage. What is missing is a chance by quality, on `ApplyStatus` and `ChangeStat`: say `"directChance"` (used on a Direct hit in place of `chance`) and `"barelyChance"` (on a Barely hit), each defaulting to `chance`.
- *How it would be written:* Strike with Unaware at 25%, `directChance` 60%, `barelyChance` 0%.
- *What it would be for:* making Jab's extra Direct rate (1) count for more than damage, and giving Focus and Blind (37) a second job.

**48. Mood shift: set Vibe moving and wait for it.** Combat already has the action: `AwaitArrivalAction` uses up the turn by waiting on one of the user's own meters, and can set it moving first. The next turn comes when the meter reaches the target, or when the estimated time is used up (`Combat.md`, "Actions"). What is missing is only a way to write it in a `fight.json`: a choice key in place of `delayAfter`, say `"await": { "meter": "Vibe", "target": "1/2", "direction": "Up", "rate": "1/20" }`.
- *How it would be written:* **Calm** sets Vibe moving toward Focus at 1/20 a unit and takes the next turn when it reaches 1/2. **Stoke** does the same toward Rage. A move that also attacks puts its beats first, and the waiting is its recovery.
- *What it would be for:* the mood moves (44) needing a turn of setup that costs time in proportion to how far the mood has to go. A Vibe already near the target makes the shift quick, so where the hero's mood sits becomes part of planning.
- *What it also gives:* **Hold to charge.** With a rate of 0 it only waits, which works on any meter, so an enemy can wait for its Charge to reach 6 and then act. Only Vibe can be set moving, since it is the one meter that changes smoothly.

### Would need a bigger change to Combat

These are listed so they can be weighed, not as a plan to build them. Each says what is missing.

**49. Reactions: wait, then act right before a hit lands.** Nothing reacts to an event yet: every move is chosen on a turn and done on its own times. A reaction would be a turn spent watching.
- *The idea, Brace:* the user takes a turn to watch for a while (a window, say 20). If a hit aimed at it is going to land in that time, a short shield (Intangible, or Defense up, for 2) goes on just before it lands, and the user's recovery (`delayAfter`) starts from then. If nothing comes, the turn comes back when the window runs out.
- *Why timing is the skill:* the time between choosing Brace and the hit landing is time spent doing nothing. Brace late, close to the hit, and that time is short, so the shield pays for itself. Brace early and the shield still works, but the turn was mostly waiting. Since a windup is fixed when its move is chosen, when a hit will land is known once it is on its way, and "Coming up" already shows it.
- *Other reactions on the same frame:* **Parry** (instant damage to the attacker as the hit lands), **Sidestep** (Evasion up for 1, so the hit rolls against it), **Catch** (a heal on the user as the hit lands), and **Cover** (the shield on an ally instead).
- *What is missing:*
  - An action that watches for beats aimed at the user, on the timeline or in a forecast, and puts the reaction's own beat a set lead before the first one inside the window.
  - Rules for when the hit moves after Brace has seen it: Freeze holds it, Nullified empties it, its user is knocked out. The simplest is that the shield goes on at the time it was set for, whatever happens to the hit.
  - Which hits count: any beat aimed at the user that rolls to hit, or only damage.
  - The AI's side: scoring a Brace needs the forecast to say what it would have stopped.


- **Lifesteal:** healing by how much was actually dealt. Pound heals a fixed amount, since an effect can't read what another did.
- **Taunt or guard an ally:** making enemies target someone. Targeting is the commander's choice, with nothing in the fight to steer it.
- **Interrupt:** cancelling a windup already under way. Freeze holds one and Nullified empties one, but nothing cancels it.
- **Execute by missing health:** more damage the lower the target is. Power is fixed when the move is made.
- **A move with a setting:** one choice whose power or duration the picker sets. Each value has to be its own choice for now.

## Using this list

- **Build a Battle's party from different groups,** so each hero has a job: a damage dealer (2, 3), a setup or control hero (18 to 23), and a healer (28 to 30).
- **Give every enemy one thing that isn't damage** (16, 26, 27, 13), so its turns aren't all the same and the AI has a choice to make.
- **An Example usually wants one countdown (8)** and one or two moves that answer it, with one that looks right and doesn't.
- **A new shape should be added here** once a scenario uses it, with where.
