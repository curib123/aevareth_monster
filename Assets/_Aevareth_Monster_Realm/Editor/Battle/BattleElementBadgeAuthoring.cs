using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Explicit additive authoring for the existing battle identity badges.</summary>
    public static class BattleElementBadgeAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";

        [MenuItem("Tools/Aevareth/Battle/Unify Item Bag Artwork")]
        public static void UnifyItemBagArtwork()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            const string artPath = "Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Icons/Navigation/header_inventory.png";
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(artPath);
            if (sprite == null) throw new InvalidOperationException("The shared inventory artwork is missing.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var button = screen.GetComponentsInChildren<Button>(true).Single(item => item.name == "BattleItemsButton");
                var icon = button.transform.Find("Action Artwork")?.GetComponent<Image>();
                if (icon == null || icon.raycastTarget) throw new InvalidOperationException("The saved battle item artwork socket is missing.");
                icon.sprite = sprite; icon.color = Color.white; icon.preserveAspect = true;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save battle artwork.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void RequireLegacyHealth(SerializedObject data)
        {
            if (data.FindProperty("_enemyHealthPanel").objectReferenceValue != null ||
                data.FindProperty("_playerHealthPanel").objectReferenceValue != null)
                throw new InvalidOperationException("Battle uses the shared MonsterHealthPanel prefab. Edit that prefab instead of the legacy battle health controls.");
        }

        [MenuItem("Tools/Aevareth/Battle/Arrange Compact Battle Controls")]
        public static void ArrangeCompactBattleControls()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            const string art = "Assets/_Aevareth_Monster_Realm/Art/UI/";
            var theme = CommerceUiTheme.Load();
            var sprites = new[] {
                AssetDatabase.LoadAssetAtPath<Sprite>(art + "Generated/Icons/Navigation/header_inventory.png"),
                AssetDatabase.LoadAssetAtPath<Sprite>(art + "Battle/battle_action_retreat_icon.png"),
                AssetDatabase.LoadAssetAtPath<Sprite>(art + "Battle/battle_action_switch_icon.png") };
            if (theme == null || theme.Circle == null || sprites.Any(sprite => sprite == null))
                throw new InvalidOperationException("The shared circle or battle action artwork is missing.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var content = screen.transform.Find("Portrait Content") as RectTransform;
                var stage = screen.GetComponent<BattleStageLayout>();
                var view = screen.GetComponent<GildedBattleView>();
                var panel = screen.GetComponentInChildren<BattleSkillPanel>(true);
                if (content == null || stage == null || view == null || panel == null)
                    throw new InvalidOperationException("The existing battle layout owners are required.");
                var actions = new[] { "BattleItemsButton", "BattleRetreatButton", "BattleSwitchButton" }
                    .Select(name => content.Find(name)?.GetComponent<Button>()).ToArray();
                if (actions.Any(button => button == null)) throw new InvalidOperationException("The three existing battle actions are required.");
                var capture = content.Find("BattleCaptureButton");
                if (capture != null)
                {
                    foreach (var owner in new UnityEngine.Object[] { screen, panel, view })
                    {
                        var data = new SerializedObject(owner);
                        var field = data.FindProperty(owner == view ? "_capture" : "_captureButton");
                        if (field != null && field.objectReferenceValue != null &&
                            field.objectReferenceValue != capture.GetComponent<Button>())
                            throw new InvalidOperationException("Unexpected capture reference on " + owner.name);
                        if (field != null) { field.objectReferenceValue = null; data.ApplyModifiedPropertiesWithoutUndo(); }
                    }
                    foreach (var component in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true)))
                    {
                        if (component == null || component.transform.IsChildOf(capture)) continue;
                        var serialized = new SerializedObject(component);
                        var property = serialized.GetIterator();
                        bool changed = false;
                        while (property.Next(true))
                        {
                            if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                            var target = property.objectReferenceValue;
                            var transform = target is GameObject go ? go.transform : (target as Component)?.transform;
                            if (transform == null || !transform.IsChildOf(capture)) continue;
                            if (!(component is Button) || !property.propertyPath.StartsWith("m_Navigation.", StringComparison.Ordinal))
                                throw new InvalidOperationException(component.name + " still references Capture via " + property.propertyPath);
                            property.objectReferenceValue = null; changed = true;
                        }
                        if (changed) serialized.ApplyModifiedPropertiesWithoutUndo();
                    }
                    UnityEngine.Object.DestroyImmediate(capture.gameObject);
                }
                for (int i = 0; i < actions.Length; i++) AuthorCircularAction(scene, actions[i], theme.Circle, sprites[i]);
                var panelData = new SerializedObject(panel);
                panelData.FindProperty("_itemButton").objectReferenceValue = actions[0];
                panelData.FindProperty("_closeButton").objectReferenceValue = actions[1];
                panelData.FindProperty("_switchButton").objectReferenceValue = actions[2];
                panelData.ApplyModifiedPropertiesWithoutUndo();
                var stageData = new SerializedObject(stage);
                stageData.FindProperty("_nameOffset").floatValue = 10f;
                stageData.FindProperty("_nameWidth").floatValue = 360f;
                stageData.FindProperty("_healthBarOffset").floatValue = -45f;
                stageData.FindProperty("_healthBarWidth").floatValue = 250f;
                stageData.FindProperty("_healthCountOffset").floatValue = 161f;
                stageData.FindProperty("_healthCountWidth").floatValue = 150f;
                stageData.FindProperty("_playerHealthCenterOffset").floatValue = -95f;
                stageData.FindProperty("_playerNameY").floatValue = 530f;
                stageData.FindProperty("_playerBarY").floatValue = 480f;
                stageData.FindProperty("_actionY").floatValue = 505f;
                stageData.FindProperty("_actionDiameter").floatValue = 120f;
                stageData.FindProperty("_itemOffset").floatValue = -450f;
                stageData.FindProperty("_retreatOffset").floatValue = 250f;
                stageData.FindProperty("_switchOffset").floatValue = 390f;
                stageData.FindProperty("_skillGridY").floatValue = 212f;
                stageData.FindProperty("_skillCardHeight").floatValue = 190f;
                stageData.ApplyModifiedPropertiesWithoutUndo();
                var viewData = new SerializedObject(view);
                viewData.FindProperty("_healthPlateWidth").floatValue = 550f;
                viewData.FindProperty("_healthPlateVerticalPadding").floatValue = 50f;
                viewData.FindProperty("_playerPlateCenterOffset").floatValue = -95f;
                viewData.ApplyModifiedPropertiesWithoutUndo();
                stage.RefreshItemDrawerLayout();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the battle layout.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void AuthorCircularAction(Scene scene, Button button, Sprite circle, Sprite icon)
        {
            var oldChildren = button.transform.Cast<Transform>()
                .Where(child => child.name != "Action Disc" && child.name != "Action Artwork").ToArray();
            foreach (var component in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true)))
            {
                if (component == null || oldChildren.Any(child => component.transform.IsChildOf(child))) continue;
                var property = new SerializedObject(component).GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                    var target = property.objectReferenceValue;
                    var transform = target is GameObject go ? go.transform : (target as Component)?.transform;
                    if (transform != null && oldChildren.Any(child => transform.IsChildOf(child)))
                        throw new InvalidOperationException(component.name + " still references an old action graphic via " + property.propertyPath);
                }
            }
            foreach (var child in oldChildren) UnityEngine.Object.DestroyImmediate(child.gameObject);
            var face = button.GetComponent<Image>();
            face.sprite = circle; face.overrideSprite = null; face.type = Image.Type.Simple;
            face.color = new Color(.84f, .67f, .36f, 1f); face.raycastTarget = true;
            button.targetGraphic = face; button.transition = Selectable.Transition.ColorTint; button.spriteState = default;
            var disk = button.transform.Find("Action Disc")?.GetComponent<Image>();
            if (disk == null) disk = new GameObject("Action Disc", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
            disk.transform.SetParent(button.transform, false); disk.gameObject.layer = button.gameObject.layer; disk.gameObject.SetActive(true);
            CommerceUi.Region(disk.rectTransform, .055f, .055f, .945f, .945f);
            disk.sprite = circle; disk.type = Image.Type.Simple; disk.color = new Color(.045f, .19f, .18f, 1f); disk.raycastTarget = false;
            var glyph = button.transform.Find("Action Artwork")?.GetComponent<Image>();
            if (glyph == null) glyph = new GameObject("Action Artwork", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
            glyph.transform.SetParent(button.transform, false); glyph.gameObject.layer = button.gameObject.layer; glyph.gameObject.SetActive(true);
            CommerceUi.Region(glyph.rectTransform, .12f, .12f, .88f, .88f);
            glyph.sprite = icon; glyph.preserveAspect = true; glyph.color = Color.white; glyph.raycastTarget = false;
        }

        public static void RenderPreview()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string session=Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION");
            string output=Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if(string.IsNullOrEmpty(session)||string.IsNullOrEmpty(output)||
               Path.GetFullPath(output).StartsWith(Application.dataPath,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("A scoped test session and preview output outside Assets are required.");
            Directory.CreateDirectory(output);
            var previous=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
                var screen=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var canvas=screen.GetComponent<Canvas>();
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
                var enemy=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
                var player=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/flampio.asset");
                if(canvas==null||canvas.worldCamera==null||map==null||enemy==null||player==null)
                    throw new InvalidOperationException("The battle preview references are incomplete.");
                screen.PreviewBattle(map,enemy,player,true);
                var layout=screen.GetComponent<BattleStageLayout>();
                foreach (var size in new[] { new Vector2Int(540,960), new Vector2Int(540,1200), new Vector2Int(660,880) })
                    StartupSceneBuilder.RenderPreview(canvas,canvas.worldCamera,size.x,size.y,
                        Path.Combine(output,"battle-"+size.x+"x"+size.y+".png"),
                        layout!=null?new Action(layout.RefreshItemDrawerLayout):null);
            }
            finally
            {
                if(previous.Any(item=>item.isLoaded&&!string.IsNullOrEmpty(item.path)))EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            }
        }

        [MenuItem("Tools/Aevareth/Project/Author Battle Element Badges")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var sprites = Elements.All.Select(element => FantasyUiStyle.Sprite("Elements/element_" +
                (element == MapElement.Grass ? "land" : element.ToString().ToLowerInvariant()) + ".png")).ToArray();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data = new SerializedObject(screen);
                RequireLegacyHealth(data);
                var enemyName = (Text)data.FindProperty("_enemyName").objectReferenceValue;
                var playerName = (Text)data.FindProperty("_playerName").objectReferenceValue;
                if (enemyName == null || playerName == null) throw new InvalidOperationException("The authored battle name labels are missing.");
                ValidateExisting(enemyName.transform, "Enemy Element Badge");
                ValidateExisting(playerName.transform, "Player Element Badge");
                data.FindProperty("_enemyElementIcon").objectReferenceValue = Badge(enemyName.transform, "Enemy Element Badge");
                data.FindProperty("_playerElementIcon").objectReferenceValue = Badge(playerName.transform, "Player Element Badge");
                var icons = data.FindProperty("_monsterElementIcons");
                icons.arraySize = sprites.Length;
                for (int i = 0; i < sprites.Length; i++) icons.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
                data.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the battle scene.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Aevareth/Project/Author Compact Battle Health Panels")]
        public static void AuthorCompactBattleHealthPanels()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene=SceneManager.GetSceneByPath(ScenePath);
            bool opened=!scene.IsValid()||!scene.isLoaded;
            if(opened)scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data=new SerializedObject(screen);
                RequireLegacyHealth(data);
                var stage=screen.GetComponent<BattleStageLayout>();
                var view=screen.GetComponent<GildedBattleView>();
                var content=screen.transform.Find("Portrait Content") as RectTransform;
                var names=new[]{"_enemyName","_playerName"}.Select(field=>data.FindProperty(field).objectReferenceValue as Text).ToArray();
                var icons=new[]{"_enemyElementIcon","_playerElementIcon"}.Select(field=>data.FindProperty(field).objectReferenceValue as Image).ToArray();
                if(stage==null||view==null||content==null||content.rect.width<=0f||content.rect.height<=0f||
                    names.Any(name=>name==null)||icons.Any(icon=>icon==null)||
                    icons.Where((icon,index)=>icon.transform.parent!=names[index].transform).Any())
                    throw new InvalidOperationException("The existing battle names, badges, and layout bindings are required.");
                foreach(var name in names)name.alignment=TextAnchor.MiddleLeft;
                stage.RefreshIdentityLayout();
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save the compact battle health panels.");
            }
            finally{if(opened&&scene.IsValid()&&scene.isLoaded)EditorSceneManager.CloseScene(scene,true);}
        }

        [MenuItem("Tools/Aevareth/Battle/Author Health Element Sockets")]
        public static void AuthorHealthElementSockets()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var theme = CommerceUiTheme.Load();
            if (theme == null || theme.Circle == null) throw new InvalidOperationException("The shared circular artwork is missing.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data = new SerializedObject(screen);
                RequireLegacyHealth(data);
                var icons = new[] { "_enemyElementIcon", "_playerElementIcon" }
                    .Select(field => data.FindProperty(field).objectReferenceValue as Image).ToArray();
                var names = new[] { "Enemy Element Socket", "Player Element Socket" };
                if (icons.Any(icon => icon == null || icon.transform.parent == null || icon.GetComponent<AspectRatioFitter>() == null))
                    throw new InvalidOperationException("The existing battle element icons are incomplete.");
                for (int i = 0; i < icons.Length; i++)
                {
                    var existing = icons[i].transform.parent.Find(names[i]);
                    if (existing != null && (existing.GetComponent<Image>() == null || existing.GetComponent<AspectRatioFitter>() == null))
                        throw new InvalidOperationException("The existing element socket is incomplete: " + names[i]);
                }
                for (int i = 0; i < icons.Length; i++)
                {
                    var icon = icons[i];
                    var existing = icon.transform.parent.Find(names[i]);
                    var socket = existing != null ? existing.GetComponent<Image>() :
                        new GameObject(names[i], typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(AspectRatioFitter)).GetComponent<Image>();
                    socket.transform.SetParent(icon.transform.parent, false);
                    socket.transform.SetAsFirstSibling();
                    socket.gameObject.layer = icon.gameObject.layer;
                    socket.gameObject.SetActive(true); socket.enabled = true;
                    var source = icon.rectTransform;
                    var rect = socket.rectTransform;
                    rect.anchorMin = source.anchorMin; rect.anchorMax = source.anchorMax; rect.pivot = source.pivot;
                    rect.anchoredPosition = source.anchoredPosition; rect.sizeDelta = source.sizeDelta;
                    rect.localRotation = source.localRotation; rect.localScale = source.localScale;
                    var sourceAspect = icon.GetComponent<AspectRatioFitter>();
                    var aspect = socket.GetComponent<AspectRatioFitter>();
                    aspect.aspectMode = sourceAspect.aspectMode; aspect.aspectRatio = sourceAspect.aspectRatio;
                    socket.sprite = theme.Circle; socket.type = Image.Type.Simple;
                    socket.color = new Color(.84f, .67f, .36f, 1f); socket.raycastTarget = false;
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the battle element sockets.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Aevareth/Project/Restore Battle Action Labels")]
        public static void RestoreUnrelatedActionLabels()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene=SceneManager.GetSceneByPath(ScenePath);
            bool opened=!scene.IsValid()||!scene.isLoaded;
            if(opened)scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
            try
            {
                var transforms=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<Transform>(true));
                if (!transforms.Any(item => item.name == "BattleCaptureButton")) return;
                var labels=new[]{"BattleCaptureButton","BattleRetreatButton"}.Select(name=>
                    transforms.Single(item=>item.name==name).Find("Label") as RectTransform).ToArray();
                if(labels.Any(label=>label==null||label.anchorMin!=Vector2.zero||label.anchorMax!=Vector2.zero||
                    label.anchoredPosition!=new Vector2(158f,66f)||label.sizeDelta!=new Vector2(288f,112f)))
                    throw new InvalidOperationException("The battle labels do not match the known authoring normalization; no repair was applied.");
                foreach(var label in labels)
                {
                    label.anchorMin=new Vector2(.24f,.12f);label.anchorMax=new Vector2(.96f,.88f);
                    label.anchoredPosition=Vector2.zero;label.sizeDelta=Vector2.zero;
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save the battle scene.");
            }
            finally {if(opened&&scene.IsValid()&&scene.isLoaded)EditorSceneManager.CloseScene(scene,true);}
        }

        [MenuItem("Tools/Aevareth/Project/Remove Extra Battle Skill Frames")]
        public static void RemoveBattleSkillFrames()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var theme=CommerceUiTheme.Load();
            if(theme==null||theme.Border==null)throw new InvalidOperationException("The authored paper border is missing.");
            var scene=SceneManager.GetSceneByPath(ScenePath);
            bool opened=!scene.IsValid()||!scene.isLoaded;
            if(opened)scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var cards=screen.GetComponentsInChildren<BattleSkillCardView>(true);
                if(cards.Length!=4||cards.Any(card=>card.GetComponent<Button>()==null||card.GetComponent<SkillCardPanel>()==null))
                    throw new InvalidOperationException("The four existing Battle skill cards are required.");
                var frames=cards.Select(card=>card.transform.Find("Battle Skill Frame")).ToArray();
                if(frames.All(frame=>frame==null))return;
                if(frames.Any(frame=>frame==null))
                    throw new InvalidOperationException("Battle skill frames differ from the expected four; preserve the scene for review.");
                for(int i=0;i<cards.Length;i++)
                {
                    var card=cards[i];var frame=frames[i];var image=frame.GetComponent<Image>();
                    var face=card.GetComponent<Image>();var button=card.GetComponent<Button>();
                    var panel=new SerializedObject(card.GetComponent<SkillCardPanel>());
                    if(frame.childCount!=0||image==null||image.sprite!=theme.Border||image.type!=Image.Type.Sliced||
                        image.fillCenter||image.raycastTarget||face==null||button.targetGraphic!=face||
                        panel.FindProperty("_referenceFace").objectReferenceValue!=face)
                        throw new InvalidOperationException("The battle skill frame or elemental face differs from the expected layout: "+card.name);
                }
                foreach(var component in scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonoBehaviour>(true)))
                {
                    if(component==null||frames.Any(frame=>component.transform.IsChildOf(frame)))continue;
                    var property=new SerializedObject(component).GetIterator();
                    while(property.Next(true))
                    {
                        if(property.propertyType!=SerializedPropertyType.ObjectReference)continue;
                        var target=property.objectReferenceValue;
                        var transform=target is GameObject go?go.transform:(target as Component)?.transform;
                        if(transform!=null&&frames.Any(frame=>transform.IsChildOf(frame)))
                            throw new InvalidOperationException(component.name+" still references an extra battle skill frame via "+property.propertyPath);
                    }
                }
                foreach(var frame in frames)Undo.DestroyObjectImmediate(frame.gameObject);
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save the battle scene.");
            }
            finally {if(opened&&scene.IsValid()&&scene.isLoaded)EditorSceneManager.CloseScene(scene,true);}
        }

        [MenuItem("Tools/Aevareth/Battle/Show Full Skill Artwork")]
        public static void ShowFullBattleSkillArtwork()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene=SceneManager.GetSceneByPath(ScenePath);
            bool opened=!scene.IsValid()||!scene.isLoaded;
            if(opened)scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var panel=screen.GetComponentInChildren<BattleSkillPanel>(true);
                if(panel==null)throw new InvalidOperationException("The battle skill panel is missing.");
                var moves=new SerializedObject(panel).FindProperty("_moveCards");
                if(moves==null||moves.arraySize!=4)throw new InvalidOperationException("The four battle skill card bindings are required.");
                var cards=Enumerable.Range(0,moves.arraySize).Select(i=>moves.GetArrayElementAtIndex(i).objectReferenceValue as BattleSkillCardView).ToArray();
                if(cards.Any(card=>card==null||!card.transform.IsChildOf(screen.transform))||cards.Distinct().Count()!=4)
                    throw new InvalidOperationException("The battle skill card bindings are invalid.");
                var artwork=cards.Select(card=>
                {
                    var cardPanel=card.GetComponent<SkillCardPanel>();
                    if(cardPanel==null)throw new InvalidOperationException("The battle skill card panel is missing: "+card.name);
                    var item=new SerializedObject(cardPanel).FindProperty("_artwork").objectReferenceValue as SkillArtworkView;
                    if(item==null||!item.transform.IsChildOf(card.transform))
                        throw new InvalidOperationException("The skill artwork binding is invalid: "+card.name);
                    var fields=new SerializedObject(item);
                    var icon=fields.FindProperty("_icon").objectReferenceValue as Image;
                    var ring=fields.FindProperty("_ring").objectReferenceValue as Image;
                    var disc=fields.FindProperty("_disc").objectReferenceValue as Image;
                    if(icon==null||ring==null||disc==null||!icon.transform.IsChildOf(item.transform)||
                       !ring.transform.IsChildOf(item.transform)||!disc.transform.IsChildOf(item.transform))
                        throw new InvalidOperationException("The skill artwork hierarchy is incomplete: "+card.name);
                    return (icon,ring,disc);
                }).ToArray();
                foreach(var item in artwork)
                {
                    Undo.RecordObjects(new UnityEngine.Object[]{item.icon,item.icon.rectTransform,item.ring.gameObject,item.disc.gameObject},"Show Full Battle Skill Artwork");
                    item.ring.gameObject.SetActive(false);item.disc.gameObject.SetActive(false);
                    CommerceUi.Region(item.icon.rectTransform,0,0,1,1);item.icon.preserveAspect=true;
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save the battle scene.");
            }
            finally{if(opened&&scene.IsValid()&&scene.isLoaded)EditorSceneManager.CloseScene(scene,true);}
        }

        [MenuItem("Tools/Aevareth/Project/Arrange Battle Skill Cards")]
        public static void ArrangeBattleSkillCards()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene=SceneManager.GetSceneByPath(ScenePath);
            bool opened=!scene.IsValid()||!scene.isLoaded;
            if(opened)scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var cards=screen.GetComponentsInChildren<BattleSkillCardView>(true);
                if(cards.Length!=4)throw new InvalidOperationException("The four existing battle skill cards are required.");
                var panels=cards.Select(card=>card.GetComponent<SkillCardPanel>()).ToArray();
                if(panels.Any(panel=>panel==null))throw new InvalidOperationException("A battle skill card is missing its panel.");
                foreach(var panel in panels)
                {
                    var data=new SerializedObject(panel);
                    foreach(string name in new[]{"_artwork","_title","_role","_effect","_uses","_state","_roleIcon"})
                        if(data.FindProperty(name).objectReferenceValue==null)
                            throw new InvalidOperationException("A battle skill card is missing "+name+": "+panel.name);
                }
                foreach(var panel in panels)
                {
                    var data=new SerializedObject(panel);
                    var artwork=(SkillArtworkView)data.FindProperty("_artwork").objectReferenceValue;
                    var title=(Text)data.FindProperty("_title").objectReferenceValue;
                    var role=(Text)data.FindProperty("_role").objectReferenceValue;
                    var effect=(Text)data.FindProperty("_effect").objectReferenceValue;
                    var uses=(Text)data.FindProperty("_uses").objectReferenceValue;
                    var state=(Text)data.FindProperty("_state").objectReferenceValue;
                    var icon=(SkillRoleIcon)data.FindProperty("_roleIcon").objectReferenceValue;
                    CommerceUi.Region((RectTransform)artwork.transform,.025f,.12f,.245f,.88f);
                    CenterBattleSkillText(title,uses,state);
                    CommerceUi.Region(icon.rectTransform,.88f,.32f,.96f,.68f);
                    foreach(var label in new[]{title,role,effect,uses,state})
                    {
                        label.alignment=TextAnchor.MiddleLeft;label.raycastTarget=false;
                        foreach(var shadow in label.GetComponents<Shadow>())shadow.enabled=false;
                    }
                    SetBattleFont(title,31);SetBattleFont(role,23);SetBattleFont(uses,26);SetBattleFont(state,22);
                    role.gameObject.SetActive(false);state.gameObject.SetActive(false);effect.gameObject.SetActive(false);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save the battle scene.");
            }
            finally {if(opened&&scene.IsValid()&&scene.isLoaded)EditorSceneManager.CloseScene(scene,true);}
        }

        [MenuItem("Tools/Aevareth/Battle/Center Skill Card Text")]
        public static void CenterBattleSkillCardText()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene=SceneManager.GetSceneByPath(ScenePath);
            bool opened=!scene.IsValid()||!scene.isLoaded;
            if(opened)scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var cards=screen.GetComponentsInChildren<BattleSkillCardView>(true);
                if(cards.Length!=4)throw new InvalidOperationException("The four existing battle skill cards are required.");
                var labels=cards.Select(card=>
                {
                    var panel=card.GetComponent<SkillCardPanel>();
                    if(panel==null)throw new InvalidOperationException("A battle skill card is missing its panel: "+card.name);
                    var data=new SerializedObject(panel);
                    var title=data.FindProperty("_title").objectReferenceValue as Text;
                    var uses=data.FindProperty("_uses").objectReferenceValue as Text;
                    var state=data.FindProperty("_state").objectReferenceValue as Text;
                    if(title==null||uses==null||state==null)
                        throw new InvalidOperationException("A battle skill card is missing its text bindings: "+card.name);
                    return (title,uses,state);
                }).ToArray();
                foreach(var label in labels)CenterBattleSkillText(label.title,label.uses,label.state);
                EditorSceneManager.MarkSceneDirty(scene);
                if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save the battle scene.");
            }
            finally {if(opened&&scene.IsValid()&&scene.isLoaded)EditorSceneManager.CloseScene(scene,true);}
        }

        private static void CenterBattleSkillText(Text title,Text uses,Text state)
        {
            CommerceUi.Region(title.rectTransform,.275f,.50f,.86f,.75f);
            CommerceUi.Region(uses.rectTransform,.275f,.25f,.86f,.50f);
            CommerceUi.Region(state.rectTransform,.275f,.05f,.86f,.25f);
        }

        private static void SetBattleFont(Text text,int size)
        {
            text.fontSize=text.resizeTextMaxSize=size;text.resizeTextMinSize=Mathf.Min(22,size);text.resizeTextForBestFit=true;
        }

        private static void ValidateExisting(Transform parent, string name)
        {
            var existing = parent.Find(name);
            if (existing != null && (existing.GetComponent<Image>() == null || existing.GetComponent<AspectRatioFitter>() == null))
                throw new InvalidOperationException("The existing battle element badge is incomplete: " + name);
        }

        private static Image Badge(Transform parent, string name)
        {
            var existing = parent.Find(name);
            var image = existing != null ? existing.GetComponent<Image>() :
                new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(AspectRatioFitter)).GetComponent<Image>();
            if (existing == null) image.transform.SetParent(parent, false);
            var rect = image.rectTransform;
            rect.anchorMin = new Vector2(0f, 0f); rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(1f, .5f); rect.sizeDelta = Vector2.zero; rect.anchoredPosition = Vector2.zero;
            var aspect = image.GetComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth; aspect.aspectRatio = 1f;
            image.sprite = null; image.enabled = false; image.preserveAspect = true; image.raycastTarget = false; image.color = Color.white;
            return image;
        }
    }
}
