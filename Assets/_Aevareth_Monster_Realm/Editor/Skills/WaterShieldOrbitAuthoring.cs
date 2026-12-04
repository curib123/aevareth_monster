using System;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    /// <summary>Authors the two depth layers on the one existing Water shield prefab.</summary>
    public static class WaterShieldOrbitAuthoring
    {
        private const string Id = "water-mirrorpool-shield";
        private const string CurrentPath = "Assets/_Aevareth_Monster_Realm/Art/VFX/MirrorpoolShield/mirrorpool-shield-current.png";

        [MenuItem("Tools/Aevareth/Skills/Author Water Shield Orbit")]
        public static void Author()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Author the Water shield in a closed batch Editor with scoped test storage.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var current = ImportCurrent();
            string path = SkillPresentationPolishAuthoring.PrefabPath(Id);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var owner = root.GetComponent<BattleSkillPresentation>();
                var status = root.GetComponentInChildren<SkillStatusPresentation>(true);
                var oldArtwork = status != null ? status.GetComponent<SkillPersistentArtwork>() : null;
                if (owner == null || owner.SkillId != Id || status == null || oldArtwork == null ||
                    oldArtwork.Voice == null || oldArtwork.HitCue == null || oldArtwork.ExitCue == null)
                    throw new InvalidOperationException("The authored Mirrorpool Shield cast and cues are required.");

                var orbit = status.Aura ?? CreateOrbit(status.transform);
                orbit.Preset = AssetDatabase.LoadAssetAtPath<ElementalVfxPreset>(CinematicVfxFoundationAuthoring.Root + "Presets/Water.asset");
                if (orbit.Preset == null || !orbit.HasShieldOrbit)
                    throw new InvalidOperationException("The Water preset and both authored depth layers are required.");
                AuthorSorting(orbit.RearRibbon, 9);
                AuthorSorting(orbit.FrontRibbon, 12);
                orbit.RearRibbon.Current = orbit.FrontRibbon.Current = current;
                orbit.FollowMonsterHead = false;
                orbit.ShieldEdgePadding = 36f;
                orbit.Voice = oldArtwork.Voice;
                orbit.HitCue = oldArtwork.HitCue;
                orbit.ExitCue = oldArtwork.ExitCue;
                orbit.ShieldCueVolume = oldArtwork.Volume;

                oldArtwork.Stop();
                status.ConfigureArtwork(null);
                if (status.Energy != null) status.Energy.gameObject.SetActive(false);
                status.ConfigureEnergy(null);
                status.ConfigureAura(orbit);
                orbit.Stop();

                var score = owner.AuthoredSequence;
                score.AnchorCasterSpritesAboveMonster = false;
                SetCastTrack(score, "Ground ripples", 228f, new Vector2(0f, -58f));
                var disc = SetCastTrack(score, "Mirror disc rises", 184f, new Vector2(67f, -21f));
                disc.Opacity = Curve(0f, .2f, .33f, .73f, .76f, .58f, 1f, .1f);
                foreach (var spray in score.ImpactParticles)
                {
                    spray.AboveCaster = false;
                    spray.Offset = new Vector2(spray.Offset.x, -35f);
                }
                if (PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                    throw new InvalidOperationException("The Water shield prefab could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static Texture2D ImportCurrent()
        {
            var importer = AssetImporter.GetAtPath(CurrentPath) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("The painted Water Shield current is required.");
            importer.textureType = TextureImporterType.Default;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.mipmapEnabled = true;
            importer.wrapModeU = TextureWrapMode.Mirror;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.maxTextureSize = 512;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true,
                maxTextureSize = 512, format = TextureImporterFormat.ASTC_6x6, compressionQuality = 70 });
            if (AssetDatabase.WriteImportSettingsIfDirty(CurrentPath)) AssetDatabase.ImportAsset(CurrentPath);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(CurrentPath);
        }

        private static SkillAuthoredSequence.SpriteTrack SetCastTrack(SkillAuthoredSequence score, string name, float size, Vector2 offset)
        {
            var track = score.Sprites.Single(entry => entry.Image != null && entry.Image.name == name);
            track.Image.rectTransform.sizeDelta = track.Size = Vector2.one * size;
            track.Offset = offset;
            return track;
        }

        private static SkillAuraPresentation CreateOrbit(Transform parent)
        {
            var root = new GameObject("Water Shield Orbit", typeof(RectTransform), typeof(SkillAuraPresentation));
            root.layer = parent.gameObject.layer;
            root.transform.SetParent(parent, false);
            var orbit = root.GetComponent<SkillAuraPresentation>();
            orbit.RearRibbon = CreateLayer(root.transform, true);
            orbit.FrontRibbon = CreateLayer(root.transform, false);
            return orbit;
        }

        private static SkillShieldRibbon CreateLayer(Transform parent, bool rear)
        {
            var child = new GameObject(rear ? "Rear Water Ribbon" : "Front Water Ribbon",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasRenderer), typeof(SkillShieldRibbon));
            child.layer = parent.gameObject.layer;
            child.transform.SetParent(parent, false);
            var ribbon = child.GetComponent<SkillShieldRibbon>();
            ribbon.Rear = rear;
            ribbon.raycastTarget = ribbon.maskable = false;
            return ribbon;
        }

        private static void AuthorSorting(SkillShieldRibbon ribbon, int order)
        {
            // Sorted canvases must be on the UI layer rendered by the battle camera.
            ribbon.gameObject.layer = LayerMask.NameToLayer("UI");
            var canvas = new SerializedObject(ribbon.GetComponent<Canvas>());
            // The native setter needs an active canvas hierarchy.
            canvas.FindProperty("m_OverrideSorting").boolValue = true;
            canvas.FindProperty("m_SortingOrder").intValue = order;
            canvas.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
