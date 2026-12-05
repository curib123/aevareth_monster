using System;
using System.Collections.Generic;
using System.IO;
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
        public static void AuthorConfigured() => AuthorElements(ConfiguredElements(allowAll: true));

        [MenuItem("Tools/Aevareth/Skills/Detach Superseded Shield Bindings")]
        public static void DetachConfiguredLegacyBindings()
        {
            RequireScopedEditor();
            var elements = ConfiguredElements(allowAll: false);
            foreach (var skill in BattleSkills.All.Where(skill => skill.Kind == SkillKind.Shield && elements.Contains(skill.Element)))
                DetachLegacyBindings(skill);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Aevareth/Skills/Purge Verified Legacy Shield Atlases")]
        public static void PurgeConfiguredLegacyAtlases()
        {
            RequireScopedEditor();
            var elements = ConfiguredElements(allowAll: false);
            var candidates = new HashSet<string>(StringComparer.Ordinal);
            foreach (var skill in BattleSkills.All.Where(skill => skill.Kind == SkillKind.Shield && elements.Contains(skill.Element)))
            {
                var owner = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(SkillPresentationPolishAuthoring.PrefabPath(skill.Id));
                var status = owner != null ? owner.GetComponentInChildren<SkillStatusPresentation>(true) : null;
                var orbit = status?.Aura;
                if (owner == null || owner.SkillId != skill.Id || status == null || !status.IsShield ||
                    orbit == null || !orbit.HasShieldOrbit || orbit.FrontRibbon.Style == null ||
                    orbit.FrontRibbon.Style != orbit.RearRibbon.Style || orbit.FrontRibbon.Style.Element != skill.Element ||
                    orbit.FrontRibbon.Current == null ||
                    AssetDatabase.GetAssetPath(orbit.FrontRibbon.Current) != MasterArtworkPath(skill.Element) ||
                    status.GetComponent<SkillPersistentArtwork>() != null || orbit.Voice == null || orbit.HitCue == null || orbit.ExitCue == null)
                    throw new InvalidOperationException("Validate the replacement Shield and detach obsolete bindings before cleanup: " + skill.Id);

                // The dedicated historical Root Aegis sheet is retained for archive import and compatibility.
                if (skill.Id == RootAegisAuthoring.Id) continue;
                var spec = PipelineSkillProduction.FindSpec(skill.Id);
                if (spec == null || spec.category != "Shield" || !File.Exists(Path.Combine(spec.artSource, "atlas-source.png")))
                    throw new InvalidOperationException("No original offline atlas source for " + skill.Id);
                var issues = PipelineSkillProduction.Validate(spec, owner);
                if (issues.Count > 0 || PipelineSkillProduction.MissingAssets(spec).Count > 0)
                    throw new InvalidOperationException("The replacement Shield must pass saved binding validation: " + skill.Id + " " + string.Join("; ", issues));
                string path = spec.atlas;
                if (!path.StartsWith(Root + "Art/VFX/", StringComparison.Ordinal) ||
                    !path.EndsWith("-atlas.png", StringComparison.Ordinal) ||
                    path.Split('/').Any(part => part is "." or ".." or "") || path.Contains('\\') ||
                    path == MasterArtworkPath(skill.Element))
                    throw new InvalidOperationException("Not a superseded Shield atlas path: " + path);
                if (!File.Exists(path))
                {
                    if (File.Exists(path + ".meta")) throw new InvalidOperationException("Orphaned Shield asset metadata: " + path);
                    continue;
                }
                if (!File.Exists(path + ".meta") || AssetDatabase.LoadMainAssetAtPath(path) == null)
                    throw new InvalidOperationException("Unresolved legacy Shield path: " + path);
                candidates.Add(path);
            }

            // Check incoming serialized references from the whole project before changing any file.
            if (candidates.Count == 0) return;
            var owners = AssetDatabase.GetAllAssetPaths().Where(path =>
                (path.StartsWith("Assets/", StringComparison.Ordinal) || path.StartsWith("Packages/", StringComparison.Ordinal)) &&
                !candidates.Contains(path) && !AssetDatabase.IsValidFolder(path)).ToArray();
            var stillInUse = AssetDatabase.GetDependencies(owners, recursive: false).Where(candidates.Contains).Distinct().ToArray();
            if (stillInUse.Length > 0)
                throw new InvalidOperationException("Legacy Shield atlases have incoming asset dependencies: " + string.Join(", ", stillInUse));
            var failed = new List<string>();
            if (!AssetDatabase.DeleteAssets(candidates.OrderBy(path => path, StringComparer.Ordinal).ToArray(), failed))
                throw new InvalidOperationException("Unity could not remove verified Shield atlases: " + string.Join(", ", failed));
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_SHIELD_LEGACY_PURGED: " + string.Join(", ", candidates.OrderBy(path => path, StringComparer.Ordinal)));
        }

        private static MapElement[] ConfiguredElements(bool allowAll)
        {
            string requested = Environment.GetEnvironmentVariable("AEVARETH_SHIELD_ELEMENTS");
            if (!allowAll && string.IsNullOrWhiteSpace(requested))
                throw new InvalidOperationException("Select the verified elements in AEVARETH_SHIELD_ELEMENTS.");
            var published = BattleSkills.All.Where(skill => skill.Kind == SkillKind.Shield).Select(skill => skill.Element).Distinct().ToArray();
            return string.IsNullOrWhiteSpace(requested) ? published : requested.Split(',').Select(name =>
            {
                if (!Enum.TryParse(name.Trim(), true, out MapElement element) || !published.Contains(element))
                    throw new InvalidOperationException("No active Shield for element " + name);
                return element;
            }).Distinct().ToArray();
        }

        private static void RequireScopedEditor()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Author Shields in a closed batch Editor with scoped test storage.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
        }

        private static void AuthorElements(MapElement[] elements)
        {
            RequireScopedEditor();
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
                if (owner == null || owner.SkillId != skill.Id || owner.AuthoredSequence == null || status == null || !status.IsShield)
                    throw new InvalidOperationException("The authored Shield cast is required for " + skill.Id);
                var oldArtwork = status.GetComponent<SkillPersistentArtwork>();
                var orbit = status.Aura ?? CreateOrbit(status.transform);
                if (orbit.Voice == null || orbit.HitCue == null || orbit.ExitCue == null)
                {
                    if (oldArtwork == null || oldArtwork.Voice == null || oldArtwork.HitCue == null || oldArtwork.ExitCue == null)
                        throw new InvalidOperationException("The original Shield cues are required for " + skill.Id);
                    orbit.Voice = oldArtwork.Voice;
                    orbit.HitCue = oldArtwork.HitCue;
                    orbit.ExitCue = oldArtwork.ExitCue;
                    orbit.ShieldCueVolume = oldArtwork.Volume;
                }
                orbit.gameObject.name = skill.Element + " Shield Orbit";
                orbit.Preset = preset;
                orbit.RearRibbon = AuthorLayer(orbit.transform, orbit.RearRibbon, style, true, 9);
                orbit.FrontRibbon = AuthorLayer(orbit.transform, orbit.FrontRibbon, style, false, 12);
                orbit.FollowMonsterHead = false;
                orbit.ShieldCenterHeight = .53f;
                orbit.ShieldRadiusHeight = .38f;
                orbit.ShieldEdgePadding = 74f;
                if (oldArtwork != null)
                {
                    oldArtwork.Stop();
                    oldArtwork.enabled = false;
                }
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
                BindGlowDefaults(score);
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

        private static void DetachLegacyBindings(BattleSkill skill)
        {
            string path = SkillPresentationPolishAuthoring.PrefabPath(skill.Id);
            string oldAtlas = skill.Id == RootAegisAuthoring.Id ? RootAegisAuthoring.Sheet : PipelineSkillProduction.FindSpec(skill.Id)?.atlas;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var presentation = root.GetComponent<BattleSkillPresentation>();
                var status = root.GetComponentInChildren<SkillStatusPresentation>(true);
                var orbit = status?.Aura;
                if (presentation == null || presentation.SkillId != skill.Id || status == null || !status.IsShield ||
                    orbit == null || !orbit.HasShieldOrbit || orbit.FrontRibbon.Style == null ||
                    orbit.FrontRibbon.Style != orbit.RearRibbon.Style || orbit.FrontRibbon.Style.Element != skill.Element ||
                    orbit.FrontRibbon.Current == null || orbit.Voice == null || orbit.HitCue == null || orbit.ExitCue == null ||
                    status.Artwork != null || status.Energy != null)
                    throw new InvalidOperationException("Verify the replacement Shield before detaching " + skill.Id);

                var legacy = status.GetComponent<SkillPersistentArtwork>();
                if (legacy == null)
                {
                    ValidateLegacyDependency(path, oldAtlas, skill.Id);
                    return;
                }
                if (legacy.enabled || orbit.Voice != legacy.Voice || orbit.HitCue != legacy.HitCue || orbit.ExitCue != legacy.ExitCue)
                    throw new InvalidOperationException("The retired Shield still owns presentation or audio for " + skill.Id);

                var images = legacy.Loops.Select(track => track.Image).Append(legacy.Reaction).Where(image => image != null).Distinct();
                foreach (var image in images)
                {
                    if (image.enabled || image.transform == status.transform || !image.transform.IsChildOf(status.transform))
                        throw new InvalidOperationException("The retired Shield Image is still active or shared for " + skill.Id);
                    image.sprite = null;
                }
                var score = presentation.AuthoredSequence;
                BindGlowDefaults(score);
                if (skill.Id == RootAegisAuthoring.Id)
                    DetachRootAegisLegacyParticles(score, orbit, oldAtlas);
                UnityEngine.Object.DestroyImmediate(legacy);
                if (PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                    throw new InvalidOperationException("Could not save detached Shield bindings for " + skill.Id);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            ValidateLegacyDependency(path, oldAtlas, skill.Id);
            Debug.Log("AEVARETH_SHIELD_LEGACY_DETACHED: " + skill.Id);
        }

        private static void ValidateLegacyDependency(string path, string oldAtlas, string skillId)
        {
            if (!string.IsNullOrEmpty(oldAtlas) && AssetDatabase.GetDependencies(path).Contains(oldAtlas))
                throw new InvalidOperationException("The saved Shield still references its former atlas: " + skillId);
        }

        private static void BindGlowDefaults(SkillAuthoredSequence score)
        {
            foreach (var glow in score.Glows)
            {
                if (glow.Image == null || glow.Source < 0 || glow.Source >= score.Sprites.Length) continue;
                glow.Image.sprite = score.Sprites[glow.Source].Image?.sprite;
            }
        }

        private static void DetachRootAegisLegacyParticles(SkillAuthoredSequence score, SkillAuraPresentation orbit, string atlas)
        {
            const string oldMaterial = Root + "Art/VFX/RootAegis/amber-wood.mat";
            foreach (var track in score.Particles.Where(track => track.Suppressed && track.System != null))
            {
                var sheet = track.System.textureSheetAnimation;
                for (int i = sheet.spriteCount - 1; i >= 0; i--)
                    if (AssetDatabase.GetAssetPath(sheet.GetSprite(i)) == atlas) sheet.RemoveSprite(i);
                var renderer = track.System.GetComponent<ParticleSystemRenderer>();
                if (renderer == null || AssetDatabase.GetAssetPath(renderer.sharedMaterial) != oldMaterial) continue;
                renderer.sharedMaterial = orbit.Preset.ParticleMaterial;
            }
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
                var (gather, expiry, recoil, particles, driftX, driftY) = element switch
                {
                    MapElement.Grass => (.40f, .43f, .46f, 10, .20f, .18f),
                    MapElement.Water => (.36f, .39f, .58f, 11, .52f, -.15f),
                    MapElement.Fire => (.33f, .42f, .64f, 12, .52f, .44f),
                    MapElement.Air => (.31f, .39f, .47f, 8, .66f, .33f),
                    MapElement.Electric => (.30f, .33f, .66f, 10, .58f, .08f),
                    MapElement.Ice => (.38f, .40f, .62f, 9, .52f, -.42f),
                    MapElement.Light => (.37f, .43f, .46f, 9, .30f, .49f),
                    MapElement.Dark => (.35f, .38f, .50f, 8, -.21f, -.18f),
                    MapElement.Poison => (.38f, .41f, .50f, 11, .42f, -.16f),
                    MapElement.Psychic => (.34f, .40f, .54f, 9, .56f, .12f),
                    MapElement.Land => (.43f, .45f, .64f, 10, .30f, -.68f),
                    MapElement.Dragonic => (.38f, .43f, .65f, 10, .39f, .27f),
                    MapElement.Mythic => (.40f, .44f, .44f, 9, .38f, .45f),
                    MapElement.Metal => (.39f, .40f, .64f, 8, .30f, -.36f),
                    MapElement.Crystal => (.38f, .43f, .57f, 10, .60f, .16f),
                    MapElement.Wood => (.42f, .45f, .48f, 9, .32f, -.30f),
                    MapElement.Glass => (.34f, .36f, .61f, 11, .65f, -.32f),
                    MapElement.Tech => (.32f, .35f, .48f, 9, .34f, .25f),
                    _ => throw new InvalidOperationException("Missing Shield reaction art direction for " + element)
                };
                style.GatherSeconds = gather;
                style.ExpireSeconds = expiry;
                style.Recoil = recoil;
                style.Particles = particles;
                style.ExitDrift = new Vector2(driftX, driftY);
                style.UvRadii = new Vector2(.33f, .49f);
                AssetDatabase.CreateAsset(style, path);
            }
            style.Master = texture;
            if (element == MapElement.Water)
            {
                style.Period = 3.6f;
                style.Opacity = 1f;
            }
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
