#!/usr/bin/env python3
"""Render the elemental matchup resource used by the production battle evaluator."""

import argparse
from collections import Counter
import json
from pathlib import Path

import matplotlib
from matplotlib.colors import ListedColormap

matplotlib.use('Agg')
from matplotlib import pyplot as plt


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('configuration', type=Path)
    parser.add_argument('output', type=Path)
    args = parser.parse_args()

    config = json.loads(args.configuration.read_text(encoding='utf-8-sig'))
    rows = config['elements']
    elements = [row['element'] for row in rows]
    if len(elements) != len(set(elements)):
        raise ValueError('Element rows must be unique')
    categories = ('disadvantage', 'neutral', 'advantage')
    multipliers = [config[category + 'Percent'] for category in categories]
    matrix = []
    for row in rows:
        matches = {target: category_index for category_index, category in enumerate(categories)
                   for target in row[category]}
        count = sum(len(row[category]) for category in categories)
        if count != len(matches) or set(matches) != set(elements):
            raise ValueError('Every matchup category must name each defender once')
        matrix.append([matches[target] for target in elements])

    fig, ax = plt.subplots(figsize=(12.8, 11.2), layout='constrained')
    fig.suptitle('GodMon elemental damage multipliers', fontsize=19)
    ax.imshow(matrix, cmap=ListedColormap(['#ead5c1', '#f2f2ed', '#bdded4']), vmin=-.5, vmax=2.5)
    ax.set_xticks(range(len(elements)), elements, rotation=45, ha='left')
    ax.set_yticks(range(len(elements)), elements)
    ax.xaxis.tick_top()
    ax.xaxis.set_label_position('top')
    ax.set_xlabel('Defending element', labelpad=11)
    ax.set_ylabel('Attacking skill element', labelpad=10)
    ax.tick_params(which='both', length=0)
    ax.set_xticks([index - .5 for index in range(len(elements) + 1)], minor=True)
    ax.set_yticks([index - .5 for index in range(len(elements) + 1)], minor=True)
    ax.grid(which='minor', color='white', linewidth=1.2)
    for y, row in enumerate(matrix):
        for x, category in enumerate(row):
            ax.text(x, y, str(multipliers[category]), color='#1b343a', ha='center', va='center', fontsize=8)
    counts = Counter(value for row in matrix for value in row)
    ax.set_title('  ·  '.join(f'{multipliers[index]}% ({counts[index]} pairs)' for index in range(len(categories))),
                 y=-.055, fontsize=10)
    fig.savefig(args.output, dpi=150)
    plt.close(fig)


if __name__ == '__main__':
    main()
