"""Compose the original cues of one code-ready pipeline skill (see docs/skill-production-pipeline.md).

    python -I tools/audio/pipeline-skill.py fire-cinder-brand            # write its cues at the spec's paths
    python -I tools/audio/pipeline-skill.py fire-cinder-brand --preview DIR

Before the prefab exists the cues are timed from the spec (the same track timings the Editor tool saves); once the
skill is produced, render it with tools/audio/render-skill-sfx.py, which reads the saved prefab and refreshes the
sync fixture.
"""
import argparse
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

from anime_sfx import pipeline  # noqa: E402


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('skill')
    parser.add_argument('--preview')
    args = parser.parse_args()
    designed = pipeline.score(args.skill)
    if args.preview:
        folder = os.path.join(args.preview, args.skill)
        os.makedirs(folder, exist_ok=True)
        report = designed.finish(out_dir=folder)
    else:
        for path in designed.paths.values():
            os.makedirs(os.path.dirname(path), exist_ok=True)
        report = designed.finish()
    sys.path.insert(0, HERE)
    import importlib.util
    spec = importlib.util.spec_from_file_location('render_skill_sfx', os.path.join(HERE, 'render-skill-sfx.py'))
    render = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(render)
    problems = render.check(report)
    for phase, cue in report['cues'].items():
        print(f"{phase}: {cue['seconds']:.2f}s {cue['loudness']:.1f}/{cue['target']:.1f}LU {cue['peak_db']:.1f}dB")
    if problems:
        print('\n'.join(['SYNC/QUALITY PROBLEMS:'] + problems))
        sys.exit(1)


if __name__ == '__main__':
    main()
