"""Current UI locations and the original path identity used for stable Unity GUIDs."""
import uuid


GAME_ROOT = "Assets/_Aevareth_Monster_Realm"
LEGACY_UI_ROOT = "Assets/_Aevareth/Content/UI"
PREVIOUS_UI_ROOT = GAME_ROOT + "/Content/UI"
UI_ART_ROOT = GAME_ROOT + "/Art/UI/Generated"
UI_AUDIO_ROOT = GAME_ROOT + "/Audio/UI"
UI_PREFAB_ROOT = GAME_ROOT + "/Prefabs/UI/Components"
UI_THEME_ROOT = GAME_ROOT + "/Resources/Aevareth/UI"
THEME_PATH = UI_THEME_ROOT + "/AevarethUiTheme.asset"
UI_ROOT = UI_ART_ROOT
RETIRED_UI_METADATA = frozenset({
    "Assets/_Aevareth/Content.meta", GAME_ROOT + "/Content.meta",
    GAME_ROOT + "/Art/UI/Fantasy.meta", GAME_ROOT + "/Art/UI/Skills.meta",
    *(root + suffix for root in (LEGACY_UI_ROOT, PREVIOUS_UI_ROOT)
      for suffix in ("/Theme.meta", "/Theme/Resources.meta", "/Theme/Resources/Aevareth.meta")),
})


def _under(relative: str, root: str) -> bool:
    return relative in (root, root + ".meta") or relative.startswith(root + "/")


def relocated_asset_path(relative: str) -> str:
    """Resolve original migration-map destinations without changing that inventory."""
    if relative in RETIRED_UI_METADATA:
        return relative
    for root in (LEGACY_UI_ROOT, PREVIOUS_UI_ROOT):
        for source, target in ((root + "/Theme/Resources/Aevareth/UI", UI_THEME_ROOT),
                               (root + "/Audio", UI_AUDIO_ROOT),
                               (root + "/Prefabs", UI_PREFAB_ROOT), (root, UI_ART_ROOT)):
            if _under(relative, source):
                return target + relative[len(source):]
    return relative


def legacy_identity_path(relative: str) -> str:
    """Moving files must not change UUID5 inputs when an asset is regenerated."""
    relative = relocated_asset_path(relative)
    for current, original in ((UI_THEME_ROOT, LEGACY_UI_ROOT + "/Theme/Resources/Aevareth/UI"),
                              (UI_AUDIO_ROOT, LEGACY_UI_ROOT + "/Audio"),
                              (UI_PREFAB_ROOT, LEGACY_UI_ROOT + "/Prefabs"), (UI_ART_ROOT, LEGACY_UI_ROOT)):
        if _under(relative, current):
            return original + relative[len(current):]
    return relative


def stable_guid(namespace: uuid.UUID, relative: str) -> str:
    return uuid.uuid5(namespace, legacy_identity_path(relative)).hex
