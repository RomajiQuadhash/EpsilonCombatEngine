"""Plays Battles many times with the AI on both sides, and counts how they end, to judge how hard they are.

One seed is one fight, not a Battle's balance. This plays a Battle on many seeds at once (with --auto, so the DEFAULT AI
plays the heroes) and adds up the endings, the way the counts in scenario/Difficulty.md were made.

Run it from the repository's root:

  python tools/run-battles.py scenario/Battle/08-siege
      Seeds 1 to 10 on the int timeline, under the Battle's own ruleset. This is what Difficulty.md's stars come from.

  python tools/run-battles.py scenario/Battle --seeds 1-50
      Every Battle in the folder, 50 seeds each.

  python tools/run-battles.py scenario/Battle/08-siege --seeds 1-200 --timeline both
      The int and the double timeline side by side. They should end about the same; a big gap means something in the
      fight lands on a tie that the two timelines break differently (see Siege's firstTurnDelay).

  python tools/run-battles.py scenario/Battle/08-siege --tuning initial,hard,guard-brittle
  python tools/run-battles.py scenario/Battle --tuning all --seeds 1
      Under named rulesets from tuning/ (a fusion such as guard-brittle+bleed-deep works too), or under every one.

  python tools/run-battles.py scenario/Battle/08-siege my-copy-of-siege --seeds 1-200
      A changed copy of a Battle (any folder holding fight.json, anywhere) next to the original, on the same seeds.
      This is how to try a change before making it: copy the folder, change the copy, and compare.

  python tools/run-battles.py scenario/Battle/08-siege --count ">> Bastion +Cataclysm" --first ">> Bastion +Cataclysm"
      Also counts the lines of the fight's log that match a pattern (a regular expression), over all the fights, and
      tallies the time each pattern first matched in each fight. Use it to find out why two versions differ: how
      often a move is used, or when it first comes. Look at one log first (--keep) to see what the lines say.

Other options:
  --jobs N        how many fights to play at once (the number of processors by default)
  --keep DIR      saves each fight's log in DIR, named scenario-ruleset-timeline-seed.txt, to read afterwards
  --list          also lists which seeds were won and which lost
  --no-build      skips building TestMachine first (it builds once, before the first fight, by default)
  --timeout S     gives up on a fight after S seconds (300 by default); it is counted as "Timeout"

What it prints, for each Battle, ruleset and timeline:
  wins out of fights, then each ending with how many times it came and the range of times it came at.
  "Victory" is a win; every other ending (DefeatedKO, Killed, Escape, NoEvents, Timeout) is not.
  A NoEvents or Timeout means a fight that didn't end properly: look at that seed with --keep.

How to read it: on 10 seeds a difference of 1 or 2 wins is nothing. On 200 seeds a difference of about 15 or more is
worth looking into. Use more seeds when two versions are close, and the same seeds for both.

Claude written, Romaji Approved
"""

import argparse
import glob
import os
import re
import subprocess
import sys
from collections import Counter, defaultdict
from concurrent.futures import ThreadPoolExecutor

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
EXE_DIR = os.path.join(ROOT, "TestMachine", "bin", "Debug", "net8.0")
# The last line of every fight that ends: "The fight ended at 233: Victory"
ENDED = re.compile(r"The fight ended at ([-0-9.]+): (\w+)")
# A line of the log that happens at a time starts with that time: "   60 >> Bastion    Cataclysm -> ..." or "85.33 >> ..."
TIMED_LINE = re.compile(r"^ *([0-9]+(?:\.[0-9]+)?) ")


def parse_seeds(text):
    """Seeds as "1-10", "5", or a list of either joined with commas ("1-5,9,20-25")."""
    seeds = []
    for part in text.split(","):
        if "-" in part:
            first, last = part.split("-")
            seeds.extend(range(int(first), int(last) + 1))
        else:
            seeds.append(int(part))
    return seeds


def find_scenarios(paths):
    """Each path is a scenario folder (holding fight.json), or a folder of them, such as scenario/Battle."""
    found = []
    for path in paths:
        if os.path.isfile(os.path.join(path, "fight.json")):
            found.append(path)
            continue
        inside = sorted(os.path.dirname(f) for f in glob.glob(os.path.join(path, "*", "fight.json")))
        if not inside:
            sys.exit(f"No fight.json in {path}, or in any folder inside it")
        found.extend(inside)
    return found


def scenario_name(path):
    """The name: line of about.txt, or the folder's name if there isn't one."""
    about = os.path.join(path, "about.txt")
    if os.path.isfile(about):
        with open(about, encoding="utf-8") as f:
            for line in f:
                if line.startswith("name:"):
                    return line[len("name:"):].strip()
                if not line.strip():
                    break
    return os.path.basename(os.path.normpath(path))


def find_exe():
    for name in ("TestMachine.exe", "TestMachine"):
        path = os.path.join(EXE_DIR, name)
        if os.path.isfile(path):
            return path
    sys.exit(f"TestMachine isn't built: nothing in {EXE_DIR}. Run without --no-build.")


def play(exe, scenario, ruleset, timeline, seed, timeout):
    """Plays one fight and gives back its whole log, and how and when it ended."""
    command = [exe, os.path.abspath(scenario), "--auto", "--seed", str(seed)]
    if ruleset is not None:
        command += ["--tuning", ruleset]
    if timeline == "double":
        command.append("--double")
    try:
        result = subprocess.run(command, cwd=ROOT, capture_output=True, text=True, encoding="utf-8",
                                errors="replace", timeout=timeout, stdin=subprocess.DEVNULL)
        log = result.stdout + result.stderr
    except subprocess.TimeoutExpired:
        return "", "Timeout", None
    match = None
    for match in ENDED.finditer(log):
        pass
    if match is None:
        # Refused files and crashes end here: show the first lines, since every fight of that Battle will do the same
        return log, "Error: " + " | ".join(log.strip().splitlines()[:3]), None
    return log, match.group(2), float(match.group(1))


def time_range(times):
    if not times:
        return ""
    low, high = min(times), max(times)
    show = lambda t: f"{t:g}"
    return f" at {show(low)}" if low == high else f" at {show(low)} to {show(high)}"


def main():
    parser = argparse.ArgumentParser(description="Plays Battles with --auto on many seeds and counts how they end. "
                                                 "See the top of this file for examples.")
    parser.add_argument("paths", nargs="+", help="scenario folders, or folders of them (scenario/Battle)")
    parser.add_argument("--seeds", default="1-10", help='"1-10" (the default), "5", or "1-5,9"')
    parser.add_argument("--timeline", choices=["int", "double", "both"], default="double")
    parser.add_argument("--tuning", help='rulesets joined with commas, or "all" for every file in tuning/. '
                                         "Left out, each Battle plays under its own")
    parser.add_argument("--count", action="append", default=[], metavar="PATTERN",
                        help="counts the log lines matching PATTERN over all fights; can be given more than once")
    parser.add_argument("--first", action="append", default=[], metavar="PATTERN",
                        help="tallies the time PATTERN first matched in each fight; can be given more than once")
    parser.add_argument("--jobs", type=int, default=os.cpu_count() or 4)
    parser.add_argument("--keep", metavar="DIR", help="saves every fight's log in DIR")
    parser.add_argument("--list", action="store_true", help="lists the seeds won and lost")
    parser.add_argument("--no-build", action="store_true")
    parser.add_argument("--timeout", type=float, default=300)
    args = parser.parse_args()

    scenarios = find_scenarios(args.paths)
    seeds = parse_seeds(args.seeds)
    timelines = ["int", "double"] if args.timeline == "both" else [args.timeline]
    if args.tuning is None:
        rulesets = [None]
    elif args.tuning == "all":
        rulesets = sorted(os.path.splitext(os.path.basename(f))[0] for f in glob.glob(os.path.join(ROOT, "tuning", "*.json")))
    else:
        rulesets = args.tuning.split(",")
    count_patterns = [re.compile(p) for p in args.count]
    first_patterns = [re.compile(p) for p in args.first]

    if not args.no_build:
        print("Building TestMachine...", flush=True)
        built = subprocess.run(["dotnet", "build", os.path.join(ROOT, "TestMachine"), "-v", "q", "-nologo"],
                               capture_output=True, text=True)
        if built.returncode != 0:
            sys.exit(built.stdout + built.stderr)
    exe = find_exe()
    if args.keep:
        os.makedirs(args.keep, exist_ok=True)

    groups = [(s, r, t) for s in scenarios for r in rulesets for t in timelines]
    fights = [(g, seed) for g in groups for seed in seeds]
    print(f"Playing {len(fights)} fights, {args.jobs} at a time...", flush=True)

    # What each group of fights added up to
    endings = defaultdict(lambda: defaultdict(list))   # group -> ending -> times
    by_seed = defaultdict(lambda: defaultdict(list))   # group -> ending -> seeds
    counts = defaultdict(Counter)                      # group -> pattern -> lines
    firsts = defaultdict(lambda: defaultdict(Counter)) # group -> pattern -> first time -> fights

    def one(fight):
        (scenario, ruleset, timeline), seed = fight
        return fight, play(exe, scenario, ruleset, timeline, seed, args.timeout)

    done = 0
    with ThreadPoolExecutor(max_workers=args.jobs) as pool:
        for ((scenario, ruleset, timeline), seed), (log, ending, time) in pool.map(one, fights):
            group = (scenario, ruleset, timeline)
            endings[group][ending].append(time)
            by_seed[group][ending].append(seed)
            lines = log.splitlines()
            for pattern in count_patterns:
                counts[group][pattern.pattern] += sum(1 for line in lines if pattern.search(line))
            for pattern in first_patterns:
                first = next((line for line in lines if pattern.search(line)), None)
                stamp = TIMED_LINE.match(first) if first else None
                firsts[group][pattern.pattern][stamp.group(1) if stamp else "never"] += 1
            if args.keep:
                name = f"{os.path.basename(os.path.normpath(scenario))}-{ruleset or 'own'}-{timeline}-{seed}.txt"
                with open(os.path.join(args.keep, name), "w", encoding="utf-8") as f:
                    f.write(log)
            done += 1
            if done % 50 == 0:
                print(f"  {done} of {len(fights)}", flush=True)

    print()
    last_scenario = None
    for group in groups:
        scenario, ruleset, timeline = group
        if scenario != last_scenario:
            print(f"== {scenario_name(scenario)}  ({os.path.normpath(scenario)})")
            last_scenario = scenario
        wins = len(endings[group].get("Victory", []))
        label = f"{ruleset or 'own rules'}, {timeline}"
        print(f"  {label:<36} won {wins} of {len(seeds)}")
        for ending, times in sorted(endings[group].items(), key=lambda e: -len(e[1])):
            print(f"      {ending:<12} {len(times):>4}{time_range([t for t in times if t is not None])}")
            if args.list:
                print(f"          seeds: {' '.join(str(s) for s in sorted(by_seed[group][ending]))}")
        for pattern, n in counts[group].items():
            print(f"      lines matching {pattern!r}: {n}")
        for pattern, tally in firsts[group].items():
            common = ", ".join(f"{t} ({n})" for t, n in tally.most_common(6))
            print(f"      first {pattern!r} at: {common}")
    print()


if __name__ == "__main__":
    main()
