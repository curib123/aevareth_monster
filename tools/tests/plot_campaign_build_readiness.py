#!/usr/bin/env python3
"""Plot matched authored encounters by player build and starting readiness."""

import argparse
from collections import defaultdict
import csv
from pathlib import Path
from xml.etree import ElementTree

import matplotlib.pyplot as plt


WORLDS = {
    "verdant-reach": "Verdant\nReach",
    "clearpane-terraces": "Clearpane\nTerraces",
    "twinfold-confluence": "Twinfold\nConfluence",
    "eclipse-eternum": "Eclipse\nEternum",
}
ROLES = ("Offence", "Defence", "Critical", "Balanced", "Support", "Status", "Control", "Hybrid")
READINESS = {"100": "Full HP and charges", "75": "75% HP and charges"}
FIELDS = ("world", "level", "match", "role", "lead", "seed", "won", "turns", "uses",
          "survivors", "party_hp_pct", "support_actions", "readiness")


def read_trials(receipt):
    if receipt.suffix.lower() != ".xml":
        with receipt.open(newline="", encoding="utf-8") as stream:
            yield from (row for row in csv.DictReader(stream) if row["world"] != "world")
        return
    for case in ElementTree.parse(receipt).iter("test-case"):
        if not case.get("methodname", "").endswith("MeasureMatchedCampaignTrainingBuilds"):
            continue
        if case.get("result") != "Passed":
            raise ValueError(f"The measurement failed in {case.get('fullname')}.")
        rows = (line.removeprefix("TRAINING_BUILD,") for line in case.findtext("output", "").splitlines()
                if line.startswith("TRAINING_BUILD,"))
        yield from csv.DictReader(rows, fieldnames=FIELDS)


def read_counts(receipt):
    counts = defaultdict(lambda: [0, 0])
    matches = defaultdict(set)
    for row in read_trials(receipt):
        group = (row["readiness"], row["role"], row["world"])
        match = (row["match"], row["lead"], row["seed"])
        if match in matches[group] or row["won"] not in {"True", "False"}:
            raise ValueError(f"Invalid or repeated battle result {group} {match}.")
        matches[group].add(match)
        counts[group][0] += row["won"] == "True"
        counts[group][1] += 1
    expected = {(ready, role, world) for ready in READINESS for role in ROLES for world in WORLDS}
    if counts.keys() != expected:
        raise ValueError("The receipt must contain all four worlds, eight builds, and both readiness conditions.")
    for world in WORLDS:
        reference = matches["100", "Offence", world]
        if any(matches[ready, role, world] != reference for ready in READINESS for role in ROLES):
            raise ValueError(f"Different opponents, leads or seeds across conditions in {world}.")
        encounters = 2 if world == "verdant-reach" else 3
        if len(reference) != encounters * 2 * 3:
            raise ValueError(f"Incomplete measurement in {world}.")
    return counts


def plot(receipt, output):
    counts = read_counts(receipt)
    figure, axes = plt.subplots(1, 2, figsize=(11, 6.2), sharey=True)
    for axis, (ready, title) in zip(axes, READINESS.items()):
        results = [[counts[ready, role, world] for world in WORLDS] for role in ROLES]
        ratios = [[won / total for won, total in row] for row in results]
        display = axis.imshow(ratios, cmap="Blues", vmin=0, vmax=1, aspect="auto", interpolation="nearest")
        axis.set_xticks(range(len(WORLDS)), WORLDS.values(), fontsize=9)
        axis.set_yticks(range(len(ROLES)), ROLES, fontsize=10)
        axis.tick_params(axis="both", length=0, pad=8)
        axis.set_title(title, loc="left", fontsize=12, weight="bold", pad=11)
        for spine in axis.spines.values():
            spine.set_visible(False)
        for row_index, row in enumerate(results):
            for column_index, (won, total) in enumerate(row):
                axis.text(column_index, row_index, f"{won}/{total}", ha="center", va="center",
                          color="white" if won / total > 0.63 else "#152B41", fontsize=10, weight="bold")
    key = figure.add_axes([.91, .19, .017, .62])
    colorbar = figure.colorbar(display, cax=key, ticks=[0, .25, .5, .75, 1])
    colorbar.ax.set_yticklabels(["0%", "25%", "50%", "75%", "100%"])
    colorbar.outline.set_visible(False)
    figure.text(.12, .945, "Campaign training allocations against authored teams", fontsize=17, weight="bold")
    figure.text(.12, .894, "Same eligible moves across builds · 11 fights, two leads and three seeds per fight", fontsize=10)
    figure.text(.12, .045, "Each cell shows wins over attempts. The simulations used no items.", fontsize=9)
    figure.subplots_adjust(left=.12, right=.879, top=.81, bottom=.17, wspace=.14)
    output.parent.mkdir(parents=True, exist_ok=True)
    figure.savefig(output, dpi=160, bbox_inches="tight", metadata={"Source": receipt.name})
    plt.close(figure)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("receipt", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    plot(args.receipt, args.output)
