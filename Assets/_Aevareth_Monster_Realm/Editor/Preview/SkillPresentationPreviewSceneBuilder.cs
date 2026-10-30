using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    /// <summary>Captures actual authored skill prefab instances without starting combat or saving scenes.</summary>
    public static class SkillPresentationPreviewSceneBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private const string BattlePath = Root + "/Scenes/Battle/Battle.unity";
        private const int Width = 360;
        private const int Height = 640;
        private static readonly float[] Phases = { 0.17f, 0.40f, 0.56f, 0.78f };
        private static readonly string[] PhaseNames = { "charge", "release", "impact", "recovery" };

        [MenuItem("Tools/Aevareth/Render Actual Skill Prefab Previews")]
        public static void RenderPreviews()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Capture skill prefab previews outside Play Mode.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Skill preview capture requires clean saved editor scenes. Use the isolated validation project.");
            string output = OutputDirectory();
            SceneSetup[] previous = EditorSceneManager.GetSceneManagerSetup();
            var manifest = new CaptureManifest();
            try
            {
                Scene scene = EditorSceneManager.OpenScene(BattlePath, OpenSceneMode.Single);
                Canvas canvas = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>(true))
                    .Single(candidate => candidate.GetComponent<BattleScreen>() != null);
                BattleScreen screen = canvas.GetComponent<BattleScreen>();
                BattleStageLayout layout = canvas.GetComponent<BattleStageLayout>();
                BattleCinematicPlayer player = canvas.GetComponent<BattleCinematicPlayer>();
                if (layout == null || player == null || canvas.worldCamera == null)
                    throw new InvalidOperationException("Rebuild Battle with its native arena and cinematic player before capturing skill prefabs.");
                var cinematic = new SerializedObject(player);
                var catalog = cinematic.FindProperty("_catalog").objectReferenceValue as BattleSkillPresentationCatalog;
                var effectRoot = cinematic.FindProperty("_effectRoot").objectReferenceValue as RectTransform;
                var arena = cinematic.FindProperty("_arena").objectReferenceValue as RectTransform;
                if (catalog == null || catalog.Count != BattleSkills.All.Count || effectRoot == null || arena == null || !effectRoot.IsChildOf(arena))
                    throw new InvalidOperationException("The authored Battle scene must reference all skill prefabs inside its arena.");
                var view = new SerializedObject(screen);
                Image casterArt = view.FindProperty("_playerArt").objectReferenceValue as Image;
                Image targetArt = view.FindProperty("_enemyArt").objectReferenceValue as Image;
                Text message = view.FindProperty("_message").objectReferenceValue as Text;
                if (casterArt == null || targetArt == null)
                    throw new InvalidOperationException("The authored battle needs both grounded monster images.");
                MapDefinition[] maps = AssetDatabase.FindAssets("t:MapDefinition", new[] { Root + "/Data/Adventure/Maps" })
                    .Select(guid => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
                foreach (MapElement element in Elements.All)
                {
                    MapDefinition map = maps.Single(candidate => candidate != null && candidate.Element == element);
                    if (map.BattleArt == null || map.EncounterPool == null || map.EncounterPool.Length < 2)
                        throw new InvalidOperationException("Skill previews need the painted arena and native species for " + map.Id);
                    MonsterDefinition caster = map.EncounterPool[0];
                    MonsterDefinition target = map.EncounterPool[1];
                    screen.PreviewBattle(map, target, caster, false, MonsterGrowth.ExperienceForLevel(40), 40);
                    canvas.GetComponent<BattleEnvironmentMotion>()?.PreviewAt(1.4f);
                    string elementName = Elements.DisplayName(element).ToLowerInvariant();
                    string elementOutput = Path.Combine(output, elementName);
                    Directory.CreateDirectory(elementOutput);
                    var impacts = new List<string>();
                    var phases = new List<string>();
                    IReadOnlyList<BattleSkill> native = BattleSkills.NativeLearnset(element);
                    for (int index = 0; index < native.Count; index++)
                    {
                        BattleSkill skill = native[index];
                        BattleSkillPresentation prefab = catalog.Find(skill.Id);
                        if (prefab == null || prefab.Artwork == null || prefab.Graphic == null)
                            throw new InvalidOperationException("Missing authored skill art or graphic: " + skill.Id);
                        GameObject created = PrefabUtility.InstantiatePrefab(prefab.gameObject, effectRoot) as GameObject;
                        if (created == null) throw new InvalidOperationException("Cannot instantiate authored skill prefab: " + skill.Id);
                        try
                        {
                            BattleSkillPresentation instance = created.GetComponent<BattleSkillPresentation>();
                            RectTransform rect = created.GetComponent<RectTransform>();
                            Stretch(rect);
                            rect.localScale = Vector3.one;
                            rect.localRotation = Quaternion.identity;
                            instance.BeginCast(1, false);
                            instance.BeginCinematicCaster(casterArt, false);
                            if (!instance.GetComponentsInChildren<Image>(true).Any(image => image.sprite == prefab.Artwork))
                                throw new InvalidOperationException("Actual skill prefab has no rune image: " + skill.Id);
                            for (int phaseIndex = 0; phaseIndex < Phases.Length; phaseIndex++)
                            {
                                // Every authored move is inspected at all four presentation phases.
                                float phase = Phases[phaseIndex];
                                string phaseName = PhaseNames[phaseIndex];
                                string path = Path.Combine(elementOutput, skill.Id + "-" + phaseName + ".png");
                                if (message != null) message.text = skill.DisplayName + "  ·  " +
                                    skill.Kind + "  ·  " + phaseName.ToUpperInvariant();
                                Vector2 from = Vector2.zero;
                                Vector2 to = Vector2.zero;
                                RenderPreview(canvas, canvas.worldCamera, Width, Height, path, () =>
                                {
                                    from = layout.VisualCenter(casterArt);
                                    to = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield ?
                                        from : layout.VisualCenter(targetArt);
                                    // Sample after PortraitFrame and CanvasScaler changes, so no layout reset erases the effect.
                                    instance.Sample(from, to, instance.LocalTime(phase), false, false);
                                });
                                Mesh mesh = instance.Graphic.canvasRenderer.GetMesh();
                                if (mesh == null || mesh.vertexCount == 0)
                                    throw new InvalidOperationException("Actual prefab rendered no native geometry: " + skill.Id + " " + phaseName);
                                manifest.Frames.Add(new CaptureFrame
                                {
                                    SkillId = skill.Id, Element = Elements.DisplayName(element), Kind = skill.Kind.ToString(),
                                    Phase = phaseName, NormalizedTime = instance.LocalTime(phase), Seconds = instance.LocalTime(phase) * instance.Duration,
                                    DurationSeconds = instance.Duration, ReleaseSeconds = instance.Duration * instance.ReleaseTime,
                                    ImpactSeconds = instance.Duration * instance.ContactTime, Prefab = AssetDatabase.GetAssetPath(prefab),
                                    Artwork = AssetDatabase.GetAssetPath(prefab.Artwork), Image = path,
                                    From = from, To = to, VertexCount = mesh.vertexCount
                                });
                                if (phaseIndex == 2) impacts.Add(path);
                                if (index == 0) phases.Add(path);
                            }
                        }
                        finally { UnityEngine.Object.DestroyImmediate(created); }
                    }
                    WriteContactSheet(impacts, 3, Path.Combine(output, elementName + "-twelve-skill-impacts.png"));
                    WriteContactSheet(phases, 2, Path.Combine(output, elementName + "-four-cast-phases.png"));
                }
                File.WriteAllText(Path.Combine(output, "actual-prefab-capture-manifest.json"), JsonUtility.ToJson(manifest, true));
                WriteProvenance(output, catalog);
                Debug.Log("Rendered " + manifest.Frames.Count + " actual skill prefab frames and 20 contact sheets to " + output);
            }
            finally { RestoreScenes(previous); }
        }

        private static string OutputDirectory()
        {
            string configured = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            string parent = Path.GetFullPath(string.IsNullOrWhiteSpace(configured) ?
                Path.Combine(Application.dataPath, "../Logs/ElementalSkillPreviews") : configured);
            string output = Path.Combine(parent, "skill-prefabs");
            string assets = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            if ((output.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar).StartsWith(assets, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Skill preview evidence must be outside Assets.");
            Directory.CreateDirectory(output);
            return output;
        }

        private static void WriteContactSheet(IReadOnlyList<string> paths, int columns, string output)
        {
            int rows = (paths.Count + columns - 1) / columns;
            int width = Width * columns;
            var sheet = new Texture2D(width, Height * rows, TextureFormat.RGBA32, false);
            try
            {
                var pixels = new Color32[width * Height * rows];
                for (int i = 0; i < paths.Count; i++)
                {
                    var frame = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    try
                    {
                        if (!frame.LoadImage(File.ReadAllBytes(paths[i]), false) || frame.width != Width || frame.height != Height)
                            throw new InvalidOperationException("Invalid native skill capture: " + paths[i]);
                        Color32[] source = frame.GetPixels32();
                        int x = i % columns * Width;
                        int y = (rows - 1 - i / columns) * Height;
                        for (int row = 0; row < Height; row++)
                            Array.Copy(source, row * Width, pixels, (y + row) * width + x, Width);
                    }
                    finally { UnityEngine.Object.DestroyImmediate(frame); }
                }
                sheet.SetPixels32(pixels);
                sheet.Apply();
                File.WriteAllBytes(output, sheet.EncodeToPNG());
            }
            finally { UnityEngine.Object.DestroyImmediate(sheet); }
        }

        private static void WriteProvenance(string output, BattleSkillPresentationCatalog catalog)
        {
            var cues = new HashSet<string>(StringComparer.Ordinal);
            var audition = new StringBuilder("element,phase,seconds,asset\n");
            foreach (BattleSkill skill in BattleSkills.All)
            {
                BattleSkillPresentation prefab = catalog.Find(skill.Id);
                for (int phase = 0; phase < 5; phase++)
                {
                    AudioClip clip = phase == 4 ? prefab.RecoveryCue : prefab.Cue(phase);
                    if (clip == null) throw new InvalidOperationException("Missing authored audio cue " + phase + " for " + skill.Id);
                    string path = AssetDatabase.GetAssetPath(clip);
                    if (!cues.Add(path)) continue;
                    audition.Append(Elements.DisplayName(skill.Element)).Append(',')
                        .Append(phase == 0 ? "charge" : phase == 1 ? "release" : phase == 2 ? "impact" : phase == 3 ? "block" : "recovery").Append(',')
                        .Append(clip.length.ToString("F4", System.Globalization.CultureInfo.InvariantCulture)).Append(',').Append(path).Append('\n');
                }
            }
            File.WriteAllText(Path.Combine(output, "original-audio-audition.csv"), audition.ToString());
            File.WriteAllText(Path.Combine(output, "capture-provenance.txt"),
                "Actual Battle scene + serialized skill prefab catalog. Every frame instantiates a production prefab and its authored rune image.\n" +
                "480 frames: charge, release, impact and recovery for all 120 skills. 20 contact sheets.\n" +
                "Samples: charge .17, release .40, impact .56, recovery .78. Per-prefab phases are recorded in the manifest; cast lengths 1.18–1.50 seconds.\n" +
                "These are static native uGUI timeline samples. They do not capture live camera choreography or audio playback. No combat turn or save is started.\n" +
                "Glyphs are original procedural PNGs; effects combine retained native uGUI geometry with Particle System, Trail Renderer, Line Renderer, Animator and the shared Elemental Cast shader. WAVs are 600 original deterministic layered mono PCM textures synthesized by NativeSkillSoundBuilder; the 100 original source cues remain preserved.\n" +
                "Auditory review: play a live ranged/direct/shield cast per element, then a blocked cast; check phase transitions, mute, interruption and device volume. CSV lists all 600 authored cues. Physical-device audio remains untested.\n");
        }

        [Serializable]
        private sealed class CaptureManifest
        {
            public string Source = "Production Battle scene and actual serialized skill prefabs";
            public int Width = SkillPresentationPreviewSceneBuilder.Width;
            public int Height = SkillPresentationPreviewSceneBuilder.Height;
            public List<CaptureFrame> Frames = new List<CaptureFrame>();
        }

        [Serializable]
        private sealed class CaptureFrame
        {
            public string SkillId;
            public string Element;
            public string Kind;
            public string Phase;
            public float NormalizedTime;
            public float Seconds;
            public float DurationSeconds;
            public float ReleaseSeconds;
            public float ImpactSeconds;
            public string Prefab;
            public string Artwork;
            public string Image;
            public Vector2 From;
            public Vector2 To;
            public int VertexCount;
        }
    }
}
