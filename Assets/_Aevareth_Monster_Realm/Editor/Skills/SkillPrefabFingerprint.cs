using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>
    /// Hashes every serialized property of a cast prefab's original content: the presentation and sequence (excluding
    /// tracks a polish pass appends), each original child's components, and the original children's relative order.
    /// A baseline written before an additive pass proves afterwards that original frames, timing, positions, curves,
    /// particles and references are unchanged. Never runs on import or startup.
    /// </summary>
    public static class SkillPrefabFingerprint
    {
        public const string FixturePath = "Assets/_Aevareth_Monster_Realm/Tests/Fixtures/SkillPresentation/original-cast-fingerprints.json";

        [Serializable] public sealed class Entry { public string Key, Hash; }
        [Serializable] public sealed class Skill { public string Id, ReleaseFrameHash; public int OriginalParticles; public string[] Children = new string[0]; public Entry[] Entries = new Entry[0]; }
        [Serializable] public sealed class Fixture { public Skill[] Skills = new Skill[0]; }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.SkillPrefabFingerprint.WriteBaselineBatch (before an additive pass).</summary>
        public static void WriteBaselineBatch()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var fixture = new Fixture { Skills = SkillShaderParticlePolishAuthoring.SkillIds.Select(id =>
            {
                var owner = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(SkillPresentationPolishAuthoring.PrefabPath(id));
                if (owner == null || owner.AuthoredSequence == null) throw new InvalidOperationException("Missing cast prefab: " + id);
                if (owner.AuthoredSequence.Glows.Length > 0) throw new InvalidOperationException("The baseline must be taken before the glow pass: " + id);
                var children = Enumerable.Range(0, owner.transform.childCount).Select(i => owner.transform.GetChild(i).name).ToArray();
                var captured = Capture(id, owner.gameObject, owner.AuthoredSequence.Particles.Length, children);
                captured.ReleaseFrameHash = ReleaseFrames(owner.AuthoredSequence);
                return captured;
            }).ToArray() };
            Directory.CreateDirectory(Path.GetDirectoryName(FixturePath));
            File.WriteAllText(FixturePath, JsonUtility.ToJson(fixture, true));
            AssetDatabase.ImportAsset(FixturePath);
            Debug.Log("AEVARETH_SKILL_FINGERPRINTS_WRITTEN: " + fixture.Skills.Length + " original cast prefabs.");
        }

        public static Fixture LoadBaseline() =>
            File.Exists(FixturePath) ? JsonUtility.FromJson<Fixture>(File.ReadAllText(FixturePath)) : null;

        /// <summary>Fingerprint of the original content only. Children outside <paramref name="originalChildren"/> are ignored.</summary>
        public static Skill Capture(string id, GameObject root, int originalParticles, IReadOnlyCollection<string> originalChildren)
        {
            var original = new HashSet<string>(originalChildren);
            var entries = new List<Entry>();
            var order = new List<string>();
            var seen = new Dictionary<string, int>();
            for (int i = 0; i < root.transform.childCount; i++)
            {
                var child = root.transform.GetChild(i);
                if (!original.Contains(child.name)) continue;
                int occurrence = seen.TryGetValue(child.name, out int n) ? n + 1 : 0;
                seen[child.name] = occurrence;
                string name = occurrence == 0 ? child.name : child.name + "#" + occurrence;
                order.Add(name);
                AddComponents(entries, name, child.gameObject, root, originalParticles, isRoot: false);
            }
            AddComponents(entries, "<root>", root, root, originalParticles, isRoot: true);
            entries.Add(new Entry { Key = "<children order>", Hash = Sha(string.Join("\n", order)) });
            return new Skill { Id = id, OriginalParticles = originalParticles, Children = originalChildren.ToArray(), Entries = entries.ToArray() };
        }

        public static string ReleaseFrames(SkillAuthoredSequence score)
        {
            return Sha(string.Join("\n", score.Sprites.Select(track => track.Image.name + "=" +
                string.Join(",", track.Frames.Select(sprite => Reference(sprite, score.gameObject))))));
        }

        /// <summary>Keys whose hash differs from the baseline (empty when every original is intact).</summary>
        public static string[] Differences(Skill baseline, Skill current)
        {
            var now = current.Entries.ToDictionary(e => e.Key, e => e.Hash);
            var differences = baseline.Entries.Where(e => !now.TryGetValue(e.Key, out string hash) || hash != e.Hash).Select(e => e.Key).ToList();
            differences.AddRange(current.Entries.Select(e => e.Key).Except(baseline.Entries.Select(e => e.Key)).Select(k => "unexpected " + k));
            return differences.ToArray();
        }

        private static void AddComponents(List<Entry> entries, string name, GameObject go, GameObject root, int originalParticles, bool isRoot)
        {
            var counts = new Dictionary<Type, int>();
            foreach (var component in go.GetComponents<Component>())
            {
                if (component == null) continue;
                var type = component.GetType();
                int index = counts.TryGetValue(type, out int n) ? n + 1 : 0;
                counts[type] = index;
                entries.Add(new Entry { Key = name + "/" + type.Name + (index > 0 ? "#" + index : ""), Hash = Sha(Describe(component, root, originalParticles, isRoot)) });
            }
        }

        private static string Describe(Component component, GameObject root, int originalParticles, bool isRoot)
        {
            var text = new StringBuilder();
            var data = new SerializedObject(component);
            var it = data.GetIterator();
            bool enter = true;
            bool sequence = component is SkillAuthoredSequence;
            while (it.Next(enter))
            {
                enter = true;
                string path = it.propertyPath;
                // Appended by additive polish passes: glows, their quality gate and particle tracks past the original count.
                if (sequence && (path == "Glows" || path.StartsWith("Glows.", StringComparison.Ordinal) || path == "GlowMinimumQuality" ||
                    path == "Particles.Array.size" || IsAppendedParticle(path, originalParticles))) { enter = false; continue; }
                // Hierarchy bookkeeping changes when children are added; original order is checked separately.
                if (isRoot && component is Transform && (path == "m_Children" || path.StartsWith("m_Children.", StringComparison.Ordinal))) { enter = false; continue; }
                switch (it.propertyType)
                {
                    case SerializedPropertyType.ObjectReference:
                        text.Append(path).Append('=').Append(Reference(it.objectReferenceValue, root)).Append('\n'); break;
                    case SerializedPropertyType.Float:
                        text.Append(path).Append('=').Append(it.floatValue.ToString("R", CultureInfo.InvariantCulture)).Append('\n'); break;
                    case SerializedPropertyType.Integer: case SerializedPropertyType.LayerMask: case SerializedPropertyType.ArraySize:
                    case SerializedPropertyType.Character:
                        text.Append(path).Append('=').Append(it.longValue).Append('\n'); break;
                    case SerializedPropertyType.Boolean:
                        text.Append(path).Append('=').Append(it.boolValue).Append('\n'); break;
                    case SerializedPropertyType.Enum:
                        text.Append(path).Append('=').Append(it.intValue).Append('\n'); break;
                    case SerializedPropertyType.String:
                        text.Append(path).Append('=').Append(it.stringValue).Append('\n'); break;
                    case SerializedPropertyType.AnimationCurve:
                        text.Append(path).Append('=').Append(Curve(it.animationCurveValue)).Append('\n'); enter = false; break;
                    case SerializedPropertyType.Gradient:
                        text.Append(path).Append('=').Append(GradientText(it.gradientValue)).Append('\n'); enter = false; break;
                    case SerializedPropertyType.Color:
                        var c = it.colorValue; text.Append(path).Append('=').Append(F(c.r)).Append(',').Append(F(c.g)).Append(',').Append(F(c.b)).Append(',').Append(F(c.a)).Append('\n'); enter = false; break;
                    default:
                        if (!it.hasChildren) text.Append(path).Append(":").Append(it.propertyType).Append('\n');
                        break;
                }
            }
            return text.ToString();
        }

        private static bool IsAppendedParticle(string path, int originalParticles)
        {
            const string prefix = "Particles.Array.data[";
            if (!path.StartsWith(prefix, StringComparison.Ordinal)) return false;
            int close = path.IndexOf(']', prefix.Length);
            return close > prefix.Length && int.TryParse(path.Substring(prefix.Length, close - prefix.Length), out int index) && index >= originalParticles;
        }

        private static string Reference(Object value, GameObject root)
        {
            if (value == null) return "null";
            Transform owner = value is Component component ? component.transform : value is GameObject go ? go.transform : null;
            if (owner != null && (owner == root.transform || owner.IsChildOf(root.transform)))
                return "~/" + RelativePath(owner, root.transform) + ":" + value.GetType().Name;
            return AssetDatabase.TryGetGUIDAndLocalFileIdentifier(value, out string guid, out long local) ? guid + ":" + local : value.GetType().Name + ":" + value.name;
        }

        private static string RelativePath(Transform transform, Transform root)
        {
            var names = new List<string>();
            for (var t = transform; t != null && t != root; t = t.parent) names.Add(t.name);
            names.Reverse();
            return string.Join("/", names);
        }

        private static string Curve(AnimationCurve curve)
        {
            if (curve == null) return "null";
            var text = new StringBuilder();
            text.Append((int)curve.preWrapMode).Append('|').Append((int)curve.postWrapMode);
            foreach (var key in curve.keys)
                text.Append('|').Append(F(key.time)).Append(',').Append(F(key.value)).Append(',').Append(F(key.inTangent)).Append(',')
                    .Append(F(key.outTangent)).Append(',').Append(F(key.inWeight)).Append(',').Append(F(key.outWeight)).Append(',').Append((int)key.weightedMode);
            return text.ToString();
        }

        private static string GradientText(Gradient gradient)
        {
            if (gradient == null) return "null";
            var text = new StringBuilder();
            text.Append((int)gradient.mode);
            foreach (var key in gradient.colorKeys) text.Append("|c").Append(F(key.time)).Append(',').Append(F(key.color.r)).Append(',').Append(F(key.color.g)).Append(',').Append(F(key.color.b));
            foreach (var key in gradient.alphaKeys) text.Append("|a").Append(F(key.time)).Append(',').Append(F(key.alpha));
            return text.ToString();
        }

        private static string F(float value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static string Sha(string text)
        {
            using (var sha = SHA1.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").ToLowerInvariant();
        }
    }
}
