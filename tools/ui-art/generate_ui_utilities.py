#!/usr/bin/env python3
"""Original mask/gradient geometry preserving the legacy UI's tint and alpha semantics."""
import json
import generate_ui_assets as kit


def build():
    kit.OWNED = set()
    kit.ASSETS = []
    kit.RENDERER = "inkscape"
    target = kit.HERE / "utility_manifest.json"
    if target.exists():
        for asset in json.loads(target.read_text())["assets"]:
            for key in ("path", "source"):
                path = kit.ROOT / asset[key]
                kit.OWNED.update((path, path.with_name(path.name + ".meta")))
    kit.emit("state_node", "Icons/States", (128, 128),
             kit.circle(64, 64, 63.5, "#FFFFFF"),
             note="Tintable circular map marker and mask. Keep route interaction authority unchanged.")
    # SVG origin is top-left; Unity texture y=0 is bottom. The lower edge is opaque.
    kit.emit("readability_gradient", "Backgrounds", (8, 256),
             '<defs><linearGradient id="readability" x1="0" y1="0" x2="0" y2="1">'
             '<stop offset="0" stop-color="#03060E" stop-opacity="0"/>'
             '<stop offset="0.25" stop-color="#03060E" stop-opacity="0.128125"/>'
             '<stop offset="0.5" stop-color="#03060E" stop-opacity="0.41"/>'
             '<stop offset="0.75" stop-color="#03060E" stop-opacity="0.691875"/>'
             '<stop offset="1" stop-color="#03060E" stop-opacity="0.82"/>'
             '</linearGradient></defs><rect width="8" height="256" fill="url(#readability)"/>',
             note="Transparent-to-midnight readability overlay; transparent top, opaque bottom. Preserve scene rotation and alpha.")
    target.write_text(json.dumps({"schemaVersion": 1,
                                 "generator": "tools/ui-art/generate_ui_utilities.py",
                                 "assets": kit.ASSETS}, indent=2) + "\n")
    print("Authored two compatible UI utility sprites and editable SVG sources.")


if __name__ == "__main__":
    build()
