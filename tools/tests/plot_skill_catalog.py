#!/usr/bin/env python3
"""Plot first-cast damage and whole-charge damage ceilings from the gameplay skill study."""

import argparse
from collections import defaultdict
import csv
from pathlib import Path
from statistics import median

import matplotlib

matplotlib.use('Agg')
from matplotlib import pyplot as plt


def read_rows(directory, name):
    with (directory / name).open(encoding='utf-8', newline='') as stream:
        return list(csv.DictReader(stream))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('study', type=Path)
    directory = parser.parse_args().study
    inventory = {row['skill']: row for row in read_rows(directory, 'skill-inventory.csv')}
    by_category = defaultdict(list)
    for row in read_rows(directory, 'skill-matchups.csv'):
        skill = inventory[row['skill']]
        if int(skill['hits']) > 0:
            by_category[skill['kind']].append(row)

    figure, (damage, efficiency) = plt.subplots(1, 2, figsize=(11, 4.6), layout='constrained')
    colors = {'Ranged': '#168986', 'Direct': '#a84d3b', 'Debuff': '#72569c'}
    for category, rows in by_category.items():
        color = colors[category]
        levels = sorted({int(row['level']) for row in rows})
        for column, style in [('normalDamage', '-'), ('criticalDamage', '--')]:
            damage.plot(levels, [median(int(row[column]) for row in rows if int(row['level']) == level)
                                 for level in levels], linestyle=style, color=color, marker='o',
                        label=category + (' critical' if column == 'criticalDamage' else ''))

        damage_by_skill = defaultdict(list)
        for row in rows:
            if row['level'] == '50':
                damage_by_skill[row['skill']].append(int(row['normalDamage']))
        uses = [int(inventory[skill]['uses']) for skill in damage_by_skill]
        ceilings = [charges * median(damage_by_skill[skill]) for charges, skill in zip(uses, damage_by_skill)]
        efficiency.scatter(uses, ceilings, label=category, color=color, alpha=.65, edgecolor='white', linewidth=.3)

    damage.set(title='Median first-cast HP damage', xlabel='Fixture level', ylabel='Damage to HP', xticks=levels)
    efficiency.set(title='Full-charge damage ceiling at level 50', xlabel='Uses per full recovery',
                   ylabel='Median first-cast damage × available uses')
    for axes in (damage, efficiency):
        axes.grid(axis='y', alpha=.22)
        axes.legend(frameon=False, fontsize=8)
    figure.savefig(directory / 'skill-damage-and-uses.svg')
    plt.close(figure)


if __name__ == '__main__':
    main()
