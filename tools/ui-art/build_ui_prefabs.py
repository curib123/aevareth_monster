#!/usr/bin/env python3
"""Author additive, presentation-only Unity 6/uGUI prefab assets.

Run after generate_ui_assets.py. Outputs stay in Prefabs/UI/Components;
existing scenes, Data, monster content and inherited prefabs are never touched.
GUIDs and local file IDs are deterministic. Asset references come from the
original-art manifest and the checked-in component .meta files. This exporter is
not a substitute for importing/validating in the project's Unity Editor.

    python tools/ui-art/build_ui_prefabs.py
    python tools/ui-art/build_ui_prefabs.py --validate-only

All Buttons are intentionally disabled and have no persistent callbacks. Hosts
must bind authoritative data and actions before enabling them. Empty portrait
containers deliberately have no generated monster, item or reward placeholder.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
import uuid
from ui_paths import stable_guid, UI_PREFAB_ROOT, UI_THEME_ROOT
from dataclasses import dataclass, field
from pathlib import Path

HERE = Path(__file__).resolve().parent
ROOT = HERE.parent.parent
UI = ROOT / "Assets/_Aevareth_Monster_Realm/Art/UI/Generated"
DEST = ROOT / UI_PREFAB_ROOT
MANIFEST = HERE / "manifest.json"
NAMESPACE = uuid.UUID("bcaac85e-d960-4639-88d9-161cb77973d8")
MARKER = "# Authored by tools/ui-art/build_ui_prefabs.py; presentation-only, Unity import unverified."
HEADER = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n" + MARKER + "\n"
SCRIPTS = {
    "Image": "fe87c0e1cc204ed48ad3b37840f39efc",
    "Button": "4e29b1a8efbd4b44bb3f3716e73f07ff",
    "Text": "5f7201a12d95ffc409449d95f23cf332",
    "AevarethButtonFeedback": "bae4b1b6265240768e53412610c293b0",
    "AevarethProgressBar": "8e18b0e3fb174c889adec7c4402e193e",
    "AevarethModal": "0787712e76df4f3db39813a488250f7f",
}
IVORY = (0.94902, 0.90196, 0.78824, 1)
MUTED = (0.69, 0.75, 0.83, 1)
GOLD = (0.78824, 0.6549, 0.41569, 1)
WHITE = (1, 1, 1, 1)
CHARCOAL = (0.04706, 0.07843, 0.13333, 1)
ASSETS: dict[str, dict] = {}
THEME_REF = "{fileID: 0}"


def guid(path: Path) -> str:
    return stable_guid(NAMESPACE, path.relative_to(ROOT).as_posix())


def fid(value: str) -> int:
    return int(hashlib.sha256(value.encode("utf-8")).hexdigest()[:15], 16) + 1


def ref(value: int) -> str:
    return "{fileID: " + str(value) + "}"


def color(value: tuple) -> str:
    return "{" + ", ".join(f"{k}: {v}" for k, v in zip("rgba", value)) + "}"


def vec(value: tuple, keys: str = "xy") -> str:
    return "{" + ", ".join(f"{k}: {v}" for k, v in zip(keys, value)) + "}"


def sprite(asset_id: str | None) -> str:
    if asset_id is None:
        return ref(0)
    entry = ASSETS[asset_id]
    return f"{{fileID: {entry['spriteFileId']}, guid: {entry['guid']}, type: 3}}"


@dataclass
class Node:
    name: str
    size: tuple = (100, 100)
    pos: tuple = (0, 0)
    amin: tuple = (0.5, 0.5)
    amax: tuple = (0.5, 0.5)
    pivot: tuple = (0.5, 0.5)
    parent: Node | None = None
    children: list[Node] = field(default_factory=list)
    components: list[tuple[str, int, str]] = field(default_factory=list)
    active: bool = True

    @property
    def path(self) -> str:
        return (self.parent.path + "/" if self.parent else "") + self.name

    def id(self, kind: str) -> int:
        return fid(self.path + ":" + kind)

    def add(self, name: str, **kwargs) -> Node:
        child = Node(name, parent=self, **kwargs)
        self.children.append(child)
        return child

    def component(self, name: str, body: str, class_id: int = 114) -> int:
        if any(c[0] == name for c in self.components):
            raise ValueError(f"Duplicate component {name} on {self.path}")
        self.components.append((name, class_id, body))
        return self.id(name)

    def image(self, asset_id: str | None, *, sliced: bool = True,
              tint: tuple = WHITE, raycast: bool = False,
              preserve: bool = False, filled: bool = False) -> int:
        if not any(c[0] == "CanvasRenderer" for c in self.components):
            self.component("CanvasRenderer", "  m_CullTransparentMesh: 1\n", 222)
        return self.component("Image", f"""  m_Material: {{fileID: 0}}
  m_Color: {color(tint)}
  m_RaycastTarget: {int(raycast)}
  m_RaycastPadding: {{x: 0, y: 0, z: 0, w: 0}}
  m_Maskable: 1
  m_OnCullStateChanged:
    m_PersistentCalls:
      m_Calls: []
  m_Sprite: {sprite(asset_id)}
  m_Type: {3 if filled else (1 if sliced and asset_id else 0)}
  m_PreserveAspect: {int(preserve)}
  m_FillCenter: 1
  m_FillMethod: 0
  m_FillAmount: {0 if filled else 1}
  m_FillClockwise: 1
  m_FillOrigin: 0
  m_UseSpriteMesh: 0
  m_PixelsPerUnitMultiplier: 1
""")

    def text(self, value: str, *, size: int = 28, alignment: int = 4,
             tint: tuple = IVORY, bold: bool = False) -> int:
        self.component("CanvasRenderer", "  m_CullTransparentMesh: 1\n", 222)
        return self.component("Text", f"""  m_Material: {{fileID: 0}}
  m_Color: {color(tint)}
  m_RaycastTarget: 0
  m_RaycastPadding: {{x: 0, y: 0, z: 0, w: 0}}
  m_Maskable: 1
  m_OnCullStateChanged:
    m_PersistentCalls:
      m_Calls: []
  m_FontData:
    m_Font: {{fileID: 10102, guid: 0000000000000000e000000000000000, type: 0}}
    m_FontSize: {size}
    m_FontStyle: {int(bold)}
    m_BestFit: 0
    m_MinSize: {size}
    m_MaxSize: {size}
    m_Alignment: {alignment}
    m_AlignByGeometry: 0
    m_RichText: 0
    m_HorizontalOverflow: 0
    m_VerticalOverflow: 0
    m_LineSpacing: 1
  m_Text: {json.dumps(value, ensure_ascii=False)}
""")

    def button(self, target: int, *, style: str = "secondary") -> int:
        component = self.component("Button", f"""  m_Navigation:
    m_Mode: 3
    m_WrapAround: 0
    m_SelectOnUp: {{fileID: 0}}
    m_SelectOnDown: {{fileID: 0}}
    m_SelectOnLeft: {{fileID: 0}}
    m_SelectOnRight: {{fileID: 0}}
  m_Transition: {1 if style in ('primary', 'card') else 2}
  m_Colors:
    m_NormalColor: {{r: 1, g: 1, b: 1, a: 1}}
    m_HighlightedColor: {{r: 1.08, g: 1.08, b: 1.08, a: 1}}
    m_PressedColor: {{r: 0.88, g: 0.88, b: 0.88, a: 1}}
    m_SelectedColor: {{r: 1.2, g: 1.2, b: 1.2, a: 1}}
    m_DisabledColor: {{r: 0.8, g: 0.8, b: 0.8, a: 1}}
    m_ColorMultiplier: 1
    m_FadeDuration: 0.12
  m_SpriteState:
    m_HighlightedSprite: {sprite('button_hover') if style == 'secondary' else ref(0)}
    m_PressedSprite: {sprite('button_pressed') if style == 'secondary' else ref(0)}
    m_SelectedSprite: {sprite('button_selected') if style == 'secondary' else ref(0)}
    m_DisabledSprite: {sprite('button_disabled') if style == 'secondary' else ref(0)}
  m_AnimationTriggers:
    m_NormalTrigger: Normal
    m_HighlightedTrigger: Highlighted
    m_PressedTrigger: Pressed
    m_SelectedTrigger: Selected
    m_DisabledTrigger: Disabled
  m_Interactable: 0
  m_TargetGraphic: {ref(target)}
  m_OnClick:
    m_PersistentCalls:
      m_Calls: []
""")
        self.component("AevarethButtonFeedback", f"  _theme: {THEME_REF}\n  _audio: {{fileID: 0}}\n  _cue: ui_click\n")
        return component

    def group(self, *, visible: bool) -> int:
        return self.component("CanvasGroup", f"""  m_Enabled: 1
  m_Alpha: {int(visible)}
  m_Interactable: {int(visible)}
  m_BlocksRaycasts: {int(visible)}
  m_IgnoreParentGroups: 0
""", 225)


def label(parent: Node, name: str, value: str, *, box: tuple,
          pos: tuple = (0, 0), anchor: tuple = (0.5, 0.5),
          size: int = 28, tint: tuple = IVORY, align: int = 4,
          bold: bool = False) -> Node:
    node = parent.add(name, size=box, pos=pos, amin=anchor, amax=anchor)
    node.text(value, size=size, alignment=align, tint=tint, bold=bold)
    return node


def stretch(parent: Node, name: str, *, inset: tuple = (0, 0), pos: tuple = (0, 0)) -> Node:
    return parent.add(name, amin=(0, 0), amax=(1, 1), size=(-inset[0] * 2, -inset[1] * 2), pos=pos)


def action(parent: Node, name: str, caption: str, *, size: tuple,
           pos: tuple, surface: str = "button_primary", anchor: tuple = (0.5, 0.5)) -> Node:
    node = parent.add(name, size=size, pos=pos, amin=anchor, amax=anchor)
    target = node.image(surface, raycast=True)
    node.button(target, style="primary" if surface == "button_primary" else "secondary")
    stretch(node, "Label", inset=(22, 8)).text(caption, size=28, bold=True,
        tint=CHARCOAL if surface == "button_primary" else IVORY)
    return node


def empty_portrait(parent: Node, name: str, *, box: tuple, pos: tuple) -> Node:
    container = parent.add(name, size=box, pos=pos)
    stretch(container, "Portrait").image(None, sliced=False, tint=(1, 1, 1, 0), preserve=True)
    return container


def make_prefabs() -> list[Node]:
    result = []

    root = Node("AevarethButton", size=(360, 88))
    root.button(root.image("button_primary", raycast=True), style="primary")
    stretch(root, "Label", inset=(24, 8)).text("Action", size=30, bold=True, tint=CHARCOAL)
    result.append(root)

    root = Node("AevarethPanel", size=(860, 720))
    root.image("panel", raycast=True)
    label(root, "Title", "Details", box=(740, 60), pos=(0, -64), anchor=(0.5, 1), size=38, bold=True)
    root.add("Content", amin=(0, 0), amax=(1, 1), size=(-96, -176), pos=(0, -40))
    result.append(root)

    root = Node("AevarethModal", size=(0, 0), amin=(0, 0), amax=(1, 1))
    group = root.group(visible=False)
    stretch(root, "Backdrop").image(None, sliced=False, tint=(0.018, 0.028, 0.05, 0.82), raycast=True)
    dialog = root.add("Dialog", size=(860, 600))
    dialog.image("modal", raycast=True)
    label(dialog, "Title", "Confirm", box=(716, 64), pos=(0, 202), size=40, bold=True)
    label(dialog, "Message", "", box=(716, 220), pos=(0, 28), size=30, align=1)
    action(dialog, "Cancel", "Cancel", size=(330, 88), pos=(-182, -202), surface="button_secondary")
    action(dialog, "Confirm", "Confirm", size=(330, 88), pos=(182, -202))
    root.component("AevarethModal", f"  _group: {ref(group)}\n  _initialFocus: {{fileID: 0}}\n")
    result.append(root)

    root = Node("AevarethSkillCard", size=(360, 460))
    target = root.image("card", raycast=True)
    root.button(target, style="card")
    stretch(root, "Frame", inset=(8, 8)).image("frame_common")
    empty_portrait(root, "SkillArtContainer", box=(144, 144), pos=(0, 108))
    label(root, "Name", "No skill selected", box=(294, 70), pos=(0, -6), size=30, bold=True)
    label(root, "Description", "", box=(284, 112), pos=(0, -104), size=24, tint=MUTED, align=1)
    label(root, "Uses", "", box=(284, 36), pos=(0, -190), size=24, tint=GOLD)
    result.append(root)

    root = Node("AevarethMonsterSlot", size=(320, 380))
    root.button(root.image("slot", raycast=True), style="card")
    empty_portrait(root, "MonsterArtContainer", box=(252, 252), pos=(0, 38))
    label(root, "Name", "Empty slot", box=(264, 48), pos=(0, -115), size=29, bold=True)
    label(root, "Status", "", box=(264, 34), pos=(0, -155), size=23, tint=MUTED)
    result.append(root)

    root = Node("AevarethItemSlot", size=(180, 216))
    root.button(root.image("slot", raycast=True), style="card")
    empty_portrait(root, "ItemArtContainer", box=(116, 116), pos=(0, 24))
    label(root, "Name", "Empty", box=(140, 36), pos=(0, -65), size=24)
    label(root, "Quantity", "", box=(60, 32), pos=(48, 74), size=22, align=5)
    result.append(root)

    root = Node("AevarethQuestCard", size=(820, 260))
    root.image("card", raycast=True)
    label(root, "Title", "No quest selected", box=(704, 52), pos=(0, 76), size=32, align=3, bold=True)
    label(root, "Description", "", box=(704, 76), pos=(0, 6), size=25, align=0, tint=MUTED)
    root.add("RewardContent", size=(400, 48), pos=(-152, -78))
    action(root, "Details", "Details", size=(236, 64), pos=(234, -78), surface="button_secondary")
    result.append(root)

    root = Node("AevarethNotification", size=(780, 156))
    root.image("toast")
    icon = root.add("Icon", size=(64, 64), pos=(-320, 0))
    icon.image("state_notification", sliced=False, preserve=True)
    label(root, "Message", "Notification", box=(570, 48), pos=(38, 26), size=30, align=3, bold=True)
    label(root, "Description", "", box=(570, 44), pos=(38, -28), size=24, align=3, tint=MUTED)
    result.append(root)

    root = Node("AevarethTooltip", size=(460, 240))
    root.image("tooltip")
    label(root, "Title", "Details", box=(380, 48), pos=(0, 66), size=29, align=3, bold=True)
    label(root, "Description", "", box=(380, 112), pos=(0, -24), size=24, align=0, tint=MUTED)
    result.append(root)

    root = Node("AevarethProgressBar", size=(640, 82))
    label(root, "Label", "Progress", box=(460, 36), pos=(-90, 23), size=25, align=3)
    label(root, "Value", "", box=(150, 36), pos=(245, 23), size=25, align=5)
    track = root.add("Track", amin=(0, 0), amax=(1, 0), pivot=(0.5, 0), size=(0, 36), pos=(0, 0))
    track.image("progress_track")
    fill = stretch(track, "Fill", inset=(8, 8)).image("progress_fill", sliced=False, tint=GOLD, filled=True)
    root.component("AevarethProgressBar", f"  _fill: {ref(fill)}\n  _theme: {THEME_REF}\n")
    result.append(root)

    root = Node("AevarethTabs", size=(860, 680))
    root.image("panel", raycast=True)
    bar = root.add("TabBar", size=(780, 88), pos=(0, -76), amin=(0.5, 1), amax=(0.5, 1))
    for index, caption in enumerate(("Overview", "Details", "More")):
        action(bar, "Tab" + str(index + 1), caption, size=(248, 80), pos=((index - 1) * 262, 0),
               surface="button_selected" if index == 0 else "button_secondary")
    root.add("PageContent", amin=(0, 0), amax=(1, 1), size=(-96, -188), pos=(0, -46))
    result.append(root)

    root = Node("AevarethScreenTransition", size=(0, 0), amin=(0, 0), amax=(1, 1))
    root.group(visible=False)
    root.image(None, sliced=False, tint=(0.025, 0.045, 0.08, 1), raycast=True)
    root.add("Emblem", size=(160, 160), pos=(0, 28)).image("brand_emblem", sliced=False, preserve=True)
    label(root, "Status", "", box=(720, 80), pos=(0, -112), size=32)
    result.append(root)
    return result


def common(node: Node) -> str:
    return f"""  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  m_GameObject: {ref(node.id('GameObject'))}
"""


def render_node(node: Node) -> str:
    components = ["RectTransform"] + [entry[0] for entry in node.components]
    out = f"""--- !u!1 &{node.id('GameObject')}
GameObject:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {{fileID: 0}}
  m_PrefabInstance: {{fileID: 0}}
  m_PrefabAsset: {{fileID: 0}}
  serializedVersion: 6
  m_Component:
"""
    out += "".join(f"  - component: {ref(node.id(name))}\n" for name in components)
    out += f"""  m_Layer: 5
  m_Name: {node.name}
  m_TagString: Untagged
  m_Icon: {{fileID: 0}}
  m_NavMeshLayer: 0
  m_StaticEditorFlags: 0
  m_IsActive: {int(node.active)}
--- !u!224 &{node.id('RectTransform')}
RectTransform:
{common(node)}  m_LocalRotation: {{x: 0, y: 0, z: 0, w: 1}}
  m_LocalPosition: {{x: 0, y: 0, z: 0}}
  m_LocalScale: {{x: 1, y: 1, z: 1}}
  m_ConstrainProportionsScale: 0
"""
    out += "  m_Children:\n" + "".join(f"  - {ref(child.id('RectTransform'))}\n" for child in node.children) if node.children else "  m_Children: []\n"
    out += f"""  m_Father: {ref(node.parent.id('RectTransform') if node.parent else 0)}
  m_LocalEulerAnglesHint: {{x: 0, y: 0, z: 0}}
  m_AnchorMin: {vec(node.amin)}
  m_AnchorMax: {vec(node.amax)}
  m_AnchoredPosition: {vec(node.pos)}
  m_SizeDelta: {vec(node.size)}
  m_Pivot: {vec(node.pivot)}
"""
    for name, class_id, body in node.components:
        kind = "MonoBehaviour" if class_id == 114 else name
        out += f"--- !u!{class_id} &{node.id(name)}\n{kind}:\n" + common(node)
        if class_id == 114:
            identifier = "UnityEngine.UI::UnityEngine.UI." + name if name in ("Image", "Button", "Text") else "Aevareth.Runtime::Aevareth.UI." + name
            out += f"""  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {{fileID: 11500000, guid: {SCRIPTS[name]}, type: 3}}
  m_Name:
  m_EditorClassIdentifier: {identifier}
"""
        out += body
    return out + "".join(render_node(child) for child in node.children)


def metadata(path: Path, folder: bool = False) -> str:
    return f"fileFormatVersion: 2\nguid: {guid(path)}\n" + ("folderAsset: yes\nDefaultImporter:\n" if folder else "PrefabImporter:\n") + "  externalObjects: {}\n  userData: Aevareth.UiPrefab.v1\n  assetBundleName:\n  assetBundleVariant:\n"


def validate_yaml(text: str, prefab_name: str) -> None:
    ids = re.findall(r"^--- !u!\d+ &(\d+)$", text, re.MULTILINE)
    if len(ids) != len(set(ids)):
        raise ValueError(f"{prefab_name}: duplicated local file ID")
    local_ids = set(ids)
    for match in re.finditer(r"\{fileID: (\d+)\}", text):
        if match[1] != "0" and match[1] not in local_ids:
            raise ValueError(f"{prefab_name}: unresolved local reference {match[1]}")
    if "m_Calls: []" not in text and "UnityEngine.UI.Button" in text:
        raise ValueError(f"{prefab_name}: missing explicit empty callbacks")
    if "  m_Interactable: 1" in text:
        raise ValueError(f"{prefab_name}: reusable shells must be unbound/disabled by default")
    if "_Aevareth_Monster_Realm/Art/Monsters" in text:
        raise ValueError(f"{prefab_name}: empty presentation shells must not reference monster artwork")


def write_owned(path: Path, value: str, validate_only: bool) -> None:
    if validate_only:
        if not path.exists() or path.read_text(encoding="utf-8") != value:
            raise ValueError(f"Generated asset differs or is missing: {path.relative_to(ROOT)}")
        return
    if path.exists():
        existing = path.read_text(encoding="utf-8")
        if MARKER not in existing and "userData: Aevareth.UiPrefab.v1" not in existing:
            raise ValueError(f"Refusing to overwrite an asset not owned by this generator: {path}")
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(value, encoding="utf-8")


def main() -> None:
    global ASSETS, THEME_REF
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--validate-only", action="store_true")
    parser.add_argument("--theme-path", default="Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/AevarethUiTheme.asset")
    args = parser.parse_args()
    manifest = json.loads(MANIFEST.read_text(encoding="utf-8"))
    ASSETS = {entry["id"]: entry for entry in manifest["assets"]}
    for entry in ASSETS.values():
        path = ROOT / entry["path"]
        if not path.is_relative_to(UI) or not path.exists():
            raise ValueError(f"Sprite outside generated UI folder or missing: {path}")
        meta = path.with_suffix(path.suffix + ".meta").read_text(encoding="utf-8")
        if f"guid: {entry['guid']}" not in meta:
            raise ValueError(f"Manifest/meta GUID mismatch: {path}")
    theme = ROOT / args.theme_path
    if not theme.is_relative_to(ROOT / UI_THEME_ROOT):
        raise ValueError("Theme must live within the shared UI Resources folder")
    theme_meta = theme.with_suffix(theme.suffix + ".meta")
    if not theme.exists() or not theme_meta.exists():
        raise ValueError(f"Theme asset must exist before prefabs are authored: {theme.relative_to(ROOT)}")
    theme_guid = re.search(r"^guid: ([0-9a-f]{32})$", theme_meta.read_text(encoding="utf-8"), re.MULTILINE)
    if not theme_guid:
        raise ValueError("Theme .meta has no valid GUID")
    THEME_REF = f"{{fileID: 11400000, guid: {theme_guid[1]}, type: 2}}"
    for name, expected in SCRIPTS.items():
        if not name.startswith("Aevareth"):
            continue
        meta = ROOT / f"Assets/_Aevareth_Monster_Realm/Runtime/UI/Theme/{name}.cs.meta"
        if not meta.exists() or f"guid: {expected}" not in meta.read_text(encoding="utf-8"):
            raise ValueError(f"Runtime component GUID not available: {meta.relative_to(ROOT)}")
    write_owned(DEST.with_suffix(".meta"), metadata(DEST, folder=True), args.validate_only)
    total = 0
    for root in make_prefabs():
        path = DEST / (root.name + ".prefab")
        content = HEADER + render_node(root)
        validate_yaml(content, root.name)
        write_owned(path, content, args.validate_only)
        write_owned(path.with_suffix(".prefab.meta"), metadata(path), args.validate_only)
        total += 1
    print(f"{'Validated' if args.validate_only else 'Authored'} {total} deterministic uGUI prefab files. Unity import and runtime validation remain unverified.")


if __name__ == "__main__":
    main()
