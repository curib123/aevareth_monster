#!/usr/bin/env python3
"""Read-only checks for the authored campaign balance; uses only Python's standard library.

Run from any directory. Add --baseline <git-ref> to verify that the rebalance
preserved map IDs, GUIDs, routes, teams, art references and all unrelated fields.
Example: python tools/tests/validate_gameplay_assets.py --baseline 1d22d9c5
This inspects serialized source; it does not replace Unity asset-import tests.
"""

import argparse
import csv
import json
import math
from pathlib import Path
import re
import struct
import subprocess


def require(condition, message):
    if not condition:
        raise AssertionError(message)


def scalar(text, field, indent=4, default=""):
    match = re.search(r"^" + " " * indent + re.escape(field) + r":[ \t]*([^\n]*)$", text, re.M)
    return match.group(1).strip() if match else default


def number(text, field, indent=4, default=0):
    value = scalar(text, field, indent)
    return int(value) if value else default


def nodes(text):
    match = re.search(r"^  Nodes:\n(.*?)(?=^  [A-Za-z_]\w*:|\Z)", text, re.M | re.S)
    require(match is not None, "Map needs its serialized nodes")
    return re.findall(r"^  - Id: .*?(?=^  - Id: |\Z)", match.group(1), re.M | re.S)


def node_id(node):
    return re.match(r"  - Id: ([^\n]+)", node).group(1)


def guid(reference):
    match = re.search(r"guid: ([a-f0-9]+)", reference)
    return match.group(1) if match else None


def team(node):
    return [(g, int(level), int(stage)) for g, level, stage in re.findall(
        r"^    - Monster: \{fileID: 11400000, guid: (\w+), type: 2\}\n      Level: (\d+)\n      Stage: (\d+)", node, re.M)]


def check_trail_choices(world, story, entries):
    """Validate saved hunt-or-cache proofs and their distinct, active map sites."""
    require(scalar(story, "WorldId", 2) == world, f"Wrong story world for {world}")
    objectives = re.search(r"^  GameplayObjectives:\n(.*?)(?=^  [A-Za-z_]\w*:|\Z)", story, re.M | re.S)
    require(objectives is not None, f"Missing gameplay objectives for {world}")
    by_id = {node_id(node): node for node in entries}
    caches = set()
    for objective in re.findall(r"^  - Id: .*?(?=^  - Id: |\Z)", objectives.group(1), re.M | re.S):
        if number(objective, "Kind") != 0:
            continue
        any_clauses = re.search(r"^      Any:\n(.*?)(?=^      None:)", objective, re.M | re.S)
        if any_clauses is None:
            continue
        alternatives = re.findall(r"^      - Kind: (\d+)\n        Key: ([^\n]+)", any_clauses.group(1), re.M)
        kinds = [int(kind) for kind, _ in alternatives]
        if 21 not in kinds or 18 not in kinds:
            continue
        label = f"{world}/{node_id(objective)}"
        require(kinds == [21, 18], f"Expected the Wild encounter before the cache in {label}")
        require(scalar(objective, "All", 6) == "[]", f"The trail choice also contains a mandatory clause in {label}")
        (_, wild), (_, cache) = alternatives
        for site, trigger in ((wild, 3), (cache, 5)):
            node = by_id.get(site)
            require(node is not None and number(node, "Trigger") == trigger and not number(node, "IsRetired"),
                    f"Invalid trail choice site {site} in {label}")
        require(not number(by_id[wild], "RequiresCapture"), f"The hunt unexpectedly requires a capture in {label}")
        require(cache not in caches, f"Trail cache {cache} is reused in {world}")
        caches.add(cache)
    return len(caches)


def write_divine_inventory(assets, monsters, output):
    manifest = json.loads((assets / "Art/Monsters/manifest.json").read_text(encoding="utf-8"))
    by_id = {scalar(monster, "Id", 2): monster for monster in monsters.values()}
    passives = (assets / "Runtime/Adventure/Monsters/MonsterStats.cs").read_text(encoding="utf-8")
    enum = re.search(r"enum PassiveKind\s*\{([^}]+)\}", passives).group(1)
    passive_names = {int(value): label for label, value in re.findall(r"(\w+)\s*=\s*(\d+)", enum)}
    rows = []
    for family in sorted(manifest["monsters"], key=lambda entry: entry["id"]):
        if family.get("kind") != 1 or family.get("retired", False):
            continue
        monster = by_id[family["id"]]
        require(number(monster, "Kind", 2) == 1 and not number(monster, "IsRetired", 2), family["id"])
        stages = {stage["stage"]: stage["name"] for stage in family["stages"]}
        progression = re.search(r"^  SkillProgression:\n((?:  - [^\n]+\n)+)", monster, re.M)
        require(progression is not None, f"No authored skill progression for {family['id']}")
        moves = [line.removeprefix("  - ") for line in progression.group(1).splitlines()]
        rows.append((family["id"], family["name"], family["element"], passive_names[number(monster, "Passive", 2)],
                     family["finalStage"], stages.get(3, ""), number(monster, "LockedEvolutionStage", 2), len(moves), moves[-1]))
    with output.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(("familyId", "name", "element", "passive", "forms", "stage3Name", "lockedStage", "learnsetSize", "lastAuthoredMove"))
        writer.writerows(rows)
    print(f"Wrote {len(rows)} active Divine family profiles to {output}.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baseline", help="Git commit before the balance change; enables exact preservation checks")
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[2])
    parser.add_argument("--divine-inventory", type=Path, help="Export active Divine family and progression data to CSV")
    args = parser.parse_args()
    root = args.root.resolve()
    assets = root / "Assets/_Aevareth_Monster_Realm"
    maps = list((assets / "Data/Adventure/Maps").glob("*.asset"))
    by_guid = {guid(path.with_suffix(".asset.meta").read_text()): path for path in maps}
    monsters = {guid(path.with_suffix(".asset.meta").read_text()): path.read_text()
                for path in (assets / "Data/Adventure/Monsters").glob("*.asset")}
    if args.divine_inventory is not None:
        write_divine_inventory(assets, monsters, args.divine_inventory)

    def eligible_stage(monster_guid, level):
        monster = monsters[monster_guid]
        locked = number(monster, "LockedEvolutionStage", 2)
        if locked:
            return max(1, min(3, locked))
        policy = number(monster, "EncounterLevelRule", 2)
        override = number(monster, "EncounterLevelOverride", 2)
        if policy == 2 or policy == 0 and 1 <= override <= 100:
            level = override
        front = re.search(r"^  EvolutionFront:\n((?:  -[^\n]*\n)*)", monster, re.M)
        count = len(front.group(1).splitlines()) if front else 1
        return min(max(1, count), 3 if level >= 40 else 2 if level >= 15 else 1)

    def campaign_battle(node):
        fixed = guid(scalar(node, "FixedMonster"))
        identity = node_id(node)
        return (number(node, "Trigger") in (2, 3, 4) and not number(node, "IsRetired") and
                not number(node, "EndlessGameplay") and not number(node, "RequiresCapture") and
                (not fixed or number(monsters[fixed], "Kind", 2) != 1) and
                not scalar(node, "ScenarioEncounterId") and not identity.startswith("postgame-") and
                (not identity.startswith("adv-") or identity.endswith(("-trial-a", "-trial-b"))))

    def original(path):
        return subprocess.check_output(["git", "show", args.baseline + ":" + path.relative_to(root).as_posix()],
                                       cwd=root, text=True)

    allowed_changes = re.compile(r"^[ \t]+(?:Level|Stage|RewardCoins|GuaranteedWildEvolutionStage):[^\n]*\n", re.M)
    node_count = member_count = changed_maps = 0
    for path in maps:
        current = path.read_text()
        node_count += len(nodes(current))
        member_count += sum(len(team(node)) for node in nodes(current))
        if not args.baseline:
            continue
        before = original(path)
        require(allowed_changes.sub("", before) == allowed_changes.sub("", current), "Unexpected map field change: " + path.name)
        require([node_id(node) for node in nodes(before)] == [node_id(node) for node in nodes(current)], "Changed node IDs: " + path.name)
        require(re.findall(r"guid: \w+", before) == re.findall(r"guid: \w+", current), "Changed serialized GUID references: " + path.name)
        meta = path.with_suffix(".asset.meta")
        require(original(meta) == meta.read_text(), "Changed map asset GUID or metadata: " + path.name)
        before_nodes = {node_id(node): node for node in nodes(before)}
        for node in nodes(current):
            old = before_nodes[node_id(node)]
            require([member[0] for member in team(old)] == [member[0] for member in team(node)], "Changed trainer identities: " + path.name)
            if not campaign_battle(node):
                require(old == node, "Changed excluded postgame, Divine or non-battle node: " + path.name + "/" + node_id(node))
        if path.stem == "verdant-reach":
            require(re.findall(r"^\s+Level:.*$", before, re.M) == re.findall(r"^\s+Level:.*$", current, re.M), "Changed opening levels or reserves")
        if number(current, "IsEndless", 2):
            require(before == current, "Changed Origin map")
        changed_maps += before != current

    balance = (assets / "Resources/Aevareth/Adventure/GameBalance.asset").read_text()
    for field in ("CampaignMinimumLevels", "CampaignMaximumLevels"):
        raw = bytes.fromhex(scalar(balance, field, 2))
        levels = struct.unpack("<" + "i" * (len(raw) // 4), raw)
        require(len(levels) == 24, "Campaign ranges must cover all 24 chapters")
        expected = tuple(12 + math.floor(88 * chapter / 23 + .5) for chapter in range(24))
        if field == "CampaignMinimumLevels":
            expected = (1,) + tuple(level - 8 for level in expected[1:])
        require(levels == expected, "Unexpected production curve: " + field)
    for field, expected in (("EvolutionTwo", 15), ("EvolutionThree", 40), ("TrainingBonusLevelOne", 40), ("TrainingBonusLevelTwo", 80)):
        require(number(balance, field, 2) == expected, "Unexpected evolution/training setting: " + field)
    for field in ("CodexRewardCoins", "CodexRewardPrisms", "CodexRewardCrystals"):
        require(len(bytes.fromhex(scalar(balance, field, 2))) == 32, "Expected eight Codex rewards: " + field)
    guardian_bonus = number(balance, "GuardianFirstClearBonusCoins", 2, default=-1)
    require(guardian_bonus >= 0, "Missing or invalid Guardian first-clear bonus")

    catalog = (assets / "Resources/Aevareth/Adventure/RealmAdventureCatalog.asset").read_text()
    world_refs = re.search(r"^  Worlds:\n((?:  -[^\n]*\n)*)", catalog, re.M).group(1)
    checked = wilds = members = campaigns = choice_worlds = trail_choices = 0
    for chapter, world_guid in enumerate(re.findall(r"guid: (\w+)", world_refs), 1):
        path = by_guid[world_guid]
        text = path.read_text()
        if number(text, "IsEndless", 2):
            continue
        campaigns += 1
        boss = 12 + math.floor(88 * (chapter - 1) / 23 + .5)
        entries = nodes(text)
        story = assets / "Data/Adventure/WorldStories" / path.name
        choices = check_trail_choices(path.stem, story.read_text(encoding="utf-8"), entries)
        choice_worlds += choices > 0
        trail_choices += choices
        guardian = scalar(text, "GuardianChallengeNodeId", 2)
        guardian_node = next((node for node in entries if node_id(node) == guardian), None)
        require(guardian_node is not None and number(guardian_node, "Trigger") == 4 and
                number(guardian_node, "Level") == boss, "Incorrect chapter boss: " + path.stem)
        require(number(guardian_node, "RewardCoins") == 40 + 8 * (chapter - 1) + guardian_bonus,
                "Incorrect Guardian first-clear payout: " + path.stem)
        for node in entries:
            if not campaign_battle(node):
                continue
            checked += 1
            label = path.stem + "/" + node_id(node)
            trigger = number(node, "Trigger")
            tutorial_wild = path.stem == "verdant-reach" and node_id(node) == "wild-meadow"
            ordinary_reward = (trigger == 3 and not tutorial_wild or
                               not number(node, "IsStory") and not node_id(node).startswith("adv-"))
            if node_id(node) != guardian and ordinary_reward:
                coins = (40 + 8 * (chapter - 1)) if trigger == 4 else (22 + 4 * (chapter - 1)) if trigger == 2 else (12 + 2 * (chapter - 1))
                require(number(node, "RewardCoins") == coins, "Incorrect ordinary payout: " + label)
            if trigger == 3:
                wilds += 1
                if chapter > 1:
                    require(1 <= number(node, "Level") <= boss - 3, "Wild exceeds chapter range: " + label)
                reserved = number(node, "GuaranteedWildEvolutionStage")
                if reserved:
                    fixed = guid(scalar(node, "FixedMonster"))
                    require(fixed is not None and reserved <= eligible_stage(fixed, number(node, "Level")), "Ineligible reserved form: " + label)
            for monster_guid, level, stage in team(node):
                members += 1
                ceiling = min(100, boss + (0 if trigger == 4 else 2 if number(node, "PostgameRole") == 1 else -1))
                if chapter > 1:
                    require(1 <= level <= ceiling, "Trainer member exceeds chapter range: " + label)
                require(stage == 0 or stage <= eligible_stage(monster_guid, level), "Ineligible trainer form: " + label)
    require(campaigns == 24, "Production catalog must have 24 campaign worlds")
    require(choice_worlds >= 19, f"Expected trail choices across at least 19 worlds; found {choice_worlds}")
    if args.baseline:
        print(f"PASS: {changed_maps} maps retuned against {args.baseline}; all {node_count} node IDs, {member_count} trainer member identities, GUIDs, routes and unrelated fields preserved.")
        print("PASS: Verdant levels and reserves, excluded challenges and the entire Origin map are preserved.")
    print(f"PASS: 24 campaign curves, {checked} battles, {wilds} ordinary wilds, {members} trainer members, reserved forms, payouts, evolution and Codex balance data.")
    print(f"PASS: {trail_choices} hunt-or-cache choices across {choice_worlds} worlds.")


if __name__ == "__main__":
    main()
