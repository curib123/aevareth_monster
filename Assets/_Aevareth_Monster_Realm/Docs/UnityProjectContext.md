# Unity Project Context

<!-- unity-onboarding:generated:start -->

Analyzed 2026-10-15 against commit `36e5205` and the current Home navigation correction.
Project root: `C:/Users/studi/aevareth_monster`.

## Environment and conventions

- Unity 6000.5.6f1; URP, uGUI 2.5.0, Input System 1.20.0, and Unity Test Framework 1.7.0.
- Input System is the active input backend (`activeInputHandler: 1`). The existing UI action map is in `Assets/Settings/InputSystem_Actions.inputactions`.
- First-party assets live in `Assets/_Aevareth_Monster_Realm`. Runtime namespaces use `Aevareth.Core` and `Aevareth.UI`; serialized private fields use `_camelCase`.
- `Aevareth.Runtime` owns startup lifecycle, journey profiles, and UI. `Aevareth.Editor` references runtime, uGUI, Input System, and URP to author assets. EditMode tests cover profile persistence; PlayMode tests reference uGUI and Input System to exercise scenes and input.
- No Unity MCP provider is configured or callable in this session. Validation uses the installed Unity executable and isolated project copies.
- Existing gameplay scene folders are scaffolds. Journey-choice saving is implemented; networking and combat systems were not found in this project.

## Startup flow

Enabled build scenes, in order:

1. `Scenes/Bootstrap/Bootstrap.unity`
2. `Scenes/Onboarding/Onboarding.unity`
3. `Scenes/Character Creation/Character Creation.unity`
4. `Scenes/Starter Selection/Starter Selection.unity`
5. `Scenes/Home/Home.unity`
6. `Scenes/Main Menu/Main Menu.unity`
7. `Assets/Scenes/SampleScene.unity`

The first six paths are relative to `Assets/_Aevareth_Monster_Realm`.

`BootstrapController` instantiates `Prefabs/Core/AppRoot.prefab` when needed and opens Onboarding asynchronously. `AppRoot` persists across scenes and rejects duplicates. The Onboarding screen uses supplied artwork, portrait safe-area layout, and Input System UI actions. Begin Your Journey opens Character Creation for a new profile, or Starter Selection when a character has already been chosen. A complete saved profile displays Continue and opens Home. Navigation locks repeated activation during loading.

Character Creation offers Wanderer (`wanderer`) and Wayfarer (`wayfarer`). Starter Selection offers Leafkit, Aquafin, and Flampio using new selection illustrations based on their existing first-form designs. `ChoiceSelectionScreen` owns selection, highlighting, confirmation, and Back; `ChoiceSelectionLayout` owns portrait composition and safe-area layout. Draft choices survive back navigation. Confirming the starter saves both choices before opening Home.

## Portrait art and UI

- The user explicitly requires upright portrait only. Unity-authored Player Settings use `UIOrientation.Portrait` (serialized `defaultScreenOrientation: 0`); upside-down portrait and both landscape autorotation flags are disabled.
- Selection UI uses a midnight-blue, ivory, and champagne-gold theme, engraved sprite frames, elemental accents, Cinzel headings, and native ivory confirmation controls. The opening screen shares these controls and typography while retaining its supplied cover and Crystal Emblem.
- Seven generated PNGs live in `Art/UI/Selection/Enhanced`: the realm backdrop, two adventurers, three starters, and an ornamental frame. Original monster art and earlier selection images were retained. `generation-provenance.json` records prompts, references, and SHA256 hashes; no raster post-processing was used.
- Cinzel is bundled unmodified with its SIL Open Font License in `Enhanced/Fonts/OFL.txt`; the provenance document records the Google Fonts source.
- Layouts fit standard portrait phones (1080 x 1920), tall phones (1080 x 2400), and portrait tablets (1536 x 2048). Wide Editor views retain a centered portrait composition. Safe-area handling remains enabled; decorative graphics do not intercept pointer input.

`JourneyProfile` validates known IDs and schema version 1. `JourneyProfileStore` saves `journey-profile.json` under `Application.persistentDataPath` through a temporary file, retains the previous document in a uniquely named backup, and replaces the destination atomically where supported. Invalid, unsupported-version, or unknown-ID data loads an unselected profile without deleting its source.

Home now presents the selected adventurer and companion with their names and portraits. `HomeScreen` reads the current journey without modifying the save. Edit Party opens Character Creation with the existing choices, and Return to Title opens Onboarding; Continue returns to Home for a completed saved profile. `HomeLayout` fits this destination to the portrait safe area. This replaces the empty destination that made a successful button click appear to fail. Main Menu remains an empty scaffold; neither destination has combat or exploration content yet.

## Authoring and validation

`Aevareth.Editor.JourneySceneBuilder.BuildAndRender` invokes `StartupSceneBuilder.Build`, applies portrait-only Player Settings, then authors Character Creation, Starter Selection, and Home. It renders opening-screen previews and standard/tall/tablet portrait selection previews, plus wide Editor fallback previews. `HomeSceneBuilder.BuildAndRender` authors only Home and renders its four matching preview formats. Startup authoring configures the prefab, Bootstrap, Onboarding, sprite imports, readability gradient, and build-scene entries. Run builders in an isolated validation project; they can rewrite authored scenes. There is no automatic import initializer. Set `AEVARETH_PREVIEW_DIR` to a directory outside Assets to export previews.

Profile validation earlier on 2026-10-14 passed 18 `Aevareth.Tests.EditMode.JourneyProfileStoreTests` cases. Fresh validation after the portrait art/UI changes passed all 10 `Aevareth.Tests.PlayMode.StartupFlowTests` tests. Coverage includes startup/reentry, duplicate rejection, repeated activation, virtual mouse selection through raycasting, keyboard navigation/Submit, draft/back navigation, save/reload/Continue, and incomplete-profile resume. Input tests restore settings and virtual devices. The isolated project's distinct company/product names separate test saves from the user's project; `JourneyProfileFileScope` additionally preserves and restores saves at the test path.

Selection previews at standard/tall/tablet portrait sizes and wide Editor fallback were visually inspected. The opening-screen portrait preview was also inspected. Visual iteration corrected the native opening button's height and kept character selection labels clear of engraved frame borders. Native device safe areas, controller input, and a target player build were not exercised.

Current art/UI evidence is stored outside Assets in `Logs/ArtEnhancement/2026-10-14-portrait/`: final PlayMode XML, Unity generation/test logs, previews, generated-art requests and alpha inspection, original-file backups, portrait-setting verification, and an applied-asset receipt. The earlier profile/journey evidence remains in `Logs/JourneyValidation/2026-10-14-continuation/`. Logs are Git-ignored. Three authored scenes and the Enhanced art/font package were applied; only the portrait orientation fields changed in Player Settings. Scene GUIDs, Bootstrap, Home, original monster assets, and existing project identity settings were preserved.

Home navigation validation on 2026-10-15 passed all 18 EditMode and 12 PlayMode tests in the isolated project. A pointer regression first reproduced the missing Home canvas against the original empty scene, then passed after the correction. Coverage now verifies visible saved-party names, Continue to Home, Edit Party through both selections back to Home, and Return to Title followed by Continue. Four Home preview sizes were visually inspected. The validated Home scene was applied with its existing GUID; the user's save hash remained unchanged. Baseline failure, final XML results, authoring/test logs, original Home backup, previews, and application receipt are in `Logs/ButtonNavigation/2026-10-15/`. No target player build or physical-device test was performed for this correction.

Validation uses Unity 6000.5.6f1 with the following test arguments (one platform/filter pair per run):

```text
-batchmode -projectPath <isolated-project> -runTests
-testPlatform EditMode -testFilter Aevareth.Tests.EditMode.JourneyProfileStoreTests
# or: -testPlatform PlayMode -testFilter Aevareth.Tests.PlayMode.StartupFlowTests
-testResults <output.xml> -logFile <editor.log>
```

Sources inspected: ProjectVersion, package manifests, Graphics/Quality/Player/EditorBuild settings, assembly definitions, startup/profile/selection runtime scripts, scene builders, authored scenes/prefab, import metadata, and EditMode/PlayMode tests.

<!-- unity-onboarding:generated:end -->
