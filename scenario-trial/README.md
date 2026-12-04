# Trial scenarios

39 scenarios to try: 4 Examples and 35 Battles. They are kept out of `scenario/` so the menu doesn't list them. Play one by its folder:

```
dotnet run --project TestMachine -- scenario-trial/Battle/01-colossus
```

Add `--auto --seed N` to watch the AI play the heroes. Once one is liked, move its folder into `scenario/Example/` or `scenario/Battle/` (renumbering it) and add it to `scenario/Difficulty.md` and `Difficulty-players.md`.

They were made on 2026-12-03, on the engine where a Stagger holds the Guard at 0 until the hit that caused it ends. Each Battle was tuned under `initial` with `--auto` on seeds 1 to 10, and ends on every one of those seeds and on `--double` seeds 1 to 3. Each Example was proved with a winning line and its losing lines piped in, on both timelines. The comment at the top of each `fight.json` says what the fight is about (for an Example, how it is won).

Stars follow the Battles in `scenario/`: the AI won 8 or more of 10 is 2 stars, 6 or 7 is 3, 5 is 4, 4 or fewer is 5.

## Examples

| Folder | Name | Stars | What it teaches |
|---|---|---|---|
| `01-cut-and-run` | Cut and Run | 2 | Escape: getting away only works if you are free to move when it lands. |
| `02-slow-hands` | Slow Hands | 2 | Speed stretches windup and delay, but never an attack's own time. |
| `03-momentum` | Momentum | 2 | Requirements: a choice that needs a meter checks it, and takes nothing from it. |
| `04-stay-down` | Stay Down | 2 | Death: a bleed can kill what a knock out only puts down for a moment. |

## Battles: The Guard

| Folder | Name | Stars | AI won | What it is |
|---|---|---|---|---|
| `01-colossus` | Colossus | 2 | 8 of 10 | One giant behind a Guard too thick for any one hit to Stagger. |
| `02-phalanx` | Phalanx | 3 | 6 of 10 | Three Guarded spearmen who shield each other, and a standard-bearer who shields them all. |
| `03-grindstone` | Grindstone | 4 | 5 of 10 | A stone golem no single blow can Stagger, and attacks that wear on it slowly. |
| `04-wolfpack` | Wolfpack | 4 | 5 of 10 | Four quick wolves whose bites overlap to Break your Guards. Keep them up. |
| `05-stone-and-smoke` | Stone and Smoke | 3 | 7 of 10 | A thin-skinned Stone behind a thick Guard, and a Smoke with no Guard at all. |
| `06-rust` | Rust | 3 | 7 of 10 | Mites that Corrode your Guards, and a Crusher that Hardens its own. |
| `07-revenant` | Revenant | 5 | 4 of 10 | A thick-Guarded knight that Fades out of reach, and a Shade that chills at once. |

## Battles: Speed and timing

| Folder | Name | Stars | AI won | What it is |
|---|---|---|---|---|
| `08-quickstep` | Quickstep | 3 | 7 of 10 | A fast, slippery skirmisher that sets the pace for everyone, with two brutes behind it. |
| `09-long-fuse` | Long Fuse | 3 | 6 of 10 | Two chanters whose Dirge takes an age to wind up and then hits all of you at once. |
| `10-tempo-thief` | Tempo Thief | 3 | 6 of 10 | A thief that steals your speed with every touch, and hands it to its thralls. |
| `11-night-watch` | Night Watch | 4 | 5 of 10 | Four sleeping sentries who wake one after another. Get to each before it wakes. |
| `12-hold-fast` | Hold Fast | 5 | 4 of 10 | A monolith too strong to trade blows with, and three heroes who can each Bind it. |
| `13-mire` | Mire | 3 | 6 of 10 | A bog hag who drags your feet, and two gators that keep coming. Choose your attacks by your speed. |
| `14-powder-keg` | Powder Keg | 2 | 8 of 10 | A keg with a lit fuse, two sappers guarding it, and a deadline you can push back. |

## Battles: Life, death and healing

| Folder | Name | Stars | AI won | What it is |
|---|---|---|---|---|
| `15-the-pilgrim` | The Pilgrim | 3 | 6 of 10 | Brigands after a pilgrim who can't fight back and can die. Her death loses. |
| `16-the-abbess` | The Abbess | 4 | 5 of 10 | Two heavy knights and the healer who keeps them standing. |
| `17-blight` | Blight | 3 | 6 of 10 | Curses that shut out healing, and rot that needs healing. Heal when it can land. |
| `18-moonsisters` | Moonsisters | 5 | 4 of 10 | Two sisters who raise each other for free. Both have to be down at once. |
| `19-reapers-toll` | Reaper's Toll | 2 | 8 of 10 | A Reaper whose Harvest makes every hero bleed at once. One death loses. |
| `20-white-stag` | The White Stag | 5 | 4 of 10 | A hunt. Kill the Stag and the wolves scatter, but the Stag keeps mending. |
| `21-carrion` | Carrion | 3 | 6 of 10 | Ghouls that feed on the fallen. A hero knocked out can still be killed. |

## Battles: Resources and meters

| Folder | Name | Stars | AI won | What it is |
|---|---|---|---|---|
| `22-dry-well` | Dry Well | 4 | 5 of 10 | MP that only one hero makes, and two leeches that drink it. Keep the spells flowing. |
| `23-vigil` | Vigil | 2 | 8 of 10 | A doom clock that three enemies wind together. Stop it, or end them before it strikes. |
| `24-short-fuse` | Short Fuse | 3 | 7 of 10 | Every move shifts your mood, and a Goader keeps pushing you toward Rage. |
| `25-cave-in` | Cave-In | 3 | 6 of 10 | Trapped with a Colossus you aren't meant to beat. Dig your way out. |
| `26-lightning-rod` | Lightning Rod | 5 | 4 of 10 | A Guarded Dynamo that drinks lightning. Your best spell feeds it. |
| `27-gag-order` | Gag Order | 4 | 5 of 10 | Casters against casters, and both sides can Silence. Whoever keeps the other quiet wins. |
| `28-banishing` | Banishing | 5 | 3 of 10 | A Revenant too tough to kill by hand, and a rite that ends it. Keep the chanter going. |

## Battles: Odds, rolls and set pieces

| Folder | Name | Stars | AI won | What it is |
|---|---|---|---|---|
| `29-blur` | Blur | 3 | 6 of 10 | Three dancers too quick to hit cleanly. Close the gap before you swing. |
| `30-mirror` | Mirror | 3 | 7 of 10 | Two duelists against their exact doubles. Only your choices and the rolls differ. |
| `31-lone-blade` | Lone Blade | 2 | 8 of 10 | One swordswoman against six thugs. She is better than each of them, not all of them. |
| `32-behemoth` | Behemoth | 4 | 5 of 10 | Four heroes against one beast that sheds its skin twice, and gets worse each time. |
| `33-weak-spot` | Weak Spot | 5 | 4 of 10 | Two knights whose Guards shrug off almost everything. Almost. |
| `34-long-odds` | Long Odds | 4 | 5 of 10 | Two brutes whose Crushes could end you, if they land. Make sure they don't. |
| `35-gauntlet` | Gauntlet | 4 | 5 of 10 | A knight, a witch and a wisp, each a different problem. Kill the witch and it's over. |
