using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    public static partial class SkillPresentationPolishAuthoring
    {
        public const string IllustratedLayersLabel = "aevareth-illustrated-skill-layers";
        public const string IllustratedPeakLabel = "aevareth-illustrated-accent-peak";
        public const string IllustratedLayerPrefix = "Illustrated ";
        public const string ShapeSheet = LeafDartAuthoring.Root + "Art/VFX/elemental-shapes.png";
        public const string ShapeSheetGuid = "ee6e6d7a6a3774849bbf5779062d6b8b";

        public static string[] OriginalTrackNames(string id)
        {
            switch (id)
            {
                case "grass-leaf-dart": return new[] { "Six leaves gathering", "Sharpened leaf held", "Leaf dart rising slip", "Leaf dart curved crest", "Leaf dart descending point", "Pinpoint botanical star", "Falling leaf chips" };
                case "electric-lightning-dash": return new[] { "Lightning charge", "Electric dash wake", "Contact thunderburst", "Residual sparks" };
                case "grass-grove-focus": return new[] { "Seed canopy gathering", "Descending leaf blessing", "Warm petal activation" };
                case "grass-root-aegis": return new[] { "Roots taking hold", "Interlocking bark plates", "Amber sap seal" };
                case "grass-thornbind": return new[] { "Creeping ground briars", "Asymmetric thorn clasp", "Prickly knot impact" };
                case "grass-verdant-surge": return new[] { "Opening leaf helix", "Towering emerald canopy", "Flooding leaf crest", "Five branch shockwave", "Falling golden seeds" };
                case "grass-seed-lance": return new[] { "Seeds align tip to tail", "Taut heartwood launch", "Needle seed slipstream", "Narrow puncture ring", "Falling husk remnants" };
                case "water-pressure-needle": return new[] { "Condensing water", "Pressure needle", "Precision splash" };
                default: throw new InvalidOperationException("This operation only supports the eight illustrated skills: " + id);
            }
        }

        public static string[] IllustratedLayerNames(string id)
        {
            string motif = id.Substring(id.IndexOf('-') + 1);
            return new[] { IllustratedLayerPrefix + motif + " contour", IllustratedLayerPrefix + motif + " accent", IllustratedLayerPrefix + motif + " tail" };
        }

        public static void RequireOriginalTrackBindings(BattleSkillPresentation owner)
        {
            if (owner == null || owner.AuthoredSequence == null)
                throw new InvalidOperationException("An existing authored sequence is required.");
            foreach (string name in OriginalTrackNames(owner.SkillId))
            {
                var matches = owner.AuthoredSequence.Sprites.Where(t => t.Image != null && t.Image.name == name).ToArray();
                if (matches.Length != 1 || matches[0].Frames.Length == 0 || matches[0].Frames.Any(f => f == null) ||
                    matches[0].Scale == null || matches[0].Opacity == null)
                    throw new InvalidOperationException(owner.SkillId + " must retain its original bound track: " + name);
            }
        }

        [MenuItem("Tools/Aevareth/Skills/Enhance Eight Illustrated Skill Layers")]
        public static void EnhanceIllustratedLayers()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            // Validate every input and collision before editing the first prefab.
            foreach (string id in RetainedSkillIds)
            {
                var owner = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(PrefabPath(id));
                Validate(owner, id);
                RequireOriginalTrackBindings(owner);
                bool authored = AssetDatabase.GetLabels(owner.gameObject).Contains(IllustratedLayersLabel);
                if (authored) RequireIllustratedLayerBindings(owner);
                else
                {
                    RequireNoIllustratedLayerCollision(owner);
                    if (owner.ReleaseTime <= 0 || owner.ReleaseTime >= owner.ContactTime ||
                        owner.ContactTime > .88f || owner.RecoveryTime <= owner.ContactTime || owner.RecoveryTime > 1)
                        throw new InvalidOperationException("The existing phase spacing cannot fit illustrated tails without retiming: " + id);
                }
            }
            EnsureRetainedShapeSprites();
            var shapes = AssetDatabase.LoadAllAssetsAtPath(ShapeSheet).OfType<Sprite>().ToDictionary(s => s.name);
            foreach (string name in new[] { "elemental-shapes_5", "elemental-shapes_9", "elemental-shapes_14" })
                if (!shapes.ContainsKey(name)) throw new InvalidOperationException("Missing retained shape: " + name);
            foreach (string id in RetainedSkillIds)
            {
                string path = PrefabPath(id);
                var saved = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (AssetDatabase.GetLabels(saved).Contains(IllustratedLayersLabel)) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var owner = root.GetComponent<BattleSkillPresentation>();
                    var core = owner.AuthoredSequence.Sprites.ToArray();
                    string[] original = core.Select(t => JsonUtility.ToJson(t)).ToArray();
                    AddIllustratedLayers(owner, shapes);
                    for (int i = 0; i < core.Length; i++)
                        if (JsonUtility.ToJson(core[i]) != original[i])
                            throw new InvalidOperationException("Original Inspector track was changed: " + core[i].Image.name);
                    RequireIllustratedLayerBindings(owner);
                    if (PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                        throw new InvalidOperationException("Could not save illustrated layers: " + id);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                AssetDatabase.SetLabels(asset, AssetDatabase.GetLabels(asset).Concat(new[] { IllustratedLayersLabel, IllustratedPeakLabel }).Distinct().ToArray());
            }
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_ILLUSTRATED_SKILL_LAYERS_SUCCEEDED: 24 saved accent layers, original tracks and particle budgets retained.");
        }

        [MenuItem("Tools/Aevareth/Skills/Repair Illustrated Accent Peak Timing")]
        public static void RepairIllustratedAccentPeaks()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            foreach (string id in RetainedSkillIds)
            {
                var owner = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(PrefabPath(id));
                RequireIllustratedLayerBindings(owner);
                if (!AssetDatabase.GetLabels(owner.gameObject).Contains(IllustratedLayersLabel))
                    throw new InvalidOperationException("Author the illustrated layers before repairing their peak timing: " + id);
            }
            int changed = 0;
            foreach (string id in RetainedSkillIds)
            {
                string path = PrefabPath(id);
                var saved = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (AssetDatabase.GetLabels(saved).Contains(IllustratedPeakLabel)) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var owner = root.GetComponent<BattleSkillPresentation>();
                    bool dirty = false;
                    foreach (string name in IllustratedLayerNames(id).Skip(1))
                    {
                        var track = owner.AuthoredSequence.Sprites.Single(t => t.Image.name == name);
                        if (track.Start < owner.ContactTime - .0001f) continue;
                        float seconds = (track.End - track.Start) * owner.Duration;
                        float oldPeak = Mathf.Clamp(.065f / seconds, .13f, .45f);
                        float peak = Mathf.Clamp(.065f / seconds, .02f, .45f);
                        if (Mathf.Approximately(oldPeak, peak)) continue;
                        float onset = track.Start >= owner.ContactTime - .0001f ? .72f : 0;
                        // Only replace exact values from the first migration. A designer's
                        // curve or a deliberate recipe-specific ring expansion stays intact.
                        if (SameGeneratedCurve(track.Opacity, Curve(0, onset, oldPeak, 1, .62f, .65f, 1, 0)))
                        {
                            track.Opacity = Curve(0, onset, peak, 1, .62f, .65f, 1, 0);
                            dirty = true; changed++;
                        }
                        if (SameGeneratedCurve(track.Scale, Curve(0, .55f, oldPeak, 1, 1, 1.12f)))
                        {
                            track.Scale = Curve(0, .55f, peak, 1, 1, 1.12f);
                            dirty = true; changed++;
                        }
                    }
                    if (dirty && PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                        throw new InvalidOperationException("Could not save accent peak repair: " + id);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                AssetDatabase.SetLabels(asset, AssetDatabase.GetLabels(asset).Concat(new[] { IllustratedPeakLabel }).Distinct().ToArray());
            }
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_ILLUSTRATED_PEAK_REPAIR_SUCCEEDED curves=" + changed);
        }

        private static bool SameGeneratedCurve(AnimationCurve actual, AnimationCurve generated)
        {
            if (actual == null || actual.length != generated.length || actual.preWrapMode != generated.preWrapMode ||
                actual.postWrapMode != generated.postWrapMode) return false;
            var a = actual.keys; var b = generated.keys;
            for (int i = 0; i < a.Length; i++)
                if (!Mathf.Approximately(a[i].time, b[i].time) || !Mathf.Approximately(a[i].value, b[i].value) ||
                    !Mathf.Approximately(a[i].inTangent, b[i].inTangent) || !Mathf.Approximately(a[i].outTangent, b[i].outTangent) ||
                    a[i].weightedMode != b[i].weightedMode ||
                    (a[i].weightedMode != WeightedMode.None && (!Mathf.Approximately(a[i].inWeight, b[i].inWeight) ||
                    !Mathf.Approximately(a[i].outWeight, b[i].outWeight)))) return false;
            return true;
        }

        private static void EnsureRetainedShapeSprites()
        {
            var importer = AssetImporter.GetAtPath(ShapeSheet) as TextureImporter;
            if (importer == null || AssetDatabase.AssetPathToGUID(ShapeSheet) != ShapeSheetGuid ||
                importer.spriteImportMode != SpriteImportMode.Multiple ||
                (importer.textureType != TextureImporterType.Default && importer.textureType != TextureImporterType.Sprite))
                throw new InvalidOperationException("The retained shape atlas has an unexpected identity or importer mode.");
            var fields = new SerializedObject(importer);
            var entries = fields.FindProperty("m_SpriteSheet.m_Sprites");
            if (entries == null || entries.arraySize != 15)
                throw new InvalidOperationException("The retained shape atlas must keep its fifteen existing slices.");
            string[] slices = RetainedShapeSliceRecords(entries);
            var ids = new Dictionary<string, long>();
            for (int i = 0; i < entries.arraySize; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i);
                string name = entry.FindPropertyRelative("m_Name").stringValue;
                long id = entry.FindPropertyRelative("m_InternalID").longValue;
                if (name != "elemental-shapes_" + i || id == 0 || string.IsNullOrEmpty(entry.FindPropertyRelative("m_SpriteID").stringValue))
                    throw new InvalidOperationException("The retained shape atlas slice identities are incomplete.");
                ids.Add(name, id);
            }
            if (importer.textureType == TextureImporterType.Default)
            {
                byte[] pixels = File.ReadAllBytes(ShapeSheet);
                // Only enable the retained slices. Unlike re-slicing, this changes no
                // sprite IDs, rectangles, texture sampling or platform compression.
                fields.FindProperty("m_TextureType").intValue = (int)TextureImporterType.Sprite;
                fields.ApplyModifiedPropertiesWithoutUndo();
                importer.SaveAndReimport();
                importer = (TextureImporter)AssetImporter.GetAtPath(ShapeSheet);
                var after = new SerializedObject(importer);
                if (AssetDatabase.AssetPathToGUID(ShapeSheet) != ShapeSheetGuid ||
                    !pixels.SequenceEqual(File.ReadAllBytes(ShapeSheet)) ||
                    !slices.SequenceEqual(RetainedShapeSliceRecords(after.FindProperty("m_SpriteSheet.m_Sprites"))))
                    throw new InvalidOperationException("Retained shape identities or pixel data changed during sprite enabling.");
            }
            var sprites = AssetDatabase.LoadAllAssetsAtPath(ShapeSheet).OfType<Sprite>().ToArray();
            if (sprites.Length != 15) throw new InvalidOperationException("The retained shape sprite import is incomplete.");
            foreach (var sprite in sprites)
            {
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long id);
                if (guid != ShapeSheetGuid || !ids.TryGetValue(sprite.name, out long retained) || id != retained)
                    throw new InvalidOperationException("Retained shape sprite reference changed: " + sprite.name);
            }
        }

        private static string[] RetainedShapeSliceRecords(SerializedProperty entries)
        {
            if (entries == null || entries.arraySize != 15)
                throw new InvalidOperationException("Expected fifteen retained shape slices.");
            return Enumerable.Range(0, entries.arraySize).Select(i =>
            {
                var entry = entries.GetArrayElementAtIndex(i);
                return entry.FindPropertyRelative("m_Name").stringValue + "|" +
                    entry.FindPropertyRelative("m_SpriteID").stringValue + "|" + entry.FindPropertyRelative("m_InternalID").longValue + "|" +
                    entry.FindPropertyRelative("m_Rect").rectValue.ToString("R") + "|" +
                    entry.FindPropertyRelative("m_Pivot").vector2Value.ToString("R") + "|" +
                    entry.FindPropertyRelative("m_Alignment").intValue + "|" + entry.FindPropertyRelative("m_Border").vector4Value.ToString("R");
            }).ToArray();
        }

        public static void RequireNoIllustratedLayerCollision(BattleSkillPresentation owner)
        {
            if (owner.GetComponentsInChildren<Transform>(true).Any(t => t.name.StartsWith(IllustratedLayerPrefix, StringComparison.Ordinal)))
                throw new InvalidOperationException("Unlabelled or partial illustrated layers require inspection: " + owner.SkillId);
        }

        public static void RequireIllustratedLayerBindings(BattleSkillPresentation owner)
        {
            RequireOriginalTrackBindings(owner);
            var layers = owner.AuthoredSequence.Sprites.Where(t => t.Image != null &&
                t.Image.name.StartsWith(IllustratedLayerPrefix, StringComparison.Ordinal)).ToArray();
            string[] expected = IllustratedLayerNames(owner.SkillId);
            if (layers.Length != expected.Length || expected.Any(n => layers.Count(t => t.Image.name == n) != 1) ||
                layers.Any(t => t.Frames.Length == 0 || t.Frames.Any(f => f == null) || t.Image.raycastTarget ||
                    t.Start < 0 || t.End > 1 || t.Start >= t.End || t.ColorOverLife == null))
                throw new InvalidOperationException("Incomplete illustrated layer bindings: " + owner.SkillId);
        }

        private static void AddIllustratedLayers(BattleSkillPresentation owner, Dictionary<string, Sprite> shapes)
        {
            var score = owner.AuthoredSequence;
            string id = owner.SkillId;
            float release = owner.ReleaseTime, contact = owner.ContactTime, recovery = owner.RecoveryTime;
            string[] names = IllustratedLayerNames(id);
            string heroName = id == "grass-leaf-dart" ? "Pinpoint botanical star" :
                id == "electric-lightning-dash" ? "Living whip sweep" : id == "grass-grove-focus" ? "Descending leaf blessing" :
                id == "grass-root-aegis" ? "Interlocking bark plates" : id == "grass-thornbind" ? "Asymmetric thorn clasp" :
                id == "grass-verdant-surge" ? "Flooding leaf crest" : id == "grass-seed-lance" ? "Narrow puncture ring" : "Precision splash";
            var hero = score.Sprites.Single(t => t.Image.name == heroName);
            var contour = Track(owner.gameObject, names[0], hero.Frames.ToArray(), hero.Anchor, hero.Start, hero.End,
                hero.Size * 1.045f, hero.Offset + new Vector2(2, -4), hero.FramesPerSecond, hero.Loop, hero.Aim,
                CopyCurve(hero.Scale), CopyCurve(hero.Opacity));
            contour.Travel = hero.Travel;
            contour.Rotation = CopyCurve(hero.Rotation, 0);
            contour.ScaleX = CopyCurve(hero.ScaleX); contour.ScaleY = CopyCurve(hero.ScaleY);
            contour.Image.preserveAspect = hero.Image.preserveAspect;
            contour.Image.color = new Color(1, 1, 1, .42f);
            Color shadow = id == "water-pressure-needle" ? new Color(.035f, .16f, .24f) :
                id == "grass-root-aegis" || id == "grass-thornbind" ? new Color(.22f, .12f, .06f) : new Color(.07f, .19f, .085f);
            contour.ColorOverLife = Palette(shadow, shadow * .85f);
            contour.Image.transform.SetSiblingIndex(hero.Image.transform.GetSiblingIndex());

            Sprite ring = shapes["elemental-shapes_5"], star = shapes["elemental-shapes_9"], streak = shapes["elemental-shapes_14"];
            var ivory = new Color(1, .97f, .76f); var gold = new Color(1, .72f, .24f);
            var leaf = new Color(.5f, .78f, .23f); var cyan = new Color(.35f, .9f, 1);
            SkillAuthoredSequence.SpriteTrack accent, tail;
            var target = SkillAuthoredSequence.Anchor.Target;
            var projectile = SkillAuthoredSequence.Anchor.Projectile;
            switch (id)
            {
                case "grass-leaf-dart":
                    accent = Layer(owner, names[1], streak, projectile, release, contact, new Vector2(240, 58), new Vector2(-38, 0), .5f, ivory, leaf, true);
                    accent.ScaleX = Curve(0, .35f, .25f, .9f, .8f, 1.2f, 1, .45f);
                    tail = Layer(owner, names[2], star, target, contact, contact + .105f, new Vector2(155, 155), Vector2.zero, .75f, ivory, gold);
                    tail.Rotation = Curve(0, -12, 1, 32);
                    break;
                case "electric-lightning-dash":
                    accent = Layer(owner, names[1], star, target, contact, contact + .085f, new Vector2(240, 65), new Vector2(0, 16), .68f, ivory, gold);
                    accent.Rotation = Curve(0, -28, 1, -12);
                    tail = Layer(owner, names[2], ring, target, contact + .012f, Mathf.Min(.98f, recovery + .09f), new Vector2(350, 110), new Vector2(0, -125), .32f, gold, leaf);
                    tail.Image.transform.SetAsFirstSibling();
                    break;
                case "grass-grove-focus":
                    accent = Layer(owner, names[1], ring, target, release, Mathf.Min(.98f, recovery + .08f), new Vector2(380, 200), new Vector2(0, -120), .34f, leaf, gold);
                    accent.Rotation = Curve(0, -5, 1, 8);
                    accent.Image.transform.SetAsFirstSibling();
                    tail = Layer(owner, names[2], star, target, contact, contact + .12f, new Vector2(115, 145), new Vector2(0, 100), .58f, ivory, gold);
                    tail.Travel = new Vector2(0, 48);
                    break;
                case "grass-root-aegis":
                    accent = Layer(owner, names[1], ring, target, release * .65f, Mathf.Min(.98f, recovery + .07f), new Vector2(590, 150), new Vector2(0, -180), .38f, new Color(.55f, .34f, .12f), gold);
                    accent.Image.transform.SetAsFirstSibling();
                    tail = Layer(owner, names[2], star, target, contact, contact + .11f, new Vector2(125, 125), new Vector2(165, 75), .65f, ivory, gold);
                    tail.Rotation = Curve(0, 15, 1, 36);
                    break;
                case "grass-thornbind":
                    accent = Layer(owner, names[1], ring, target, score.Sprites[0].Start, contact + .08f, new Vector2(460, 115), new Vector2(0, -140), .28f, new Color(.32f, .16f, .2f), new Color(.65f, .38f, .3f));
                    accent.Image.transform.SetAsFirstSibling();
                    tail = Layer(owner, names[2], star, target, contact + .012f, contact + .12f, new Vector2(105, 145), new Vector2(-45, -50), .58f, ivory, new Color(.74f, .42f, .42f));
                    tail.Rotation = Curve(0, 24, 1, 48);
                    break;
                case "grass-verdant-surge":
                    accent = Layer(owner, names[1], ring, target, contact, .97f, new Vector2(610, 190), new Vector2(0, -130), .43f, ivory, leaf);
                    accent.Scale = Curve(0, .3f, .22f, .85f, 1, 1.25f);
                    accent.Image.transform.SetAsFirstSibling();
                    tail = Layer(owner, names[2], star, target, contact, contact + .095f, new Vector2(220, 250), new Vector2(0, 35), .72f, ivory, gold);
                    tail.Rotation = Curve(0, -18, 1, 12);
                    break;
                case "grass-seed-lance":
                    accent = Layer(owner, names[1], star, projectile, release, contact, new Vector2(300, 45), new Vector2(-48, 0), .6f, ivory, new Color(.73f, .62f, .28f), true);
                    accent.ScaleX = Curve(0, .45f, .3f, 1.1f, 1, 1.25f);
                    tail = Layer(owner, names[2], star, target, contact, contact + .09f, new Vector2(145, 125), new Vector2(28, 0), .76f, ivory, gold);
                    tail.Rotation = Curve(0, 15, 1, -12);
                    break;
                default:
                    accent = Layer(owner, names[1], star, projectile, release, contact, new Vector2(260, 42), new Vector2(-22, 0), .62f, new Color(.88f, .99f, 1), cyan, true);
                    accent.ScaleX = Curve(0, .5f, .2f, 1, 1, 1.2f);
                    tail = Layer(owner, names[2], ring, target, contact + .008f, Mathf.Min(.99f, recovery + .1f), new Vector2(410, 140), new Vector2(0, -105), .48f, new Color(.88f, .99f, 1), cyan);
                    tail.Scale = Curve(0, .22f, .3f, .8f, 1, 1.2f);
                    tail.Image.transform.SetAsFirstSibling();
                    break;
            }
            score.Sprites = score.Sprites.Concat(new[] { contour, accent, tail }).ToArray();
            foreach (var track in score.Particles.Where(p => p.Anchor == projectile))
            {
                // Emitted particles remain behind the moving emitter in the saved cast space.
                var main = track.System.main;
                main.simulationSpace = ParticleSystemSimulationSpace.Custom;
                main.customSimulationSpace = score.transform;
            }
            score.ResetEffect();
        }

        private static SkillAuthoredSequence.SpriteTrack Layer(BattleSkillPresentation owner, string name, Sprite sprite,
            SkillAuthoredSequence.Anchor anchor, float start, float end, Vector2 size, Vector2 offset,
            float alpha, Color first, Color last, bool aim = false)
        {
            float endTime = Mathf.Min(1, end);
            bool atContact = start >= owner.ContactTime - .0001f;
            float peakAge = Mathf.Clamp(.065f / ((endTime - start) * owner.Duration), atContact ? .02f : .13f, .45f);
            float onset = atContact ? .72f : 0;
            var track = Track(owner.gameObject, name, new[] { sprite }, anchor, start, Mathf.Min(1, end), size, offset,
                1, false, aim, Curve(0, .55f, peakAge, 1, 1, 1.12f), Curve(0, onset, peakAge, 1, .62f, .65f, 1, 0));
            track.Image.preserveAspect = false;
            track.Image.color = new Color(1, 1, 1, alpha);
            track.ScaleY = Curve(0, .65f, .2f, 1, 1, .85f);
            track.ColorOverLife = Palette(first, last);
            return track;
        }

        private static AnimationCurve CopyCurve(AnimationCurve curve, float fallback = 1) => curve == null ?
            AnimationCurve.Linear(0, fallback, 1, fallback) : new AnimationCurve(curve.keys)
            { preWrapMode = curve.preWrapMode, postWrapMode = curve.postWrapMode };

        private static Gradient Palette(Color first, Color last)
        {
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(first, 0), new GradientColorKey(last, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
            return gradient;
        }
    }
}
