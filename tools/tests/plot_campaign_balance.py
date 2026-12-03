#!/usr/bin/env python3
"""Plot production-domain balance measurements from the focused Unity EditMode XML."""

import argparse
from collections import defaultdict
import csv
import json
from pathlib import Path
from statistics import mean
import xml.etree.ElementTree as ET

import matplotlib

matplotlib.use("Agg")
from matplotlib import pyplot as plt


def rows(receipts, method, header):
    for receipt in receipts:
        measured = []
        for case in receipt.iter("test-case"):
            name = case.get("fullname", "").split("(", 1)[0]
            if case.get("result") != "Passed" or not name.endswith("." + method):
                continue
            lines = [line.strip() for line in (case.findtext("output") or "").splitlines()]
            for index, line in enumerate(lines):
                if line.startswith(header):
                    data = [row for row in lines[index + 1:] if row.split(",", 1)[0].isdigit()]
                    if data:
                        measured.extend(csv.DictReader([line, *data]))
                    break
        if measured:
            return measured
    raise ValueError(f"No measured rows for {method}")


def grouped(rows, key):
    groups = defaultdict(list)
    for row in rows:
        groups[int(row[key])].append(row)
    return sorted(groups.items())


def series(ax, rows, group, field, label, aggregate=mean, scale=1, **style):
    points = [(x, aggregate(float(row[field]) for row in items) * scale)
              for x, items in grouped(rows, group)]
    if points:
        x, y = zip(*points)
        ax.plot(x, y, label=label, **style)


def configure(axes, ticks, xlabel):
    for ax in axes:
        ax.set_xticks(ticks)
        ax.set_xlabel(xlabel)
        ax.grid(axis="y", alpha=.22)
        if ax.get_legend_handles_labels()[0]:
            ax.legend(fontsize=8, facecolor="white", edgecolor="none", framealpha=.94)


def campaign(receipts, output):
    combat = rows(receipts, "AllWorldTrainerTeamsResolveWithSeededSoloAndFourCompanionStrategies", "chapter,world,encounter,")
    projection = rows(receipts, "ProjectExperienceForEveryRequiredWinOnTheSoloRoute", "chapter,world,encounter,")
    capture = rows(receipts, "MeasureCaptureOddsAcrossTheCampaign", "chapter,world,encounter,")
    forms = rows(receipts, "MeasureFormStatsAtTheSameLevelAndTraining", "chapter,world,monster,")
    chapters = set(range(1, 25))
    for data in (combat, projection, capture, forms):
        if {int(row["chapter"]) for row in data} != chapters:
            raise ValueError("Each campaign measurement must contain all 24 chapters")
    for row in combat:
        row["win_rate"] = int(row["wins"]) / int(row["battles"])
    guardians = [row for row in projection if row["kind"] == "Boss"]
    prepared = [row for row in combat if row["profile"] == "native-party"]
    if len(guardians) != 24 or {int(row["chapter"]) for row in guardians} != chapters:
        raise ValueError("The EXP projection must contain one Guardian per chapter")
    fig, panels = plt.subplots(5, 2, figsize=(14, 19), layout="constrained")
    fig.suptitle("Aevareth campaign balance · automated evidence", fontsize=20)
    (levels, power, wins, strategies, stage, exp, prisms, budget, rewards, turns) = panels.flat

    levels.set(title="1 · Guardian level and solo readiness", ylabel="Level")
    series(levels, guardians, "chapter", "enemy_max_level", "Guardian benchmark", linestyle="--")
    series(levels, guardians, "chapter", "level_before", "Solo level assuming every required win")
    power.set(title="2 · Encounter levels and team health", ylabel="Mean highest enemy level (solid)")
    hp_axis = power.twinx()
    hp_axis.set_ylabel("Mean total enemy HP (dotted)")
    colors = {"Wild": "#197c72", "Trainer": "#315f9f", "Boss": "#af472c"}
    wins.set(title="5 · Win rate by preparation on sampled required fights", ylabel="Wins (%)", ylim=(0, 105))
    turns.set(title="13 · Turn count with four trained native companions", ylabel="Mean turns")
    for kind, color in colors.items():
        encounters = [row for row in prepared if row["kind"] == kind]
        series(power, encounters, "chapter", "enemy_level", kind, color=color)
        series(hp_axis, encounters, "chapter", "enemy_hp", kind + " HP", color=color, linestyle=":", alpha=.5)
        series(wins, [row for row in encounters if row["required"] == "1"], "chapter", "win_rate", kind + " prepared", scale=100, color=color)
        worn = [row for row in combat if row["profile"] == "worn-party" and row["kind"] == kind]
        series(wins, worn, "chapter", "win_rate", kind + " worn", scale=100, color=color, linestyle="--")
        series(turns, encounters, "chapter", "mean_turns", kind, color=color)

    strategies.set(title="6 · Strategy comparison on sampled required fights", ylabel="Wins (%)", ylim=(0, 105))
    for profile, label in (("native-solo", "Native solo"), ("native-party", "Native party"),
                           ("offence-party", "Offence-heavy prior roster")):
        required = [row for row in combat if row["profile"] == profile and row["required"] == "1"]
        series(strategies, required, "chapter", "win_rate", label, scale=100)

    stage.set(title="7 · Form comparison at fixed level and training", ylabel="Mean stat", xlabel="Form")
    for field, label in (("hp", "HP"), ("offence", "Offence"), ("defence", "Defence")):
        series(stage, forms, "form", field, label, marker="o")

    exp.set(title="8 · EXP available before the Guardian", ylabel="Cumulative EXP")
    series(exp, guardians, "chapter", "xp_target", "EXP benchmark for Guardian level", linestyle="--")
    series(exp, guardians, "chapter", "xp_before", "Solo EXP from required wins")

    prisms.set(title="9 · One-Prism capture probability", ylabel="Chance (%)", ylim=(0, 105))
    for field, name in (("wild_full_mismatched", "Wild: full / mismatch"), ("wild_half_matched", "Wild: half / match"),
                        ("wild_low_matched", "Wild: low / match"), ("divine_low_matched", "Divine: low / match"),
                        ("divine_low_after_eight_failures", "Divine: low / 8 failures")):
        series(prisms, capture, "chapter", field, name, scale=100)

    budget.set(title="10 · Required first-clear coins and example prices", ylabel="Coins")
    series(budget, projection, "chapter", "first_clear_coins", "Gross required battle coins", aggregate=sum)
    for field, name in (("prism_price", "One matching Prism"), ("heal_price", "One Vital Draught"),
                        ("companion_price", "Default companion")):
        series(budget, guardians, "chapter", field, name, linestyle="--")

    rewards.set(title="11 · Mean required battle payouts", ylabel="Coins per fight")
    for kind, color in colors.items():
        encounters = [row for row in projection if row["kind"] == kind]
        series(rewards, encounters, "chapter", "first_clear_coins", kind + " first clear", color=color)
        series(rewards, encounters, "chapter", "repeat_coins", kind + " ordinary rate", linestyle="--", color=color)

    configure((ax for ax in panels.flat if ax is not stage), [1, 4, 8, 12, 16, 20, 24], "Atlas chapter")
    configure([stage], [1, 2, 3], "Form")
    fig.savefig(output / "campaign-balance.png", dpi=130)
    plt.close(fig)


def origin(receipts, output):
    data = rows(receipts, "SampleOriginChampionChallengeAtRepresentativeDepths", "depth,seed,party_level,")
    depths = sorted({int(row["depth"]) for row in data})
    if depths != [1, 4, 6, 12, 21, 52]:
        raise ValueError("Origin measurement must contain all six sampled depths")
    fig, panels = plt.subplots(2, 2, figsize=(13, 8), layout="constrained")
    fig.suptitle("15 · Origin Champion difficulty and rewards", fontsize=18)
    levels, growth, wins, rewards = panels.flat
    levels.set(title="Generated enemy levels and configured band", ylabel="Level")
    for field, label, style in (("band_min", "Configured minimum", "--"), ("band_max", "Configured maximum", "--"),
                                ("enemy_min_level", "Generated minimum", "-"), ("enemy_max_level", "Generated maximum", "-")):
        series(levels, data, "depth", field, label, linestyle=style, marker="o")
    growth.set(title="Team size, difficulty and route budget", ylabel="Count or tier")
    for field, label in (("enemy_count", "Enemy team size"), ("difficulty", "Enemy difficulty tier"), ("route_budget", "Objective step budget")):
        series(growth, data, "depth", field, label, marker="o")
    wins.set(title="Wins by four-member party", ylabel="Wins (%)", ylim=(0, 105))
    rewards.set(title="Committed rewards on wins", ylabel="Coins or Crystals")
    for profile, label, style in (("eclipse", "Eclipse", "-"), ("mixed", "Mixed elements", "--")):
        for level in ("95", "100"):
            party = [row for row in data if row.get("profile", "eclipse") == profile and row["party_level"] == level]
            series(wins, party, "depth", "won", f"{label}, level {level}", scale=100, marker="o", linestyle=style)
    won = [row for row in data if row["won"] == "1"]
    series(rewards, won, "depth", "coins", "Coins", marker="o")
    series(rewards, won, "depth", "crystals", "Crystals", marker="o")
    configure(panels.flat, depths, "Convergence depth")
    fig.savefig(output / "origin-balance.png", dpi=130)
    plt.close(fig)


def starter_worlds(receipt):
    journeys = {}
    for case in receipt.iter("test-case"):
        if case.get("result") != "Passed" or not case.get("name", "").startswith("MeasureCurrentCampaignWithARecruitingParty("):
            continue
        journey = json.loads((case.findtext("output") or "").splitlines()[0])
        if not journey["Completed"] or len(journey["Worlds"]) != 24:
            raise ValueError(f"Incomplete campaign receipt for {journey['Starter']}")
        journeys[journey["Starter"]] = journey["Worlds"]

    if set(journeys) != {"leafkit", "aquafin", "flampio"}:
        raise ValueError("Campaign receipts must include all three starters")
    return journeys


def starter_journeys(receipt, output):
    journeys = starter_worlds(receipt)
    fig, panels = plt.subplots(2, 2, figsize=(12, 8), layout="constrained")
    fig.suptitle("Seed 7 · Recruiting-party campaign routes", fontsize=18)
    level, wallet, recovery, training = panels.flat
    level.set(title="Highest party level", ylabel="Level")
    wallet.set(title="Coins after each chapter", ylabel="Coins")
    recovery.set(title="Full HP and skill recovery before encounters", ylabel="Simulated minutes")
    training.set(title="Training bouts after a defeat", ylabel="Battles")
    chapters = range(1, 25)
    for starter, color in (("leafkit", "#197c72"), ("aquafin", "#315f9f"), ("flampio", "#af472c")):
        worlds = journeys[starter]
        style = {"label": starter.capitalize(), "color": color}
        level.plot(chapters, [max(int(member.rsplit(":", 1)[1]) for member in world["Party"]) for world in worlds], **style)
        wallet.plot(chapters, [world["CoinBalance"] for world in worlds], **style)
        recovery.plot(chapters, [world["RecoverySeconds"] / 60 for world in worlds], **style)
        training.plot(chapters, [world["TrainingBattles"] for world in worlds], **style)
    configure(panels.flat, [1, 4, 8, 12, 16, 20, 24], "Atlas chapter")
    fig.savefig(output / "starter-journeys.png", dpi=130)
    plt.close(fig)


def compare_trail_guidance(baseline, candidate, output):
    routes = (("Cache-first", starter_worlds(baseline), "#9b4328"),
              ("Hunt-first", starter_worlds(candidate), "#197c72"))
    fig, panels = plt.subplots(3, 2, figsize=(12, 8.5), sharex=True, layout="constrained")
    fig.suptitle("Campaign trail guidance · recruiting-party journeys at seed 7", fontsize=17)
    chapters = range(1, 25)
    for (losses, experience), starter in zip(panels, ("leafkit", "aquafin", "flampio")):
        losses.set_ylabel(starter.capitalize())
        for label, runs, color in routes:
            defeats, xp = [], []
            for world in runs[starter]:
                defeats.append((defeats[-1] if defeats else 0) +
                               sum(battle["Outcome"] == "defeat" for battle in world["Battles"]))
                xp.append((xp[-1] if xp else 0) + world["BattleXp"])
            losses.step(chapters, defeats, where="mid", color=color, label=label)
            experience.plot(chapters, xp, color=color)
        for panel in (losses, experience):
            panel.grid(axis="y", alpha=.22)
            panel.set_xlim(1, 24)
            panel.set_xticks([1, 4, 8, 12, 16, 20, 24])
    panels[0, 0].set_title("Cumulative defeats")
    panels[0, 1].set_title("Cumulative EXP credited to the pre-battle party")
    panels[0, 0].legend(loc="upper left")
    for panel in panels[-1]:
        panel.set_xlabel("Atlas chapter")
    fig.savefig(output / "campaign-trail-guidance.png", dpi=130)
    plt.close(fig)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("editmode_xml", nargs="*", type=Path)
    parser.add_argument("--starter-xml", type=Path)
    parser.add_argument("--starter-baseline-xml", type=Path)
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    if not args.editmode_xml and not args.starter_xml:
        parser.error("provide at least one EditMode receipt")
    if args.starter_baseline_xml and not args.starter_xml:
        parser.error("--starter-baseline-xml requires --starter-xml")
    args.output.mkdir(parents=True, exist_ok=True)
    if args.starter_xml:
        starter_receipt = ET.parse(args.starter_xml).getroot()
        if args.starter_baseline_xml:
            compare_trail_guidance(ET.parse(args.starter_baseline_xml).getroot(), starter_receipt, args.output)
        else:
            starter_journeys(starter_receipt, args.output)
    if not args.editmode_xml:
        return
    receipts = [ET.parse(path).getroot() for path in args.editmode_xml]
    errors = []
    for plot in (campaign, origin):
        try:
            plot(receipts, args.output)
        except ValueError as error:
            errors.append(str(error))
    if errors:
        raise SystemExit("\n".join(errors))


if __name__ == "__main__":
    main()
