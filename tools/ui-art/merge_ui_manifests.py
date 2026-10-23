#!/usr/bin/env python3
"""Assemble independently reproducible UI sprite catalogs without duplicating assets."""
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent
FRAGMENTS = ("utility_manifest.json", "skill_runes_manifest.json")


def merge(data):
    fragments = [json.loads((HERE / name).read_text()) for name in FRAGMENTS]
    ids = {a["id"] for fragment in fragments for a in fragment["assets"]}
    data["assets"] = [a for a in data["assets"] if a["id"] not in ids]
    for fragment in fragments:
        data["assets"].extend(fragment["assets"])
        for preview in fragment.get("previews", []):
            if preview not in data["previews"]:
                data["previews"].append(preview)
    for key in ("id", "path", "guid"):
        values = [a[key] for a in data["assets"]]
        if len(set(values)) != len(values):
            raise ValueError("Duplicate sprite " + key)
    data["catalogFragments"] = ["tools/ui-art/" + name for name in FRAGMENTS]
    return data


if __name__ == "__main__":
    path = HERE / "manifest.json"
    data = merge(json.loads(path.read_text()))
    path.write_text(json.dumps(data, indent=2) + "\n")
    print("Assembled", len(data["assets"]), "unique UI sprite exports.")
