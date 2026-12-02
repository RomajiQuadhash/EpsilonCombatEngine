"""Bakes a time scale into the numbers: every length of time is multiplied by K, so the time unit gets K times smaller.

Try a scale first with TestMachine's --time-scale K (or "timeScale" in TestMachine.defaults.json), which only changes how
times are shown, on a floating point timeline. Once a size is liked (how long should a normal attack's damage phase be?),
this makes it real, so that a fight on a floating point timeline plays out exactly as it was shown:

  python tools/rescale-time.py 10            shows what would change, and changes nothing
  python tools/rescale-time.py 10 --write    changes the files
  python tools/rescale-time.py 3/2 --root ../some-copy

K is a whole number, a decimal or a fraction (3/2), more than 0. What it changes:

- CoreMetrics/TuningValues.cs: the initial value of each number in TuningValues.TimeNames, and GuardScale.
  A Guard's chip comes from how fast damage comes (power over duration), so with every duration K times longer
  GuardScale has to be K times bigger for a chip to stay the same.
- tuning/*.json: the same numbers, wherever a ruleset sets them.
- Every fight.json under scenario/, and TestMachine/fight.json: windup, ownTime, delayAfter, missAnimationTime,
  a beat's offset, an effect's duration, a meter's every, and a combatant's firstTurnDelay.
- TestMachine.defaults.json: timeScale is divided by K, so times are still shown the same after baking.

What it doesn't change, which a person has to look over: text that quotes a time (the tutorials in about.txt,
How to play.txt, the docs, comments such as "from 10" in the rulesets and TuningValues.cs), and tests that write
times in. It writes a number back whole if it comes out whole, and as a fraction in a string ("15/2") if not.
A whole-number timeline rounds a time that isn't whole down (the spillover leach time up), so it lists those.

It works on the text, a line at a time, so comments, order and layout stay as they are.
A line that starts with // is a comment and is left alone.

Claude written, Romaji approved
"""

import argparse
import glob
import os
import re
import sys
from fractions import Fraction

# A JSON key and its value: a number, or a string (a fraction such as "7/10", or a decimal)
JSON_VALUE = r'("{key}"\s*:\s*)(-?\d+(?:\.\d+)?|"[^"]*")'
# Times in a fight's config, by key. Every one of these is a length of time wherever it appears in a fight.json
FIGHT_TIME_KEYS = ["windup", "ownTime", "delayAfter", "missAnimationTime", "offset", "duration", "every", "firstTurnDelay"]


def parse_scale(text):
    try:
        scale = Fraction(text)
    except (ValueError, ZeroDivisionError):
        sys.exit(f"{text} isn't a number or a fraction")
    if scale <= 0:
        sys.exit("The scale has to be more than 0")
    return scale


def written(value):
    """A number as a config would have it: whole and bare, or else a fraction in a string."""
    if value.denominator == 1:
        return str(value.numerator)
    return f'"{value.numerator}/{value.denominator}"'


def read_number(text):
    return Fraction(text.strip('"'))


class Changes:
    def __init__(self, write):
        self.write = write
        self.count = 0
        self.not_whole = []

    def note(self, path, line_number, key, old, new, is_time):
        self.count += 1
        print(f"  {path}:{line_number}  {key}  {old} -> {new}")
        if is_time and new.denominator != 1:
            self.not_whole.append(f"{path}:{line_number} {key} = {new}")

    def save(self, path, original, lines):
        text = "".join(lines)
        if text != original and self.write:
            # newline="" keeps the file's own line endings, which are already in the lines
            with open(path, "w", encoding="utf-8", newline="") as file:
                file.write(text)


def read_lines(path):
    with open(path, encoding="utf-8", newline="") as file:
        original = file.read()
    return original, original.splitlines(keepends=True)


def scale_json(path, keys, scale, changes, root, divide=False):
    """Multiplies (or divides) the value of each key in keys, wherever it is set, in a JSON file with comments."""
    original, lines = read_lines(path)
    shown = os.path.relpath(path, root)
    for i, line in enumerate(lines):
        if line.lstrip().startswith("//"):
            continue
        for key in keys:
            def replace(match):
                old = read_number(match.group(2))
                new = old / scale if divide else old * scale
                changes.note(shown, i + 1, key, old, new, not divide and key != "guardScale")
                return match.group(1) + written(new)
            line = re.sub(JSON_VALUE.format(key=re.escape(key)), replace, line)
        lines[i] = line
    changes.save(path, original, lines)


def tuning_names(path):
    """The names in TuningValues.TimeNames, read from the file so a new one is picked up without changing this."""
    with open(path, encoding="utf-8") as file:
        text = file.read()
    match = re.search(r"TimeNames\s*\{[^}]*\}\s*=\s*\[([^\]]*)\]", text)
    if match is None:
        sys.exit(f"Couldn't find TimeNames in {path}")
    return re.findall(r"nameof\((\w+)\)", match.group(1))


def scale_tuning_values(path, names, scale, changes, root):
    """Multiplies the initial value of each named number in TuningValues.cs, written there as new(numerator, denominator)."""
    original, lines = read_lines(path)
    shown = os.path.relpath(path, root)
    pattern = r"(public Rational<long> (\w+) \{ get; init; \} = new\()(-?\d+), (\d+)(\);)"
    for i, line in enumerate(lines):
        def replace(match):
            if match.group(2) not in names:
                return match.group(0)
            old = Fraction(int(match.group(3)), int(match.group(4)))
            new = old * scale
            changes.note(shown, i + 1, match.group(2), old, new, match.group(2) != "GuardScale")
            return f"{match.group(1)}{new.numerator}, {new.denominator}{match.group(5)}"
        lines[i] = re.sub(pattern, replace, line)
    changes.save(path, original, lines)


def small_first(name):
    return name[0].lower() + name[1:]


def main():
    parser = argparse.ArgumentParser(description="Bakes a time scale into the engine's initial numbers, the rulesets and the scenarios.")
    parser.add_argument("scale", help="what every length of time is multiplied by: a whole number, a decimal or a fraction (3/2)")
    parser.add_argument("--write", action="store_true", help="change the files. Without it, only shows what would change")
    parser.add_argument("--root", default=os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."), help="the repository (the folder above tools/ if left out)")
    args = parser.parse_args()
    scale = parse_scale(args.scale)
    root = os.path.abspath(args.root)
    changes = Changes(args.write)

    tuning_values = os.path.join(root, "CoreMetrics", "TuningValues.cs")
    names = tuning_names(tuning_values) + ["GuardScale"]
    print(f"Times x{scale}, and GuardScale x{scale} so a chip stays the same{'' if args.write else ' (only showing: --write to change the files)'}")
    scale_tuning_values(tuning_values, names, scale, changes, root)
    for path in sorted(glob.glob(os.path.join(root, "tuning", "*.json"))):
        scale_json(path, [small_first(name) for name in names], scale, changes, root)
    fights = sorted(glob.glob(os.path.join(root, "scenario", "**", "fight.json"), recursive=True))
    fights.append(os.path.join(root, "TestMachine", "fight.json"))
    for path in fights:
        if os.path.exists(path):
            scale_json(path, FIGHT_TIME_KEYS, scale, changes, root)
    defaults = os.path.join(root, "TestMachine.defaults.json")
    if os.path.exists(defaults):
        scale_json(defaults, ["timeScale"], scale, changes, root, divide=True)

    print(f"{changes.count} numbers {'changed' if args.write else 'would change'}.")
    if changes.not_whole:
        print("These times aren't whole numbers, so a whole-number timeline rounds each down (spilloverLeachTime up):")
        for line in changes.not_whole:
            print(f"  {line}")
    print("Not changed, to look over by hand: times quoted in text (about.txt tutorials, How to play.txt, the docs,")
    print("comments in the rulesets and TuningValues.cs) and tests that write times in.")


if __name__ == "__main__":
    main()
