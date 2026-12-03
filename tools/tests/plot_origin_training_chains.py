#!/usr/bin/env python3
"""Plot consecutive Origin Champion gates from a native CampaignBalanceTests receipt."""

import argparse
from pathlib import Path
import xml.etree.ElementTree as ET

import matplotlib.pyplot as plt


def read_chains(receipt):
    cases = {case.get("name"): case for case in ET.parse(receipt).iter("test-case")}
    plans = ("Balanced", "Differentiated", "Offence-heavy")
    chains = {}
    for depth in (21, 52):
        names = (
            f"MeasureObservedOriginGatesWithMatchedSwitchPolicies({depth},True,False)",
            f"MeasureOriginGatesWithDistinctTrainingPlans({depth},False)",
            f"MeasureOriginGatesWithDistinctTrainingPlans({depth},True)",
        )
        for plan, name in zip(plans, names):
            case = cases[name]
            if case.get("result") != "Passed":
                raise ValueError(f"Native receipt did not finish {name}.")
            rows = []
            for line in (case.findtext("output") or "").splitlines():
                fields = line.strip().split(",")
                if fields[0].isdigit():
                    gate, challenge, turns, won = fields[:4]
                    rows.append((int(gate), challenge, int(turns), bool(int(won))))
            if not rows or [row[0] for row in rows] != list(range(depth, depth + len(rows))):
                raise ValueError(f"The receipt does not contain a consecutive chain for {name}.")
            if not all(row[3] for row in rows[:-1]):
                raise ValueError(f"The chain for {name} advanced after a loss.")
            chains[depth, plan] = rows
    return plans, chains


def plot(receipt, output):
    plans, chains = read_chains(receipt)
    colors = ("#5A6172", "#007A74", "#9A3E1D")
    markers = ("o", "s", "D")
    figure, axes = plt.subplots(1, 2, figsize=(12, 5.2), sharey=True)
    handles = []
    for axis, first_depth in zip(axes, (21, 52)):
        for index, (plan, color, marker) in enumerate(zip(plans, colors, markers)):
            rows = chains[first_depth, plan]
            offset = (index - 1) * .1
            depths = [gate + offset for gate, _, _, _ in rows]
            turns = [turn_count for _, _, turn_count, _ in rows]
            line, = axis.plot(depths, turns, color=color, linewidth=1.8, label=plan)
            for x, y, row in zip(depths, turns, rows):
                axis.scatter(x, y, color=color, marker=marker if row[3] else "x",
                             s=48 if row[3] else 76, linewidths=1.8, zorder=3)
            if first_depth == 21:
                handles.append(line)

        longest = max((chains[first_depth, plan] for plan in plans), key=len)
        axis.set_xticks([row[0] for row in longest], [f"{row[0]}\n{row[1]}" for row in longest])
        axis.set_title(f"Prepared save at depth {first_depth}", loc="left", fontsize=13, pad=14)
        axis.set_xlim(first_depth - .45, first_depth + len(longest) - .55)
        axis.set_ylim(0, 45)
        axis.grid(axis="y", color="#D9DEE5", linewidth=.75)
        axis.set_axisbelow(True)
        axis.spines[["top", "right"]].set_visible(False)
    axes[0].set_ylabel("Turns in Champion battle")
    figure.text(.09, .945, "Origin Realm — consecutive Champion gates", fontsize=17, weight="bold")
    figure.text(.09, .904, "Level 100, seed 43. Same four companions, three point allocations.", fontsize=10)
    figure.legend(handles, plans, loc="center left", bbox_to_anchor=(.085, .075), ncol=3, frameon=False)
    figure.text(.09, .03, "× marks defeat. The trials stopped after a defeat or five wins.", fontsize=9)
    figure.subplots_adjust(left=.09, right=.975, bottom=.23, top=.82, wspace=.14)
    output.parent.mkdir(parents=True, exist_ok=True)
    figure.savefig(output, dpi=160, bbox_inches="tight", metadata={"Source": receipt.name})
    plt.close(figure)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("receipt", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    plot(args.receipt, args.output)
