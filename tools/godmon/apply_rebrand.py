#!/usr/bin/env python3
"""Explicit, offline rebrand authoring tool. Dry run by default; no Unity startup hook.
Run from the repository root with Unity closed. Existing save IDs and asset .meta
files are never renamed. Brand and logo are separately gated because desktop save
paths and Git LFS binary imports require local verification.
"""
import argparse
import json
import re
import subprocess
from pathlib import Path

def require(ok, message):
    if not ok:
        raise SystemExit("ABORT: " + message)

def quote(s):
    return "'" + s.replace("'", "''") + "'"

def replace_one(text, pattern, replacement, path):
    result, n = re.subn(pattern, lambda _: replacement, text, flags=re.M)
    require(n == 1, f"{path}: expected one authored field, found {n}")
    return result

def field(text, label, value, path):
    return replace_one(text, r"^  " + re.escape(label) + r":[^\r\n]*(?:\r?\n    [^\r\n]*)*(?=\r?$)", "  " + label + ": " + quote(value), path)

def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--apply", action="store_true", help="Write validated changes")
    p.add_argument("--brand", action="store_true", help="Also update PlayerSettings; confirm old save paths and package before use")
    p.add_argument("--logo", type=Path, help="Replacement transparent RGBA PNG (requires Pillow for validation)")
    a = p.parse_args()
    repo = Path(__file__).resolve().parents[2]
    data = json.loads((repo / "docs/godmon-rebrand.json").read_text(encoding="utf-8"))
    root = repo / "Assets/_Aevareth_Monster_Realm"
    monsters = root / "Data/Adventure/Monsters"
    maps = root / "Data/Adventure/Maps"
    roster = {x["id"]: x for x in data["families"]}
    chapters = {x["id"]: x for x in data["worlds"]}
    require(len(roster) == len(data["families"]) == 80, "unexpected roster count")
    require(len({x["name"] for x in roster.values()}) == 80, "duplicate divine identity")
    require({x.stem for x in monsters.glob("*.asset")} == set(roster), "monster catalog changed; update the reviewed mapping first")
    require({x.stem for x in maps.glob("*.asset")} == set(chapters), "world catalog changed; update reviewed chapters first")
    changes = {}
    originals = {}
    def read(path):
        raw = path.read_bytes()
        originals[path] = raw
        return raw.decode("utf-8")
    def stage(path, text):
        raw = text.encode("utf-8")
        if raw != originals[path]:
            changes[path] = raw
    for mid, info in roster.items():
        path = monsters / (mid + ".asset")
        old = read(path)
        require(re.search(r"^  Id: " + re.escape(mid) + r"\r?$", old, re.M), f"{path}: unexpected monster ID")
        new = field(old, "DisplayName", info["name"], path)
        new = field(new, "FamilyDescription", info["description"], path)
        stage(path, new)
    path = root / "Art/Monsters/manifest.json"
    old = read(path)
    manifest = json.loads(old)
    require(len(manifest["monsters"]) == 80 and {m["id"] for m in manifest["monsters"]} == set(roster), "art manifest does not match roster")
    count = 0
    for monster in manifest["monsters"]:
        info = roster[monster["id"]]
        monster["name"] = info["name"]
        require(sorted(s["stage"] for s in monster["stages"]) == list(range(1,6)), f"invalid stages for {monster['id']}")
        for s in monster["stages"]:
            i = s["stage"] - 1
            s["name"] = info["name"] + data["forms"][i]
            s["title"] = info["domain"] + data["formTitles"][i]
            count += 1
    require(count == 400, "unexpected number of authored forms")
    stage(path, json.dumps(manifest, indent=2, ensure_ascii=False) + "\n")
    for wid, chapter in chapters.items():
        path = maps / (wid + ".asset")
        old = read(path)
        require(re.search(r"^  Id: " + re.escape(wid) + r"\r?$", old, re.M), f"{path}: unexpected world ID")
        new = field(old, "Subtitle", chapter["subtitle"], path)
        new = field(new, "Description", chapter["description"], path)
        if wid == "aevareth-origin-realm":
            new = field(new, "DisplayName", "Godmon: Origin Realm", path)
        new = new.replace("'Aevareth: Origin Realm'", "'Godmon: Origin Realm'")
        stage(path, new)
    path = root / "Resources/Aevareth/UI/WorldSceneCatalog.asset"
    old = read(path)
    stage(path, old.replace("'Aevareth: Origin Realm'", "'Godmon: Origin Realm'"))
    if a.brand:
        path = repo / "ProjectSettings/ProjectSettings.asset"
        old = read(path)
        require(re.search(r"^  productName: (?:aevareth_monster|Godmon - Monsters of the Gods)\r?$", old, re.M), "unreviewed product name")
        new = replace_one(old, r"^  productName:[^\r\n]*", "  productName: " + data["productName"], path)
        match = re.search(r"^  applicationIdentifier:\r?\n((?:    [^\r\n]*\r?\n)+)", new, re.M)
        require(match is not None, "missing package settings")
        block = match.group(1)
        android = re.search(r"^    Android: ([^\r\n]+)", block, re.M)
        if android:
            require(android.group(1) == data["legacyAndroidIdentifier"], "different configured Android package; do not overwrite")
        else:
            new = new[:match.end(1)] + "    Android: " + data["legacyAndroidIdentifier"] + "\n" + new[match.end(1):]
        stage(path, new)
    if a.logo:
        try:
            from PIL import Image
        except ImportError:
            raise SystemExit("ABORT: Install Pillow for optional logo validation")
        path = root / "Art/UI/Onboarding/aevareth-title-logo.png"
        old = path.read_bytes()
        require(not old.startswith(b"version https://git-lfs.github.com/spec/"), "run git lfs pull first")
        require(path.with_suffix(".png.meta").is_file(), "existing logo .meta is missing")
        with Image.open(a.logo) as im:
            require(im.format == "PNG" and im.mode == "RGBA", "logo must be an RGBA PNG")
            alpha = im.getchannel("A")
            lo, hi = alpha.getextrema()
            require(lo == 0 and hi > 0, "logo must contain transparent and visible pixels")
            require(alpha.getpixel((0,0)) == 0 and alpha.getpixel((im.width-1,im.height-1)) == 0, "logo corners must be transparent")
        originals[path] = old
        new = a.logo.read_bytes()
        if new != old: changes[path] = new
    print(f"Validated {len(roster)} families, {count} art forms, {len(chapters)} world descriptions; {len(changes)} files would change.")
    if not a.apply:
        print("Dry run only. Add --apply to write the checked files.")
        return
    status = subprocess.run(["git","status","--porcelain"], cwd=repo, capture_output=True, text=True, check=True).stdout
    require(not status.strip(), "working tree is not clean; commit or stash existing work before applying")
    require(all(path.read_bytes() == originals[path] for path in changes), "files changed after validation")
    written = []
    try:
        for path, raw in changes.items():
            written.append(path)
            temp = path.with_name(path.name + ".godmon-tmp")
            require(not temp.exists(), f"stale temp file: {temp}")
            temp.write_bytes(raw)
            temp.replace(path)
    except BaseException:
        for path in reversed(written):
            path.write_bytes(originals[path])
        raise
    print("Applied. Review git diff, run native Unity tests, verify title artwork, saves and package identity before merging.")
if __name__ == "__main__":
    main()
