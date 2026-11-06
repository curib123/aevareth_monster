using System;
using System.IO;
using System.Text.RegularExpressions;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.VFX;

namespace Aevareth.Editor
{
    /// <summary>Explicit authoring of a small contact burst from Unity's supported graph template.</summary>
    public static class SkillImpactGraphAuthoring
    {
        public const string GraphPath = "Assets/_Aevareth_Monster_Realm/Art/VFX/SkillImpactGlints.vfx";
        public const string ChildName = "GPU contact glints";
        private const string GlintSizeCurve = "'{\"frames\":[{\"time\":0,\"value\":0.3,\"inTangent\":0,\"outTangent\":0,\"tangentMode\":0},{\"time\":1,\"value\":0,\"inTangent\":-0.3,\"outTangent\":-0.3,\"tangentMode\":0}],\"preWrapMode\":8,\"postWrapMode\":8,\"version\":1}'";

        public static SkillImpactGraph Attach(GameObject root, float scale = 48f)
        {
            if (root.transform.Find(ChildName) != null)
                throw new InvalidOperationException("GPU impact child already exists: " + root.name);
            var graph = EnsureGraph();
            var child = new GameObject(ChildName);
            child.layer = root.layer;
            child.transform.SetParent(root.transform, false);
            // Flatten the optional accent in the portrait battle plane.
            child.transform.localScale = new Vector3(scale, scale, .01f);
            var effect = child.AddComponent<VisualEffect>();
            effect.visualEffectAsset = graph;
            effect.resetSeedOnPlay = false;
            effect.startSeed = 20261106;
            effect.pause = true;
            var renderer = effect.GetComponent<Renderer>();
            renderer.sortingOrder = 1004;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var view = child.AddComponent<SkillImpactGraph>();
            view.Configure(effect);
            return view;
        }

        public static VisualEffectAsset EnsureGraph()
        {
            var existing = AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(GraphPath);
            if (existing != null) return existing; // Inspector/graph edits remain designer-owned.
            if (File.Exists(GraphPath)) throw new InvalidOperationException("Existing impact graph failed to import.");
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.visualeffectgraph/package.json");
            if (package == null) throw new InvalidOperationException("Visual Effect Graph package is required.");
            string template = Path.Combine(package.resolvedPath, "Editor/Templates/Simple_Burst.vfx");
            string graph = File.ReadAllText(template).Replace("\r\n", "\n");
            // Template IDs are verified before writing. No reflection or private graph API is used.
            graph = ReplaceBlock(graph, "8926484042661614700", "  loopDuration: 1", "  loopDuration: 0");
            graph = ReplaceBlock(graph, "8926484042661614721", "  capacity: 128", "  capacity: 16");
            graph = ReplaceBlock(graph, "8926484042661614721", "  m_Space: 1", "  m_Space: 0");
            graph = ReplaceBlock(graph, "8926484042661614952", "  Composition: 2", "  Composition: 0");
            graph = Slot(graph, "8926484042661614704", "16");
            graph = Slot(graph, "8926484042661614723", ".18");
            graph = Slot(graph, "8926484042661614724", ".36");
            graph = Slot(graph, "8926484042661614918", "1.8");
            graph = Slot(graph, "8926484042661614919", "4.2");
            graph = Slot(graph, "8926484042661614930", "3");
            graph = Slot(graph, "8926484042661614923", "'{\"vector\":{\"x\":0,\"y\":-3,\"z\":0}}'");
            graph = Slot(graph, "8926484042661614880", "'{\"center\":{\"x\":0,\"y\":0,\"z\":0},\"size\":{\"x\":6,\"y\":6,\"z\":6}}'");
            graph = Slot(graph, "8926484042661614793", "'{\"colorKeys\":[{\"color\":{\"r\":1,\"g\":.93,\"b\":.7,\"a\":1},\"time\":0},{\"color\":{\"r\":.95,\"g\":.62,\"b\":.2,\"a\":1},\"time\":1}],\"alphaKeys\":[{\"alpha\":.65,\"time\":0},{\"alpha\":0,\"time\":1}],\"gradientMode\":0}'".Replace(":.", ":0."));
            graph = Slot(graph, "8926484042661614953", GlintSizeCurve);
            graph = graph.Replace("03_Simple_Burst", "SkillImpactGlints").Replace("m_Name: Simple_Burst", "m_Name: SkillImpactGlints")
                .Replace("title: Simple Burst", "title: Contact Glints - 16 particles")
                .Replace("m_CullingFlags: 3", "m_CullingFlags: 0");
            File.WriteAllText(GraphPath, graph);
            AssetDatabase.ImportAsset(GraphPath, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(GraphPath) ??
                throw new InvalidOperationException("Could not import authored contact VFX Graph.");
        }

        [MenuItem("Tools/Aevareth/Skills/Repair Contact Graph Clock Culling")]
        public static void RepairClockCulling()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string graph = File.ReadAllText(GraphPath);
            if (graph.Contains("m_CullingFlags: 0")) return;
            if (!graph.Contains("m_CullingFlags: 3") || !graph.Contains("capacity: 16"))
                throw new InvalidOperationException("Unrecognized authored contact graph; preserve designer edits.");
            // Camera visibility is established after the first contact sample. Culling
            // that first simulation can otherwise prevent its own bounds becoming visible.
            File.WriteAllText(GraphPath, graph.Replace("m_CullingFlags: 3", "m_CullingFlags: 0"));
            AssetDatabase.ImportAsset(GraphPath, ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("AEVARETH_CONTACT_GRAPH_CLOCK_CULLING_REPAIRED");
        }

        [MenuItem("Tools/Aevareth/Skills/Repair Contact Graph Particle Size")]
        public static void RepairParticleSize()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string graph = File.ReadAllText(GraphPath);
            bool alreadyAuthored = false;
            string repaired = EditBlock(graph, "8926484042661614952", block =>
            {
                alreadyAuthored = block.Contains("  Composition: 0");
                if (alreadyAuthored) return block;
                if (!block.Contains("  attribute: size") || !block.Contains("  Composition: 2"))
                    throw new InvalidOperationException("Unrecognized contact graph size; preserve designer edits.");
                return block.Replace("  Composition: 2", "  Composition: 0");
            });
            if (alreadyAuthored) return;
            if (!graph.Contains("\"value\":0.12"))
                throw new InvalidOperationException("The contact graph size curve has been customized.");
            // The template multiplies Unity's default size of 0.1. Authored units
            // must overwrite it, otherwise these glints become subpixel at portrait resolution.
            repaired = Slot(repaired, "8926484042661614953", GlintSizeCurve);
            File.WriteAllText(GraphPath, repaired);
            AssetDatabase.ImportAsset(GraphPath, ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("AEVARETH_CONTACT_GRAPH_PARTICLE_SIZE_REPAIRED");
        }

        private static string Slot(string graph, string id, string value)
        {
            return EditBlock(graph, id, block =>
            {
                var match = Regex.Match(block, @"(?m)^      m_SerializableObject: .*\r?$");
                if (!match.Success) throw new InvalidOperationException("Missing VFX template slot " + id);
                return block.Substring(0, match.Index) + "      m_SerializableObject: " + value + block.Substring(match.Index + match.Length);
            });
        }

        private static string ReplaceBlock(string graph, string id, string before, string after) =>
            EditBlock(graph, id, block => block.Contains(before) ? block.Replace(before, after) :
                throw new InvalidOperationException("VFX template changed at " + id));

        private static string EditBlock(string graph, string id, Func<string, string> edit)
        {
            var match = Regex.Match(graph, @"(?ms)^--- !u!114 &" + id + @"\n.*?(?=^--- !u!|\z)");
            if (!match.Success) throw new InvalidOperationException("Unsupported VFX template identity: " + id);
            return graph.Substring(0, match.Index) + edit(match.Value) + graph.Substring(match.Index + match.Length);
        }
    }
}
