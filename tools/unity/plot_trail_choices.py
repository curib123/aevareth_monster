#!/usr/bin/env python3
"""Plot saved cache and hunt walking differences from an EditMode receipt."""

import argparse
import csv
from pathlib import Path
from xml.etree import ElementTree

import matplotlib.pyplot as plt


def read_routes(receipt):
    choices, speeds = {}, {}
    for output in ElementTree.parse(receipt).iter("output"):
        for line in (output.text or "").splitlines():
            if line.startswith("COURSE_PACING "):
                chapter, world, _, speed, *_ = next(csv.reader([line.removeprefix("COURSE_PACING ")]))
                if chapter.isdigit():
                    speeds[world] = float(speed)
            elif line.startswith("TRAIL_CHOICE "):
                chapter, world, _objective, hunt, cache = next(csv.reader([line.removeprefix("TRAIL_CHOICE ")]))
                if world in choices:
                    raise ValueError(f"Repeated Main choice in {world}.")
                choices[world] = int(chapter), float(hunt), float(cache)
    if len(choices) != 19 or any(speeds.get(world, 0) <= 0 for world in choices):
        raise ValueError("The receipt must contain all 19 measured choices and their walking speeds.")
    return sorted((chapter, world, (cache - hunt) / speeds[world])
                  for world, (chapter, hunt, cache) in choices.items())


def plot(receipt, output):
    routes = read_routes(receipt)
    positions = list(range(len(routes)))
    difference = [seconds for _, _, seconds in routes]
    colors = ["#126765" if seconds < 0 else "#A65A21" for seconds in difference]
    figure, axis = plt.subplots(figsize=(9.2, 7.5))
    axis.barh(positions, difference, color=colors, height=.61)
    axis.set_yticks(positions, [world.replace("-", " ").title() for _, world, _ in routes], fontsize=9)
    axis.invert_yaxis()
    axis.set_xlabel("Difference in estimated walking time, seconds", labelpad=10)
    axis.axvline(0, color="#244255", linewidth=.8)
    axis.set_xlim(min(difference) - 9, max(difference) + 11)
    axis.tick_params(axis="both", length=0, pad=7)
    axis.xaxis.grid(alpha=.18)
    axis.set_axisbelow(True)
    for spine in axis.spines.values():
        spine.set_visible(False)
    for y, seconds in zip(positions, difference):
        axis.text(seconds + (1.3 if seconds >= 0 else -1.3), y,
                  f"{seconds:+.1f}" if seconds else "0", fontsize=8.5, va="center",
                  ha="left" if seconds >= 0 else "right", color="#233944")
    figure.text(.07, .95, "Walking time for the alternate trail caches", fontsize=16, weight="bold")
    figure.text(.07, .914, "Each route includes the approach and the walk to the next Main objective.", fontsize=9.5)
    figure.text(.07, .036, "Negative values mean a shorter cache walk. Battle time, jumps and dialogue are excluded.", fontsize=9)
    figure.subplots_adjust(left=.27, right=.96, top=.88, bottom=.13)
    output.parent.mkdir(parents=True, exist_ok=True)
    figure.savefig(output, dpi=160, bbox_inches="tight", metadata={"Source": receipt.name})
    plt.close(figure)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("receipt", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    plot(args.receipt, args.output)
