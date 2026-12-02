"""Plot the 24 campaign rows emitted by the native ObjectiveCurveTests."""

import argparse
import csv
from pathlib import Path
import xml.etree.ElementTree as ET

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt


def read_rows(results):
    root = ET.parse(results).getroot()
    case = next(case for case in root.iter("test-case")
                if case.get("name") == "EveryObjectiveSiteIsASavedPointBeforeItsGuardianAndTheLegsStayWalkable")
    if case.get("result") != "Passed":
        raise ValueError("Course pacing requires a passing saved-scene test")
    tag = "COURSE_PACING "
    rows = list(csv.DictReader(line.removeprefix(tag) for output in case.iter("output")
                               for line in (output.text or "").splitlines() if line.startswith(tag)))
    if [int(row["chapter"]) for row in rows] != list(range(1, 25)):
        raise ValueError("Expected one saved-scene row for each of the 24 chapters")
    return rows


def plot(rows, output):
    fig, panels = plt.subplots(4, 2, figsize=(12, 10), sharex=True, layout="constrained")
    chapter = [int(row["chapter"]) for row in rows]

    def data(key):
        return [float(row[key]) for row in rows]

    def line(axis, values, label, target=False, color="#12567a"):
        axis.plot(chapter, values, "--" if target else "o-", color=color,
                  linewidth=1.6, markersize=3, label=label)

    def panel(axis, title, unit):
        axis.set_title(title, loc="left", fontsize=10, fontweight="bold")
        axis.set_ylabel(unit, fontsize=9)
        axis.grid(axis="y", alpha=.25)
        axis.set_xlim(1, 24)
        axis.set_xticks([1, 4, 8, 12, 16, 20, 24])
        axis.set_ylim(bottom=0)
        axis.legend(loc="best", fontsize=8, frameon=False)

    width, density, wild, trainers, treasure, walk, legs, steps = panels.flat
    line(width, data("width"), "Saved playable width")
    panel(width, "3 · Playable width", "Course units")
    for suffix, name in [("", "Saved density"), ("_target", "Curve at saved width")]:
        values = [100 * sum(float(row[kind + suffix]) for kind in ("wild", "trainer", "treasure")) /
                  float(row["width"]) for row in rows]
        line(density, values, name, target=bool(suffix))
    panel(density, "3 · Course content density", "Sites per 100 units")

    for axis, key, title in [(wild, "wild", "Wild encounters"), (trainers, "trainer", "Trainers"),
                             (treasure, "treasure", "Treasure")]:
        line(axis, data(key), "Saved sites")
        line(axis, data(key + "_target"), "Population curve", target=True)
        panel(axis, "4 · " + title, "Sites")

    speeds = data("walk_speed")
    line(walk, [distance / speed for distance, speed in zip(data("route_units"), speeds)], "Main route at walk speed")
    if "optional_near_units" in rows[0]:
        for key, name, color in (("optional_near_units", "Nearest optional site from arrival", "#956214"),
                                 ("optional_far_units", "Farthest pre-Guardian optional site", "#197c72")):
            line(walk, [distance / speed for distance, speed in zip(data(key), speeds)], name, color=color)
    panel(walk, "12 · Horizontal walking estimates", "Seconds")
    line(legs, data("max_leg_units"), "Longest leg")
    line(legs, data("last_leg_units"), "Last leg to Guardian", color="#9b5412")
    line(legs, data("leg_budget_units"), "Planned leg budget", target=True, color="#535763")
    panel(legs, "12 · Walks between required sites", "Course units")

    line(steps, data("steps"), "Saved objective steps")
    line(steps, data("steps_target"), "Objective curve", target=True, color="#535763")
    line(steps, data("guide_steps"), "Guide steps", color="#9b5412")
    panel(steps, "14 · Objective load and guidance", "Steps")
    for axis in panels[-1]:
        axis.set_xlabel("Atlas campaign chapter")
    fig.suptitle("Aevareth campaign course pacing", fontsize=16, fontweight="bold")
    fig.savefig(output, dpi=150)
    plt.close(fig)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("results", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    plot(read_rows(args.results), args.output)


if __name__ == "__main__":
    main()
