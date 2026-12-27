# How hard each scenario is

The menu shows each scenario's difficulty as stars from 1 to 5, from the `difficulty:` line in its `about.txt`. This says why each is rated as it is, ranks them, and notes what would make each harder or easier.

`Difficulty-players.md` is the same ranking for players, to post where they read it: stars as emoji, and nothing that says how an Example is won. A change to a rating here goes there too.

- **Examples** are rated by how much thinking their one winning line takes: how many moves it is, whether a wrong move looks right, and how exact the timing has to be. Each has a clean solution, so none is hard once it is seen.
- **Battles** are rated mostly by how often the AI wins them when it plays the heroes (`--auto`, seeds 1 to 10, initial rules), with fewer wins meaning harder, and then by how much planning they ask for. The AI is a fair but not a strong player: it doesn't value statuses or Haste well, so a person who plans can do better than its numbers, and the order is a better guide than the counts.

**Every rating is under the initial rules.** A ruleset changes the numbers the ratings rest on, so under another one a scenario can be harder or easier than its stars say, and an Example can lose its winning line. That includes `current`, which a Battle that names no ruleset is played under by default (`rules` in `TestMachine.defaults.json`). The end of this file shows which rulesets change the Battles' endings.

The notes on making each harder or easier are worked out from the scenario's numbers, and haven't been played. Before using one on an Example, check it still has one winning line and a losing one, by piping in the picks as `CLAUDE.md` describes. The counts can be made again with `python tools/run-battles.py` (seeds 1 to 10, int, by default). The Swarm's imp health counts, Siege under `hard` and the rulesets' results at the end are from runs. Every run here is on the engine where a Stagger holds the Guard at 0 until the hit that caused it ends; the counts from before that are gone.

## Ranking

| Rank (category) | Scenario | Stars | Why |
|---|---|---|---|
| 1 | Quick Draw | 1 | Two choices, and the predictions point the way |
| 1 | Shell Game | 1 | Two choices, and the damage numbers point the way |
| 1 | Hex | 1 | Few moves, and the plans that lose look like losing |
| 4 | Pincer | 2 | One decision, but it has to be read from the timing |
| 4 | Lingering Venom | 2 | The order of two moves, and the obvious order is wrong |
| 4 | Sharp Eye | 2 | One decision, and it asks you to trust a roll |
| 4 | Hush | 2 | One status to time, with more than one turn that works |
| 4 | Defang | 2 | Two statuses that both look right, and the text says which isn't |
| 4 | Discharge | 2 | One move that matters, early; the rest is simple |
| 4 | Bleeding Out | 2 | One save to make in time, with room to be a turn slow |
| 4 | Head Start | 2 | Two moves that look alike, and only one is enough |
| 4 | Shellbacks | 2 | Battle. AI won ~~9 of 10~~ 94 of 100|
| 4 | Phantoms | 2 | Battle. AI won ~~8 of 10~~ 85 of 100|
| 14 | Crack the Shell | 3 | Order matters, and an order that looks right isn't |
| 14 | Out of Step | 3 | One status to place, less obvious than it sounds |
| 14 | Blindside | 3 | A status to time, and the obvious timing is wrong |
| 14 | Second Wind | 3 | A revive and an overlap to line up, in the right order |
| 14 | The Warden | 3 | Battle. AI won ~~7 of 10~~ 75 of 100, in long fights (239 to 347) |
| 14 | Coven | 3 | Battle. AI won ~~5 of 10~~ 69 of 100, and it spends MP poorly |
| 14 | Clockwork | 3 | Battle. AI won ~~6 of 10~~ 65 of 100, and lost the fights where the automatons Wound most |
| 21 | Drag Your Feet | 4 | The move that looks right does nothing |
| 21 | Phase Out | 4 | Exactly one turn works |
| 21 | We Have to Kill Them | 4 | Battle. AI won ~~6 of 10~~ 56 of 100, but only by finding the Rend window, and losses ran to 400 to 636 |
| 21 | Red Harvest | 4 | Battle. AI won ~~6 of 10~~ 54 of 100; its losses were all early deaths (63 to 78) |
| 25 | Twin Ogres | 5 | Battle. AI won ~~4 of 10~~ 46 of 100 |
| 25 | Siege | 5 | Battle. AI won ~~4 of 10~~ 44 of 100; its wins were long (233 to 495) |
| 25 | Swarm | 5 | Battle. AI won ~~4 of 10~~ 67 of 100, and the imps' health is a knife edge |

(Note that comments are from Claude running with earlier rules, on an int timeline instead of a double. Losses and success times are less distinct)
## Examples

*These notes give the answers away. The ranking above doesn't.*

**Quick Draw.** Harder: give the Bandit 90 health, so it takes three Quick Shots (landing 32, 36 and 40), and bring the Haymaker to 41 (windup 13). Easier: it is as easy as it gets; a longer Haymaker windup only lets Heavy Blow win too, which loses the lesson.

**Shell Game.** Harder: a third choice that looks good, such as an instant attack that is strong but lands after the Crush. Easier: as it is.

**Pincer.** Harder: make the Pin's damage window shorter (duration 6), so the Jab has a narrow slot, or give Bo a third choice that starts inside the window but is too weak to finish. Easier: lengthen the Pin so the Haymaker also starts inside it (and so also wins).

**Lingering Venom.** Harder: shorten the Venom (duration 16) so the Cleave has to come on the very next turn. Easier: bring the Ruin later (windup 30), which lets Cleave, Venom, Cleave win too.

**Crack the Shell.** Harder: shorten Expose (duration 20), so it has to be followed at once. Easier: let Strike's damage run longer, so Strike, Expose, Strike also Breaks the Guard.

**Sharp Eye.** Harder: a third choice for Lia that buffs Attack instead (more damage, still a Normal hit, still short). Easier: as it is. Changing the seed changes the lesson: seeds 2, 5, 7, 15, 20, 28 and 29 all give a Normal hit at 100% and a Direct one at 150%.

**Out of Step.** Harder: make Freeze shorter (duration 10), so it only works on Mog, whose Club is later. Easier: as it is.

**Drag Your Feet.** Harder: have Mog decide at 33 instead of 36, so Hobble has to be the very first move. Easier: have Mog decide later (40), which gives two turns to find the answer.

**Blindside.** Harder: shorten Daze (duration 12), so it has to be the first move. Easier: give the Shade more time before its first turn (45).

**Hush.** Harder: give the Witch MP faster (every 8), so Hush has to come by the second turn. Easier: slower MP (every 12).

**Defang.** Harder: shorten Defang (duration 22), so it has to be used at once and still covers the Crush only just. Easier: drop Hush, the decoy.

**Phase Out.** Harder: shorten Phase (duration 4). Easier: make Phase longer (10), so the second turn works as well as the third.

**Hex.** Harder: make the Troll heal faster or Pound harder, so Hex has to come first. Easier: as it is.

**Second Wind.** Harder: bring the Golem's second Smash to 58. Easier: give the revived Ana a quicker first turn, which means the Standard Delay ruleset (`speed-quick-recovery`), or move the Smash later.

**Discharge.** Harder: Charge every 6, so the Drain has to come at once and a second Drain is needed. Easier: as it is.

**Bleeding Out.** Harder: a bigger bleed (power 150), so only Mending on the first turn saves Kai. Easier: a smaller bleed, though too small and Kai survives without help.

**Head Start.** Harder: have the Wolf decide at 16 (firstTurnDelay 16), so Hobble has to be the very first move and Quicken then Hobble is too late. Easier: as it is. Hobble needs a Ratio of -3, not -1: at half speed the Wolf is only level with Kit, which is no better than Quicken.

## Battles

**Red Harvest.** Harder: more health on the Butcher, or give the Reaver and Ripper higher Precision so the bleeds land more. The AI's losses come from early bleeds on Uma, the healer, so `bleed-shallow` makes it much harder and `bleed-deep` much easier.

**Shellbacks.** Harder: thicker Guards on the beetles (from 18) or `guard-sturdy`, `guard-iron` or `guard-heal-quick`, which make a Stagger harder to set up. Easier: `guard-brittle`, or fewer beetles.

**The Warden.** Harder: a lower Progression threshold for Doomsday, or a faster Hound. Easier: less health on the Warden (from 340), or a Medic that heals less. It is long rather than close: shortening it doesn't need to make it easier.

**Phantoms.** Harder: longer Fades, or Wither (Nullify) without an MP cost so Hush can't answer it. Easier: shorter Fades, which open the gaps the heroes need.

**Clockwork.** Harder: more Speed per Piston ("1/5"), or a shorter Hobble. Easier: less health on the automatons (from 260), or a longer Hobble. The AI's losses were the fights where the automatons Wound most (4 to 21 times, against 2 to 4 in its wins), so a person who Hobbles or races early does better.

**Coven.** Harder: more MP for the Witch, or less for the heroes. Easier: more starting MP for Lio, which is what the trade-off is about. The AI often Silences the Bruiser, who has nothing that costs MP, so a person who Silences the Witch does better than it does.

**Twin Ogres.** Harder: bring the Ogres to the same start (firstTurnDelay 30 for both), so they land together from the first Club. Easier: start them further apart, or give Freeze or Daze a longer duration. `speed-matters-more` makes Hobble stronger and so the fight easier.

**Siege.** Harder: Charge faster (every 8, from every 10), or a thicker Guard. Easier: cheaper Sap, or `guard-brittle` and `guard-heal-slow`, which make the Bastion's Guard of 30 breakable. Under the `hard` ruleset the AI won 2 of the 5 seeds it was tried on. The Bastion's first turn is at 25, not 24: at 24 its second turn and its sixth Charge fell together at 60, and which came first decided whether Cataclysm fired at 60 or a turn later. The int and double timelines broke that tie in opposite ways, so the fight was much harder on int (99 wins of 200 against 142). At 25 both play alike (88 and 82).

**We Have to Kill Them.** Harder: quicker Raise Kin, or Rend's bleed shorter. Easier: a longer Rend, or `bleed-shallow`, under which a bleed kills sooner. `speed-slow-recovery` slows the cultists' raises.

**Swarm.** The imps' health is a knife edge: at 36 the AI won 6 of 8, at 38 (as it is) 4 in 10, at 40 4 of 8. Easier: 36. Harder: 40, or more Evasion on the imps (from 14), or `accuracy-sharp-edge`, which makes Evasion count for more.

## The rulesets against the Battles

Every ruleset in `tuning/` was run against every Battle with `--auto --seed 1`. All 360 fights ended. One seed is one fight, so this shows which rulesets change a fight at all, not how much. On seed 1, under the default rules, the AI wins Shellbacks, Coven, Twin Ogres, Phantoms, Clockwork and Siege, and loses the other four. Siege was rerun on its own after its Bastion's first turn moved from 24 to 25.

- **`speed-quick-start` turns all four losses into wins, and Twin Ogres into a loss.** Battles stagger their enemies with `firstTurnDelay`, which a ruleset doesn't change, while the heroes use the default first turn. Cutting it from 30 to 10 lets the heroes act long before any enemy. `speed-slow-start` does the reverse: it turns five of the six wins (all but Phantoms) into losses. A Battle meant to be played under either should give the heroes a `firstTurnDelay` too.
- **The hit-quality rulesets (`hits-*`) and the mixes change the most endings,** since every roll's size changes. `hits-flat-crits` changes six of the ten.
- **We Have to Kill Them is the closest fight on this seed:** eleven rulesets turn it into a win, from `hard` and `leach-off` to most of the `hits-*` and mixes.
- **Sturdier Guards (`guard-sturdy`, `guard-iron`, `mix-turtle`) turn Shellbacks into a loss,** since its beetles have Guards of 18 and the heroes have to Break them.
- **Slower Guard healing (`guard-heal-slow`, `guard-heal-very-slow`) changes only Clockwork, into a loss** (and so does `mix-brawl`, which heals slowly too). The automatons have no Guard, so slower healing only keeps the heroes' Guards low.
- **`speed-matters-less` turns Clockwork and Twin Ogres into losses.** With delays stretched to at most 3/2, Clockwork's slow start counts for much less, and that start is the heroes' window.
- **The accuracy rulesets change one ending:** `accuracy-gentle` turns Swarm into a win. Precision and Evasion are close to even in most Battles, so the floor, the edge and the shape of the curve rarely come into play. They need a scenario with a real Precision or Evasion gap.
