using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;
using static Aevareth.Editor.BattleHudArtworkAuthoring;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    public static partial class GildedSceneBuilder
    {
        [MenuItem("Tools/Aevareth/Home/Polish Companion Cards and Journal Summary")]
        public static void PolishHomePanels()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = EditorSceneManager.OpenScene(Root + "/Scenes/Home/Home.unity", OpenSceneMode.Additive);
            try
            {
                var hub = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HomeHubScreen>(true)).Single();
                var theme = CommerceUiTheme.Load();
                var collection = Read<RectTransform>(hub, "_collection");
                var gallery = collection.GetComponent<MonsterRestCollection>();
                var scroll = Read<ScrollRect>(gallery, "_scroll");
                CommerceUi.Region((RectTransform)scroll.transform, 0f, 0f, 1f, .82f);
                var heading = collection.Find("Rest Collection Heading").GetComponent<Text>();
                CommerceUi.Region(heading.rectTransform, .01f, .83f, .99f, 1f);
                var strip = scroll.content.GetComponent<HorizontalLayoutGroup>();
                strip.padding = new RectOffset(8, 8, 4, 4);
                strip.spacing = 12f;

                var rest = Read<MonsterRestCard>(gallery, "_template");
                var layout = rest.GetComponent<LayoutElement>();
                layout.minWidth = layout.preferredWidth = 424f;
                var panel = rest.GetComponent<MonsterCardPanel>();
                var fields = new SerializedObject(panel);
                fields.FindProperty("_authoredRecoveryLayout").boolValue = true;
                fields.FindProperty("_authoredCompactIcons").boolValue = true;
                fields.FindProperty("_compactPortraitBottom").floatValue = .32f;
                fields.ApplyModifiedPropertiesWithoutUndo();
                var name = Read<Text>(panel, "_name");
                var condition = Read<Text>(panel, "_condition");
                var skills = Read<Text>(rest, "_skillCharges");
                var health = (RectTransform)Read<GameObject>(panel, "_healthRoot").transform;
                var healthLabel = Read<Text>(panel, "_healthLabel");
                var glyph = Read<Image>(panel, "_elementGlyph");
                CommerceUi.Region(name.rectTransform, .055f, .70f, .60f, .96f);
                CommerceUi.Region(condition.rectTransform, .055f, .48f, .60f, .70f);
                CommerceUi.Region(skills.rectTransform, .055f, .26f, .60f, .47f);
                CommerceUi.Region(glyph.rectTransform, .75f, .215f, .83f, .315f);
                CommerceUi.Region(health, .055f, .035f, .945f, .20f);
                ResultText(name, theme.Heading, 34, TextAnchor.MiddleLeft);
                ResultText(condition, theme.Body, 29, TextAnchor.MiddleLeft);
                ResultText(skills, theme.Body, 27, TextAnchor.MiddleLeft);
                ResultText(healthLabel, theme.Body, 28, TextAnchor.MiddleCenter);
                condition.fontStyle = skills.fontStyle = healthLabel.fontStyle = FontStyle.Normal;

                var title = Read<Text>(hub, "_gildedQuestTitle");
                var goal = Read<Text>(hub, "_gildedQuestGoal");
                CommerceUi.Region(title.rectTransform, .045f, .55f, .955f, .93f);
                CommerceUi.Region(goal.rectTransform, .045f, .07f, .955f, .54f);
                ResultText(title, theme.Heading, 35, TextAnchor.MiddleLeft);
                title.color = CommerceUi.Title;
                ResultText(goal, theme.Body, 29, TextAnchor.MiddleLeft);
                goal.fontStyle = FontStyle.Normal;
                title.transform.parent.Find("Gilded Quest Rule")?.gameObject.SetActive(false);
                title.transform.parent.Find("Journal Heading")?.gameObject.SetActive(false);
                title.transform.parent.Find("Realm Journal Caption")?.gameObject.SetActive(false);
                Read<Text>(hub, "_objective").gameObject.SetActive(false);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new System.InvalidOperationException("Could not save the Home panels.");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        private static void UpgradeHome(Canvas canvas,MonsterDefinition[] catalog)
        {
            var hub=canvas.GetComponent<HomeHubScreen>();var home=canvas.GetComponent<HomeScreen>();
            var safe=Read<RectTransform>(hub,"_safeRoot");var content=Read<RectTransform>(hub,"_hub");
            RemoveOwned(content,"Gilded Home Divider","Gilded Hero Level","Gilded Hero Health","Gilded Hero Condition","Gilded Hero Element","Gilded Condition Background","Gilded Quest Title","Gilded Quest Goal","Gilded Quest Rule");
            var background=Read<RectTransform>(hub,"_background");background.GetComponent<Image>().sprite=GildedArtBuilder.Sprite("Terrace");background.GetComponent<Image>().color=Color.white;
            Hide(content,"Hub Lower Shade");
            foreach(var header in canvas.GetComponentsInChildren<CelestialHeader>(true))GildedChromeBuilder.Header(header);
            foreach(var dock in canvas.GetComponentsInChildren<CelestialNavigation>(true))GildedChromeBuilder.Dock(dock,dock.GetComponentInParent<MonsterCodexView>()!=null?2:0);
            var heading=Read<RectTransform>(hub,"_eyebrow");Hide(heading);
            var plate=Read<RectTransform>(hub,"_nameplate");GildedArtBuilder.StyleSurface(plate.GetComponent<Image>());
            foreach(Transform child in plate.Cast<Transform>().Where(t=>t.name=="Surface"||t.name=="Hub Health Track").ToArray())Object.DestroyImmediate(child.gameObject);
            var monsterName=Read<Text>(home,"_starterName");GildedArtBuilder.Format(monsterName,47,true);SanctuaryUi.Region(monsterName.rectTransform,.06f,.51f,.94f,.94f);
            Hide(Read<Text>(hub,"_heroMeta"));
            var level=Label("Gilded Hero Level",plate,"Lv. 1",28);SanctuaryUi.Region(level.rectTransform,.24f,.12f,.39f,.45f);
            var health=Label("Gilded Hero Health",plate,"72/72 HP",29);SanctuaryUi.Region(health.rectTransform,.42f,.12f,.64f,.45f);
            var condition=Label("Gilded Hero Condition",plate,"Ready",26);SanctuaryUi.Region(condition.rectTransform,.68f,.12f,.88f,.45f);
            var conditionFace=CreateImage("Gilded Condition Background",plate,AdventureUiBuilder.Circle);SanctuaryUi.Region(conditionFace.rectTransform,.68f,.14f,.88f,.43f);conditionFace.color=new Color(.67f,.78f,.52f);conditionFace.transform.SetSiblingIndex(condition.transform.GetSiblingIndex());Set(hub,"_gildedConditionBackground",conditionFace);
            var glyph=CreateImage("Gilded Hero Element",plate,FantasyUiStyle.Sprite("Elements/element_land.png"));SanctuaryUi.Region(glyph.rectTransform,.14f,.10f,.21f,.44f);glyph.preserveAspect=true;
            Set(hub,"_gildedLevel",level);Set(hub,"_gildedHealth",health);Set(hub,"_gildedCondition",condition);Set(hub,"_gildedElement",glyph);
            var hf=new SerializedObject(hub);SanctuaryUi.Array(hf,"_gildedElements",Elements.All.Select(e=>FantasyUiStyle.Sprite("Elements/element_"+(Elements.AssetKey(e))+".png")).ToArray());hf.ApplyModifiedPropertiesWithoutUndo();
            var details=plate.GetComponent<Button>()??plate.gameObject.AddComponent<Button>();details.targetGraphic=plate.GetComponent<Image>();
            plate.GetComponent<Image>().raycastTarget=true;
            details.onClick=new Button.ButtonClickedEvent();
            UnityEditor.Events.UnityEventTools.AddPersistentListener(details.onClick,home.OpenActiveMonsterDetails);
            var heroDetails=MonsterViewAuthoring.ConfigureHomeMonsterTap(home,hub);
            var controls=ReadArray<Button>(hub,"_chrome").Where(b=>b!=null).Concat(new[]{details,heroDetails}).Distinct().ToArray();hf.Update();SanctuaryUi.Array(hf,"_chrome",controls);hf.ApplyModifiedPropertiesWithoutUndo();
            Hide(Read<RectTransform>(hub,"_titleButton"));

            var collection=Read<RectTransform>(hub,"_collection");
            var restHeading=collection.Find("Rest Collection Heading").GetComponent<Text>();restHeading.text="Party Companion";GildedArtBuilder.Format(restHeading,38,true);
            Hide(collection,"Automatic Rest Caption");
            var gallery=collection.GetComponent<MonsterRestCollection>();var template=Read<MonsterRestCard>(gallery,"_template");
            var restPanel=template.GetComponent<MonsterCardPanel>();StyleCard(restPanel,true);
            var portraitButton=restPanel.Portrait.GetComponent<Button>()??restPanel.Portrait.gameObject.AddComponent<Button>();portraitButton.targetGraphic=restPanel.Portrait;restPanel.Portrait.raycastTarget=true;
            Set(template,"_home",home);Set(template,"_detailsButton",portraitButton);
            var element=template.GetComponent<LayoutElement>();element.preferredWidth=element.minWidth=480;
            foreach(var image in collection.GetComponentsInChildren<Image>(true))if(image.name=="Monster Collection")image.color=Color.clear;
            var quest=Read<RectTransform>(hub,"_quest");GildedArtBuilder.StyleSurface(quest.GetComponent<Image>());
            Hide(quest,"Journal Heading");var objective=Read<Text>(hub,"_objective");Hide(objective);
            var questTitle=Label("Gilded Quest Title",quest,"A fading light",32);SanctuaryUi.Region(questTitle.rectTransform,.05f,.16f,.43f,.84f);
            var questGoal=Label("Gilded Quest Goal",quest,"Meet Lira at the forest lantern.",24,false);SanctuaryUi.Region(questGoal.rectTransform,.48f,.16f,.95f,.84f);
            var questRule=CreateImage("Gilded Quest Rule",quest,null);SanctuaryUi.Region(questRule.rectTransform,.455f,.2f,.457f,.8f);questRule.color=GildedArtBuilder.Gold;Set(hub,"_gildedQuestTitle",questTitle);Set(hub,"_gildedQuestGoal",questGoal);
            var continueButton=Read<Button>(hub,"_continueButton");
            foreach(var icon in continueButton.GetComponentsInChildren<Image>(true).Where(i=>i.transform!=continueButton.transform).ToArray())Object.DestroyImmediate(icon.gameObject);
            GildedArtBuilder.Primary(continueButton,"Continue adventure");
            var error=Read<RectTransform>(hub,"_error");GildedArtBuilder.Format(error.GetComponent<Text>(),22,false,new Color(.6f,.16f,.1f));
            var layout=Layout(canvas,safe,true,
                (background,new Rect(0,0,941,1672)),(Read<RectTransform>(hub,"_header"),new Rect(0,0,941,152)),
                (Read<RectTransform>(hub,"_dock"),new Rect(0,1504,941,168)),(heading,new Rect(130,172,681,70)),
                (plate,new Rect(82,789,777,156)),
                (collection,new Rect(32,970,877,278)),(quest,new Rect(32,1264,877,105)),
                (RectOf(continueButton),new Rect(32,1382,877,106)),(error,new Rect(54,1485,833,20)));
            Set(hub,"_gildedLayout",layout);
            var codex=Read<MonsterCodexView>(home,"_codexView");UpgradeCodex(codex);
            // The existing trained-card controllers remain reusable; the visible launch surface is Home.
            var training=home.CollectionView?.TrainingView;
            if(training!=null)
            {
                var close=Read<Button>(training,"_close");var label=close.GetComponentInChildren<Text>(true);if(label!=null)label.text="Return home";
            }
            hub.ApplyLayout();
            EnsureFolder(Root+"/Prefabs/UI/Components");
            PrefabUtility.SaveAsPrefabAsset(restPanel.gameObject,Root+"/Prefabs/UI/Components/AevarethGildedMonsterCard.prefab");
        }

        private static void UpgradeCodex(MonsterCodexView view)
        {
            Flag(view,"_gilded");var root=(RectTransform)view.transform;
            RemoveOwned(view.LibraryRoot,"Gilded Codex Watercolor","Gilded Codex Divider");
            root.GetComponent<Image>().color=GildedArtBuilder.Paper;
            foreach(var graphic in view.GetComponentsInChildren<CelestialPanelGraphic>(true))graphic.Gilded=true;
            foreach(var text in view.GetComponentsInChildren<Text>(true))GildedArtBuilder.Format(text,text.fontSize,text.font==GildedArtBuilder.Heading);
            foreach(var card in view.GetComponentsInChildren<MonsterCardPanel>(true))StyleCard(card);
            foreach(var button in view.DetailRoot.GetComponentsInChildren<Button>(true))
            {
                GildedArtBuilder.StyleSurface(button.GetComponent<Image>());
                foreach(var caption in button.GetComponentsInChildren<Text>(true))GildedArtBuilder.Format(caption,caption.fontSize);
            }
            var reference=view.DetailRoot.Find("CodexReferenceHint")?.GetComponent<Text>();
            if(reference!=null){reference.text="Read-only archive · Train from your monster's art on Home";GildedArtBuilder.Format(reference,21);}
            var library=view.LibraryRoot;
            var art=CreateImage("Gilded Codex Watercolor",library,GildedArtBuilder.Sprite("Terrace"));Stretch(art.rectTransform);art.transform.SetAsFirstSibling();art.color=new Color(1,1,1,.65f);
            var title=library.Find("CodexTitle").GetComponent<Text>();title.text="Codex";title.alignment=TextAnchor.MiddleCenter;GildedArtBuilder.Format(title,60,true);
            var divider=CreateImage("Gilded Codex Divider",library,GildedArtBuilder.Sprite("Divider"));divider.preserveAspect=true;
            var close=Read<Button>(view,"_close");Back(close);
            var progress=Read<Text>(view,"_progress");progress.alignment=TextAnchor.MiddleCenter;GildedArtBuilder.Format(progress,28);
            var search=Read<InputField>(view,"_search");GildedArtBuilder.StyleSurface(search.GetComponent<Image>());GildedArtBuilder.Format(search.textComponent,31);
            if(search.placeholder is Text placeholder){placeholder.text="Search";GildedArtBuilder.Format(placeholder,31,false,new Color(.44f,.46f,.42f));}
            var filter=Read<Button>(view,"_filterToggle");GildedArtBuilder.StyleSurface(filter.GetComponent<Image>());
            foreach(var stroke in filter.GetComponentsInChildren<Image>(true).Where(i=>i.name.Contains("Stroke")))stroke.color=GildedArtBuilder.Ink;
            var clear=Read<Button>(view,"_clear");GildedArtBuilder.StyleSurface(clear.GetComponent<Image>());GildedArtBuilder.Format(clear.GetComponentInChildren<Text>(true),28);RemoveOwned(clear.transform,"Gilded Ornament");clear.GetComponent<Image>().sprite=null;clear.GetComponent<Image>().color=Color.clear;
            var scroll=Read<ScrollRect>(view,"_monsterScroll");scroll.GetComponent<Image>().color=Color.clear;
            foreach(var image in scroll.GetComponentsInChildren<Image>(true))if(image.name.Contains("Handle"))image.color=GildedArtBuilder.Gold;
            var headers=library.GetComponentsInChildren<CelestialHeader>(true);var dock=library.GetComponentInChildren<CelestialNavigation>(true);
            dock.SetActiveDestination(2);
            Layout(library,library,false,(RectOf(headers.First()),new Rect(0,0,941,152)),(RectOf(dock),new Rect(0,1504,941,168)),
                (title.rectTransform,new Rect(180,174,581,75)),(divider.rectTransform,new Rect(301,244,337,23)),(RectOf(close),new Rect(47,176,83,83)),
                (progress.rectTransform,new Rect(160,274,621,49)),(RectOf(search),new Rect(64,379,698,88)),
                (RectOf(filter),new Rect(780,379,89,88)),(RectOf(clear),new Rect(694,400,52,48)));
            dock.transform.SetAsLastSibling();headers.First().transform.SetAsLastSibling();
            foreach(var image in view.DetailRoot.GetComponentsInChildren<Image>(true))
                if(image.name=="Portrait Disc")image.color=new Color(.84f,.80f,.65f,.25f);
        }

        private static void RenderHome(Canvas canvas,MonsterDefinition[] catalog)
        {
            string profile=Path.Combine(_output,"gilded-preview-profile.json");
            var chosen=catalog.Where(m=>m.Id!="leafkit").Take(8).ToArray();
            File.WriteAllText(profile,"{\"version\":11,\"activeMonsterId\":\"leafkit\",\"capturedMonsterIds\":["+string.Join(",",chosen.Select(m=>"\""+m.Id+"\""))+"],\"monsterHealth\":["+string.Join(",",chosen.Select((m,i)=>"{\"monsterId\":\""+m.Id+"\",\"hp\":"+(i==0?0:999999)+"}"))+"]}");
            var session=new WorldSession(profile);session.TryUpdateRecovery("leafkit",catalog);
            var home=canvas.GetComponent<HomeScreen>();var hub=canvas.GetComponent<HomeHubScreen>();var active=catalog.First(m=>m.Id=="leafkit");
            Read<Image>(home,"_starterPortrait").sprite=active.Front;Read<Text>(home,"_starterName").text=active.DisplayName;
            Read<Image>(home,"_characterPortrait").sprite=Read<Sprite>(home,"_wandererSprite");
            foreach(var header in canvas.GetComponentsInChildren<CelestialHeader>(true))header.RefreshAvatar();
            hub.RefreshParty(session,active);canvas.GetComponentInChildren<MonsterRestCollection>(true).Bind(session,"leafkit",catalog);
            RenderSet(canvas,"05-home",hub.ApplyLayout);
            var codex=Read<MonsterCodexView>(home,"_codexView");codex.Open(session,"leafkit",null);
            RenderSet(canvas,"06-codex",codex.ApplyLayout);
            codex.SetFilter(string.Empty,-1,CodexDiscovery.Undiscovered);
            RenderSet(canvas,"06-codex-undiscovered",codex.ApplyLayout);
            codex.SetFilter("leafkit",-1,CodexDiscovery.All);
            codex.GetComponentsInChildren<MonsterCodexCard>(true).First(c=>c.gameObject.activeInHierarchy).Button.onClick.Invoke();
            RenderSet(canvas,"06-codex-detail",codex.ApplyLayout);codex.Close();
        }
    }
}
