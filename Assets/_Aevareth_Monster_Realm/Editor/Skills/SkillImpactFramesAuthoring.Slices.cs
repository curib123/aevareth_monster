using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class SkillImpactFramesAuthoring
    {
        internal const string SparseAtlasLabel = "aevareth-release-atlas";
        private static readonly Regex SpriteReference = new Regex(@"fileID:\s*(-?\d+),\s*guid:\s*([a-f0-9]{32})", RegexOptions.Compiled);

        internal static int CellIndex(string name)
        {
            int dash = name.LastIndexOf('-');
            if (dash < 0 || !int.TryParse(name.Substring(dash + 1), out int cell) || cell < 0 || cell > 15)
                throw new InvalidOperationException("Unrecognized skill atlas cell " + name);
            return cell;
        }

        [MenuItem("Tools/Aevareth/Skills/Retire Unused Contact Sprite Slices")]
        public static void RetireUnusedContactSlices()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed scoped batch Editor.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var candidates = new Dictionary<string, Dictionary<long, string>>();
            foreach (var skill in BattleSkills.All)
            {
                var view = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(SkillPresentationPolishAuthoring.PrefabPath(skill.Id));
                if (view == null || !view.AuthoredSequence.UseParticleImpacts || view.AuthoredSequence.ImpactParticles.Length == 0)
                    throw new InvalidOperationException("Refine contacts before retiring atlas cells: " + skill.Id);
                if (skill.Id == AbyssalOrbAuthoring.Id || skill.Id == RootAegisAuthoring.Id) continue;
                // The canonical source layout uses rows three and four for ranged contact and dispersal.
                // Direct skills keep their fourth row for caster recovery. Support keeps its status template.
                int first = 8;
                int end = skill.Kind == SkillKind.Ranged ? 16 : 12;
                switch (skill.Id)
                {
                    case MoonclawRendAuthoring.Id: end = 16; break;
                    case SkyfangBlitzAuthoring.Id: first = 13; end = 16; break;
                    case LightningStrikeAuthoring.Id: first = 12; break;
                    case ThornbindAuthoring.Id: end = 10; break;
                    case VenomglassDartAuthoring.Id: end = 12; break;
                }
                string path = AssetDatabase.GetAssetPath(view.AuthoredSequence.Sprites[0].Frames[0]);
                if (!path.StartsWith("Assets/_Aevareth_Monster_Realm/Art/VFX/", StringComparison.Ordinal) ||
                    !path.EndsWith("-atlas.png", StringComparison.Ordinal))
                    throw new InvalidOperationException("Unexpected cast atlas: " + path + " for " + skill.Id);
                if (!candidates.TryGetValue(path, out var cells))
                    candidates.Add(path, cells = new Dictionary<long, string>());
                var cellArt = new HashSet<Sprite>();
                foreach (var sprite in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>())
                {
                    int cell = CellIndex(sprite.name);
                    if (cell < first || cell >= end) continue;
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out _, out long local);
                    cells[local] = sprite.name;
                    cellArt.Add(sprite);
                }
                // Seed Lance also used its final illustration as a particle stamp during flight.
                // Keep every charge/release sprite, but let procedural materials draw such flecks.
                cellArt.ExceptWith(view.AuthoredSequence.Sprites.SelectMany(t => t.Frames));
                if (view.AuthoredSequence.Particles.Any(t => t.System != null && UsesAnyStamp(t.System, cellArt)))
                {
                    string prefab = AssetDatabase.GetAssetPath(view);
                    var root = PrefabUtility.LoadPrefabContents(prefab);
                    try
                    {
                        if (ReplaceParticleStamps(root.GetComponent<SkillAuthoredSequence>(), cellArt) &&
                            PrefabUtility.SaveAsPrefabAsset(root, prefab) == null)
                            throw new InvalidOperationException("Cannot update particle stamp in " + prefab);
                    }
                    finally { PrefabUtility.UnloadPrefabContents(root); }
                }
            }
            ProtectReferencedCells(candidates);
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            int removed = 0, sheets = 0;
            foreach (var item in candidates.Where(p => p.Value.Count > 0))
            {
                string path = item.Key;
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
                provider.InitSpriteEditorDataProvider();
                var discarded = new HashSet<string>(item.Value.Values);
                var rects = provider.GetSpriteRects();
                var keep = rects.Where(rect => !discarded.Contains(rect.name)).ToArray();
                if (keep.Length < 8 || rects.Length - keep.Length != discarded.Count)
                    throw new InvalidOperationException("Unexpected slice layout at " + path);
                var original = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                    .Where(sprite => !discarded.Contains(sprite.name)).ToDictionary(sprite => sprite.name, LocalId);
                provider.SetSpriteRects(keep);
                provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                    keep.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
                provider.Apply();
                importer.SaveAndReimport();
                var main = AssetDatabase.LoadMainAssetAtPath(path);
                AssetDatabase.SetLabels(main, AssetDatabase.GetLabels(main).Append(SparseAtlasLabel).Distinct().ToArray());
                var survivors = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
                if (survivors.Length != original.Count || survivors.Any(s => !original.TryGetValue(s.name, out long id) || id != LocalId(s)))
                    throw new InvalidOperationException("Surviving sprite IDs changed in " + path);
                removed += discarded.Count;
                sheets++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"AEVARETH_CONTACT_SLICES_RETIRED: {removed} unreferenced contact sprites removed from {sheets} cast atlases.");
        }

        private static bool UsesAnyStamp(ParticleSystem system, HashSet<Sprite> sprites)
        {
            var sheet = system.textureSheetAnimation;
            return sheet.mode == ParticleSystemAnimationMode.Sprites &&
                Enumerable.Range(0, sheet.spriteCount).Any(i => sprites.Contains(sheet.GetSprite(i)));
        }

        private static long LocalId(Sprite sprite)
        {
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out _, out long id))
                throw new InvalidOperationException("Missing sprite identifier: " + sprite.name);
            return id;
        }

        private static void ProtectReferencedCells(Dictionary<string, Dictionary<long, string>> candidates)
        {
            var byGuid = candidates.ToDictionary(pair => AssetDatabase.AssetPathToGUID(pair.Key), pair => pair.Value);
            foreach (string path in AssetDatabase.GetAllAssetPaths())
            {
                if (!path.StartsWith("Assets/", StringComparison.Ordinal) || AssetDatabase.IsValidFolder(path)) continue;
                var sheets = AssetDatabase.GetDependencies(path, false).Where(dep => dep != path && candidates.ContainsKey(dep)).ToArray();
                if (sheets.Length == 0) continue;
                // Unknown binary consumers and atlas packers can refer to an entire sheet. Keep all its slices.
                using var reader = File.OpenText(path);
                if (reader.ReadLine()?.StartsWith("%YAML", StringComparison.Ordinal) != true ||
                    path.Contains(".spriteatlas", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (string sheet in sheets) candidates[sheet].Clear();
                    continue;
                }
                string data = reader.ReadToEnd();
                var accounted = new HashSet<string>();
                foreach (Match reference in SpriteReference.Matches(data))
                {
                    string guid = reference.Groups[2].Value;
                    if (!byGuid.TryGetValue(guid, out var cells)) continue;
                    accounted.Add(guid);
                    cells.Remove(long.Parse(reference.Groups[1].Value));
                }
                foreach (string sheet in sheets)
                    if (!accounted.Contains(AssetDatabase.AssetPathToGUID(sheet))) candidates[sheet].Clear();
            }
        }
    }
}
