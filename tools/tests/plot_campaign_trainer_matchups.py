#!/usr/bin/env python3
"""Report element matchups against the campaign's authored Trainer and Guardian slots."""

import argparse
from collections import Counter
import csv
import json
from pathlib import Path
import re

from validate_gameplay_assets import guid, node_id, nodes, number, scalar, team


def read_campaign(assets):
    resources = assets / 'Resources/Aevareth/Adventure'
    source = (assets / 'Runtime/Adventure/Monsters/MonsterDefinition.cs').read_text(encoding='utf8')
    declaration = re.search(r'public enum MapElement \{([^}]+)\}', source)[1]
    ordered = sorted((int(value), name) for name, value in re.findall(r'(\w+)\s*=\s*(\d+)', declaration))
    if [value for value, _ in ordered] != list(range(len(ordered))):
        raise ValueError('The resource lookup requires contiguous serialized element values.')
    elements = [name for _, name in ordered]
    config = json.loads((resources / 'ElementEffectiveness.json').read_text(encoding='utf-8-sig'))
    categories = ('advantage', 'neutral', 'disadvantage')
    matrix = {row['element']: {defender: config[category + 'Percent']
                               for category in categories for defender in row[category]}
              for row in config['elements']}
    if set(matrix) != set(elements) or any(set(rows) != set(elements) for rows in matrix.values()):
        raise ValueError('Each authored element must define all defending matchups.')

    def by_guid(folder):
        return {guid(path.with_suffix('.asset.meta').read_text(encoding='utf8')): path
                for path in (assets / 'Data/Adventure' / folder).glob('*.asset')}

    monsters = {key: elements[number(path.read_text(encoding='utf8'), 'Element', 2)]
                for key, path in by_guid('Monsters').items()}
    maps = by_guid('Maps')
    catalog = (resources / 'RealmAdventureCatalog.asset').read_text(encoding='utf8')
    world_order = re.search(r'^  Worlds:\n((?:  -[^\n]*\n)*)', catalog, re.M)[1]
    results = []
    for chapter, key in enumerate(re.findall(r'guid: (\w+)', world_order), 1):
        world = maps[key]
        content = world.read_text(encoding='utf8')
        if number(content, 'IsEndless', 2):
            continue
        guardian = scalar(content, 'GuardianChallengeNodeId', 2)
        opponents = Counter()
        for node in nodes(content):
            if number(node, 'Trigger') not in (2, 4) or number(node, 'IsRetired') or number(node, 'EndlessGameplay'):
                continue
            if not number(node, 'StandaloneGameplay') and node_id(node) != guardian:
                continue
            roster = [member[0] for member in team(node)] or [guid(scalar(node, 'TrainerMonster'))]
            opponents.update(monsters[key] for key in roster)
        count = opponents.total()
        if not count:
            raise ValueError(f'{world.stem} has no authored Trainer or Guardian opponents.')
        for element in elements:
            outgoing = sum(matrix[element][enemy] * weight for enemy, weight in opponents.items()) / count
            incoming = sum(matrix[enemy][element] * weight for enemy, weight in opponents.items()) / count
            results.append((chapter, world.stem, element, count, outgoing, incoming, outgoing - incoming))
    return elements, results


def render(elements, results, output):
    import matplotlib
    matplotlib.use('Agg')
    from matplotlib import pyplot as plt

    width = len(elements)
    worlds = [results[index:index + width] for index in range(0, len(results), width)]
    names = [f"{rows[0][0]}  {rows[0][1].replace('-', ' ').title()}" for rows in worlds]
    values = [[row[-1] for row in rows] for rows in worlds]
    fig, ax = plt.subplots(figsize=(13.6, 9.4), layout='constrained')
    fig.suptitle('Campaign trainer and Guardian elemental matchups', fontsize=18)
    heatmap = ax.imshow(values, cmap='BrBG', vmin=-75, vmax=75, aspect='auto')
    ax.set_xticks(range(width), elements, rotation=45, ha='left')
    ax.set_yticks(range(len(names)), names)
    ax.tick_params(axis='both', length=0)
    ax.xaxis.tick_top()
    ax.xaxis.set_label_position('top')
    ax.set_xlabel('Player attack and defence element', labelpad=12)
    ax.set_xticks([index - .5 for index in range(width + 1)], minor=True)
    ax.set_yticks([index - .5 for index in range(len(names) + 1)], minor=True)
    ax.grid(which='minor', color='white', linewidth=.45)
    ax.tick_params(which='minor', length=0)
    color = fig.colorbar(heatmap, ax=ax, shrink=.8)
    color.set_label('Mean outgoing minus incoming multiplier (percentage points)')
    ax.set_title('Every authored member slot carries equal weight. Positive values favor the player element.', y=-.05, fontsize=9)
    fig.savefig(output, dpi=150)
    plt.close(fig)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('assets', type=Path)
    parser.add_argument('data', type=Path)
    parser.add_argument('figure', type=Path)
    args = parser.parse_args()
    elements, results = read_campaign(args.assets)
    with args.data.open('w', encoding='utf8', newline='') as destination:
        output = csv.writer(destination)
        output.writerow(('chapter', 'world', 'element', 'authored_members', 'outgoing', 'incoming', 'difference'))
        output.writerows([*row[:4], *(round(value, 3) for value in row[4:])] for row in results)
    render(elements, results, args.figure)


if __name__ == '__main__':
    main()
