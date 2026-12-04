using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    /// <summary>Authors the active Shield prefabs from one master and orbital style per element.</summary>
    public static class WaterShieldOrbitAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string StylesParent = Root + "Data/Adventure/Skills";
        private const string StyleFolder = StylesParent + "/ElementalShields";
        private const string WaterArtwork = Root + "Art/VFX/MirrorpoolShield/glowing-swirling-water-shield.png";

        [MenuItem("Tools/Aevareth/Skills/Author Water Shield Orbit")]
        public static void Author() => AuthorElement(MapElement.Water);

        internal static void AuthorElement(MapElement element) => AuthorElements(new[] { element });

        internal static string MasterArtworkPath(MapElement element) => element == MapElement.Water ? WaterArtwork :
            Root + "Art/VFX/ElementalShields/" + element.ToString().ToLowerInvariant() + ".png";

        [MenuItem("Tools/Aevareth/Skills/Author Elemental Shield Orbits")]
        public static void AuthorConfigured()
        {
            string requested = Environment.GetEnvironmentVariable("AEVARETH_SHIELD_ELEMENTS");
            var published = BattleSkills.All.Where(skill => skill.Kind == SkillKind.Shield).Select(skill => skill.Element).Distinct().ToArray();
            var elements = string.IsNullOrWhiteSpace(requested) ? published : requested.Split(',').Select(name =>
            {
                if (!Enum.TryParse(name.Trim(), true, out MapElement element) || !published.Contains(element))
                    throw new InvalidOperationException("No active Shield for element " + name);
                return element;
            }).Distinct().ToArray();
            AuthorElements(elements);
        }

        private static void AuthorElements(MapElement[] elements)
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Author Shields in a closed batch Editor with scoped test storage.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!AssetDatabase.IsValidFolder(StyleFolder)) AssetDatabase.CreateFolder(StylesParent, "ElementalShields");

            foreach (var element in elements)
            {
                var (texture, sprite) = ImportArtwork(MasterArtworkPath(element));
                var preset = AssetDatabase.LoadAssetAtPath<ElementalVfxPreset>(CinematicVfxFoundationAuthoring.Root + "Presets/" + element + ".asset");
                if (preset == null) throw new InvalidOperationException("Missing elemental preset for " + element);
                var style = AuthorStyle(element, texture, preset.Primary);
                foreach (var skill in BattleSkills.All.Where(skill => skill.Kind == SkillKind.Shield && skill.Element == element))
                    AuthorPrefab(skill, style, sprite, preset);
            }
            AssetDatabase.SaveAssets();
        }

        private static void AuthorPrefab(BattleSkill skill, ElementalShieldStyle style, Sprite sprite, ElementalVfxPreset preset)
        {
            string path = SkillPresentationPolishAuthoring.PrefabPath(skill.Id);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var owner = root.GetComponent<BattleSkillPresentation>();
                var status = root.GetComponentInChildren<SkillStatusPresentation>(true);
                var oldArtwork = status != null ? status.GetComponent<SkillPersistentArtwork>() : null;
                if (owner == null || owner.SkillId != skill.Id || owner.AuthoredSequence == null || status == null || !status.IsShield || oldArtwork == null ||
                    oldArtwork.Voice == null || oldArtwork.HitCue == null || oldArtwork.ExitCue == null)
                    throw new InvalidOperationException("The authored cast and cues are required for " + skill.Id);

                var orbit = status.Aura ?? CreateOrbit(status.transform);
                orbit.gameObject.name = skill.Element + " Shield Orbit";
                orbit.Preset = preset;
                orbit.RearRibbon = AuthorLayer(orbit.transform, orbit.RearRibbon, style, true, 9);
                orbit.FrontRibbon = AuthorLayer(orbit.transform, orbit.FrontRibbon, style, false, 12);
                orbit.FollowMonsterHead = false;
                orbit.ShieldCenterHeight = .53f;
                orbit.ShieldRadiusHeight = .38f;
                orbit.ShieldEdgePadding = 74f;
                orbit.Voice = oldArtwork.Voice;
                orbit.HitCue = oldArtwork.HitCue;
                orbit.ExitCue = oldArtwork.ExitCue;
                orbit.ShieldCueVolume = oldArtwork.Volume;

                oldArtwork.Stop();
                oldArtwork.enabled = false;
                status.ConfigureArtwork(null);
                if (status.Energy != null) status.Energy.gameObject.SetActive(false);
                status.ConfigureEnergy(null);
                status.ConfigureAura(orbit);
                orbit.Stop();

                var score = owner.AuthoredSequence;
                score.AnchorCasterSpritesAboveMonster = false;
                for (int i = 0; i < score.Sprites.Length; i++)
                {
                    var track = score.Sprites[i];
                    if (track?.Image == null) continue;
                    AuthorCastTrack(track, sprite, i == 0);
                }
                foreach (var spray in score.ImpactParticles)
                {
                    spray.AboveCaster = false;
                    spray.Offset = new Vector2(spray.Offset.x, -35f);
                }
                if (PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                    throw new InvalidOperationException("The Shield prefab could not be saved for " + skill.Id);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static (Texture2D, Sprite) ImportArtwork(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("The master Shield artwork is required at " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.npotScale = TextureImporterNPOTScale.ToNearest;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.maxTextureSize = 1024;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true,
                maxTextureSize = 512, format = TextureImporterFormat.ASTC_6x6, compressionQuality = 70 });
            if (AssetDatabase.WriteImportSettingsIfDirty(path)) AssetDatabase.ImportAsset(path);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (texture == null || sprite == null) throw new InvalidOperationException("Could not import master Shield artwork at " + path);
            return (texture, sprite);
        }

        private static ElementalShieldStyle AuthorStyle(MapElement element, Texture2D texture, Color highlight)
        {
            string path = StyleFolder + "/" + element + ".asset";
            var style = AssetDatabase.LoadAssetAtPath<ElementalShieldStyle>(path);
            if (style == null)
            {
                style = ScriptableObject.CreateInstance<ElementalShieldStyle>();
                style.Element = element;
                style.Highlight = highlight;
                var (panels, period, coverage, width, tilt, wave, direction) = element switch
                {
                    MapElement.Grass => (3, 3.3f, .76f, .29f, .27f, .53f, 1),
                    MapElement.Water => (3, 2.85f, .86f, .25f, .25f, .61f, 1),
                    MapElement.Fire => (3, 2.7f, .76f, .24f, .34f, .76f, 1),
                    MapElement.Air => (2, 2.5f, .83f, .22f, .29f, .71f, -1),
                    MapElement.Electric => (4, 2.7f, .69f, .27f, .22f, .67f, 1),
                    MapElement.Ice => (4, 4.15f, .68f, .30f, .22f, .22f, -1),
                    MapElement.Light => (3, 3.65f, .84f, .23f, .32f, .24f, 1),
                    MapElement.Dark => (3, 3.15f, .80f, .29f, .32f, .68f, -1),
                    MapElement.Poison => (3, 3.35f, .76f, .27f, .25f, .56f, 1),
                    MapElement.Psychic => (4, 3.35f, .71f, .24f, .30f, .38f, -1),
                    MapElement.Land => (4, 4.70f, .70f, .34f, .18f, .12f, 1),
                    MapElement.Dragonic => (4, 3.50f, .78f, .30f, .30f, .37f, 1),
                    MapElement.Mythic => (3, 4.00f, .80f, .26f, .32f, .48f, -1),
                    MapElement.Metal => (4, 4.20f, .72f, .30f, .19f, .11f, -1),
                    MapElement.Crystal => (4, 3.80f, .69f, .29f, .25f, .24f, 1),
                    MapElement.Wood => (3, 4.40f, .72f, .32f, .21f, .32f, -1),
                    MapElement.Glass => (4, 3.65f, .74f, .27f, .26f, .22f, 1),
                    MapElement.Tech => (5, 3.20f, .67f, .25f, .23f, .09f, 1),
                    _ => throw new InvalidOperationException("Missing Shield art direction for " + element)
                };
                style.PanelCount = panels;
                style.Period = period;
                style.ArcCoverage = coverage;
                style.BandWidth = width;
                style.Tilt = tilt;
                style.Wave = wave;
                style.SpinDirection = direction;
                style.Opacity = element == MapElement.Air || element == MapElement.Glass ? .78f : .9f;
                style.GatherSeconds = .36f;
                style.ExpireSeconds = .35f;
                style.Particles = 8;
                style.Recoil = .16f;
                style.UvRadii = new Vector2(.33f, .49f);
                AssetDatabase.CreateAsset(style, path);
            }
            style.Master = texture;
            EditorUtility.SetDirty(style);
            return style;
        }

        private static void AuthorCastTrack(SkillAuthoredSequence.SpriteTrack track, Sprite sprite, bool gather)
        {
            track.Frames = new[] { sprite };
            track.Image.sprite = sprite;
            track.Anchor = SkillAuthoredSequence.Anchor.Caster;
            track.Image.rectTransform.sizeDelta = track.Size = Vector2.one * (gather ? 170f : 230f);
            track.Offset = new Vector2(0f, gather ? -70f : -38f);
            track.Travel = new Vector2(0f, gather ? 29f : 13f);
            track.TravelProgress = Curve(0f, 0f, 1f, 1f);
            track.Scale = Curve(0f, .7f, 1f, 1.06f);
            track.Opacity = Curve(0f, 0f, .4f, gather ? .32f : .44f, .75f, .24f, 1f, 0f);
        }

        private static SkillAuraPresentation CreateOrbit(Transform parent)
        {
            var root = new GameObject("Shield Orbit", typeof(RectTransform), typeof(SkillAuraPresentation));
            root.layer = parent.gameObject.layer;
            root.transform.SetParent(parent, false);
            return root.GetComponent<SkillAuraPresentation>();
        }

        private static SkillShieldRibbon AuthorLayer(Transform parent, SkillShieldRibbon ribbon, ElementalShieldStyle style, bool rear, int order)
        {
            string name = (rear ? "Rear " : "Front ") + style.Element + " Shields";
            if (ribbon == null)
            {
                var child = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasRenderer), typeof(SkillShieldRibbon));
                child.transform.SetParent(parent, false);
                ribbon = child.GetComponent<SkillShieldRibbon>();
            }
            if (ribbon.GetComponent<CanvasRenderer>() == null) ribbon.gameObject.AddComponent<CanvasRenderer>();
            ribbon.Rear = rear;
            ribbon.Style = style;
            ribbon.raycastTarget = ribbon.maskable = false;
            // Sorted canvases must be on the UI layer rendered by the battle camera.
            ribbon.gameObject.layer = LayerMask.NameToLayer("UI");
            ribbon.gameObject.name = name;
            var canvas = new SerializedObject(ribbon.GetComponent<Canvas>());
            // The native setter needs an active canvas hierarchy.
            canvas.FindProperty("m_OverrideSorting").boolValue = true;
            canvas.FindProperty("m_SortingOrder").intValue = order;
            canvas.ApplyModifiedPropertiesWithoutUndo();
            return ribbon;
        }
    }
}
