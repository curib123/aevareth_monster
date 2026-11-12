using System;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Isolated presentation preview: never opens/saves a scene or starts a battle.</summary>
    public sealed class SkillPrefabStudio : EditorWindow
    {
        private PreviewRenderUtility _preview;
        private BattleSkillPresentation _prefab, _instance;
        private GameObject _root;
        private Image _caster, _receiver;
        private Sprite _casterSprite, _receiverSprite;
        private float _time;
        private bool _playing, _reduced, _blocked, _mirrored, _sounds;
        private double _lastUpdate;

        [MenuItem("Tools/Aevareth/Skill Prefab Studio")]
        public static void Open() => GetWindow<SkillPrefabStudio>("Skill Prefab Studio");

        private void OnEnable()
        {
            EditorApplication.update += Tick;
            _lastUpdate = EditorApplication.timeSinceStartup;
            AdoptSelection();
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            DisposePreview();
        }

        private void OnSelectionChange() { AdoptSelection(); Repaint(); }

        private void AdoptSelection()
        {
            var selected = Selection.activeObject as GameObject;
            var candidate = selected != null ? selected.GetComponent<BattleSkillPresentation>() : null;
            if (candidate != null && EditorUtility.IsPersistent(candidate)) SetPrefab(candidate);
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox("Select any skill prefab. Scrub its authored timeline independently of combat. Preview objects live in a disposable preview scene; player saves and active scenes are never used.", MessageType.Info);
            var next = (BattleSkillPresentation)EditorGUILayout.ObjectField("Skill prefab", _prefab, typeof(BattleSkillPresentation), false);
            if (next != _prefab) SetPrefab(next);
            _casterSprite = (Sprite)EditorGUILayout.ObjectField("Caster art (optional)", _casterSprite, typeof(Sprite), false);
            _receiverSprite = (Sprite)EditorGUILayout.ObjectField("Receiver art (optional)", _receiverSprite, typeof(Sprite), false);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(_playing ? "Pause" : "Play")) { _playing = !_playing; _lastUpdate = EditorApplication.timeSinceStartup; }
                if (GUILayout.Button("Reset")) { _playing = false; _time = 0; _instance?.ResetEffect(); }
                if (GUILayout.Button("Reload edited prefab")) Rebuild();
            }
            _time = EditorGUILayout.Slider("Cast progress", _time, 0, 1);
            using (new EditorGUILayout.HorizontalScope())
            {
                _reduced = EditorGUILayout.ToggleLeft("Reduced motion", _reduced);
                _blocked = EditorGUILayout.ToggleLeft("Blocked", _blocked);
                _mirrored = EditorGUILayout.ToggleLeft("Enemy caster", _mirrored);
            }
            if (_instance == null) return;
            EditorGUILayout.LabelField("Release / Contact / Recovery", string.Format("{0:F2}s / {1:F2}s / {2:F2}s", _prefab.ReleaseTime * _prefab.Duration, _prefab.ContactTime * _prefab.Duration, _prefab.RecoveryTime * _prefab.Duration));
            _sounds = EditorGUILayout.Foldout(_sounds, "Sound cues (select a clip to audition in Inspector)");
            if (_sounds)
            {
                string[] labels = { "Charge", "Release", "Impact", "Block", "Recovery" };
                for (int i = 0; i < labels.Length; i++)
                    EditorGUILayout.ObjectField(labels[i], i == 4 ? _prefab.RecoveryCue : _prefab.Cue(i), typeof(AudioClip), false);
            }
            Rect space = GUILayoutUtility.GetRect(180, 2000, 180, 2000, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            float width = Mathf.Min(space.width, space.height * 9f / 16f);
            Rect frame = new Rect(space.center.x - width / 2, space.y, width, width * 16f / 9f);
            if (Event.current.type != EventType.Repaint || width < 2) return;
            Vector2 from = _mirrored ? new Vector2(800, 1330) : new Vector2(310, 1040);
            Vector2 to = _mirrored ? new Vector2(310, 1040) : new Vector2(800, 1330);
            BattleSkill skill = BattleSkills.Find(_prefab.SkillId);
            bool self = skill != null && (skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield);
            _caster.sprite = _casterSprite != null ? _casterSprite : _prefab.Artwork;
            _receiver.sprite = _receiverSprite != null ? _receiverSprite : _prefab.Artwork;
            ResetActor(_caster, from);
            ResetActor(_receiver, to);
            Vector2 strike = PreviewStrikeDisplacement(from, to);
            var score = _instance.AuthoredSequence;
            // Preview actors pivot at their centers. Their reference-space positions
            // include the canvas origin, which is not an offset inside the actor.
            if (score != null) score.ConfigureCasterMotion(strike, Vector2.zero, _mirrored);
            _instance.BeginCinematicCaster(_caster, _mirrored);
            _instance.Sample(from, self ? from : to, _time, _reduced, _blocked);
            var cameraFrame = SamplePreviewChoreography(skill, score, strike);
            float zoom = Mathf.Max(.01f, cameraFrame.Zoom);
            _preview.camera.orthographicSize = .96f / zoom;
            Quaternion inverseTilt = Quaternion.Euler(0, 0, -cameraFrame.Tilt);
            Vector3 cameraPosition = inverseTilt * new Vector3(-cameraFrame.Pan.x, -cameraFrame.Pan.y, 0) * (.001f / zoom);
            cameraPosition.z = -10f;
            _preview.camera.transform.position = cameraPosition;
            _preview.camera.transform.rotation = inverseTilt;
            Canvas.ForceUpdateCanvases();
            _preview.BeginPreview(frame, GUIStyle.none);
            _preview.Render(true);
            Texture result = _preview.EndPreview();
            GUI.DrawTexture(frame, result, ScaleMode.StretchToFill, false);
        }

        private static void ResetActor(Image actor, Vector2 position)
        {
            actor.rectTransform.anchoredPosition = position - new Vector2(540, 960);
            actor.rectTransform.localRotation = Quaternion.identity;
            actor.rectTransform.localScale = Vector3.one;
            actor.color = new Color(1, 1, 1, .65f);
        }

        private Vector2 PreviewStrikeDisplacement(Vector2 from, Vector2 to)
        {
            Vector2 separation = to - from;
            float horizontal = Mathf.Abs(separation.x);
            if (horizontal < .001f) return Vector2.zero;
            // The isolated studio uses fixed actor rectangles rather than a production
            // BattleStageLayout; keep those rectangles apart with the same 16px gap.
            float clearance = (_caster.rectTransform.rect.width + _receiver.rectTransform.rect.width) * .5f + 16;
            return separation * Mathf.Min(.78f, Mathf.Max(0, horizontal - clearance) / horizontal);
        }

        private SkillCinematicFrame SamplePreviewChoreography(BattleSkill skill, SkillAuthoredSequence score, Vector2 strike) =>
            SampleAuthoredPreview(skill, score, strike, _instance, _caster, _receiver, _time, _mirrored, _reduced, _blocked);

        internal static SkillCinematicFrame SampleAuthoredPreview(BattleSkill skill, SkillAuthoredSequence score, Vector2 strike,
            BattleSkillPresentation instance, Image caster, Image receiver, float time, bool mirrored, bool reduced, bool blocked)
        {
            // Scrubbing is stateless: each frame starts from both actors' base poses.
            bool attacking = skill != null && (skill.Kind == SkillKind.Ranged || skill.Kind == SkillKind.Direct ||
                skill.Kind == SkillKind.Debuff && skill.PowerPercent > 0);
            var profile = instance.CinematicProfile;
            var cameraFrame = profile == null ? SkillCinematicFrame.Neutral : profile.Sample(instance.CanonicalTime(time), mirrored, false, reduced, AevarethUiPreferences.ReducedFlash);
            if (score != null)
            {
                cameraFrame = SkillCinematicFrame.Neutral;
                if (reduced) return cameraFrame;
                float direction = mirrored ? -1 : 1;
                caster.rectTransform.anchoredPosition += Vector2.up * score.CasterLift.Evaluate(time) + strike * score.CasterAdvance.Evaluate(time);
                caster.rectTransform.localRotation = Quaternion.Euler(0, 0, score.CasterLean.Evaluate(time) * direction);
                caster.rectTransform.localScale = new Vector3(Mathf.Clamp(score.CasterScaleX.Evaluate(time),.85f,1.15f),Mathf.Clamp(score.CasterScaleY.Evaluate(time),.85f,1.15f),1);
                cameraFrame = score.EvaluateCamera(time, instance.Duration, mirrored);
                if (attacking && time >= instance.ContactTime && time < 1)
                {
                    float kick = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(instance.ContactTime, instance.ContactTime + .08f, time));
                    if (score.AuthoredTargetReaction)
                    {
                        float weight = blocked ? .18f : 1;
                        receiver.rectTransform.anchoredPosition += new Vector2(
                            direction * Mathf.Clamp(score.TargetRecoil.Evaluate(time) * weight, -64, 64),
                            Mathf.Clamp(score.TargetLift.Evaluate(time) * weight, 0, 48));
                        receiver.rectTransform.localRotation = Quaternion.Euler(0, 0,
                            Mathf.Clamp(score.TargetLean.Evaluate(time) * weight, -12, 12) * direction);
                        receiver.rectTransform.localScale = new Vector3(
                            Mathf.Clamp(1 + (score.TargetScaleX.Evaluate(time) - 1) * weight, .85f, 1.15f),
                            Mathf.Clamp(1 + (score.TargetScaleY.Evaluate(time) - 1) * weight, .85f, 1.15f), 1);
                    }
                    else receiver.rectTransform.anchoredPosition += new Vector2(direction * (blocked ? 5 : 18), 4) * kick;
                    float shake = Mathf.Clamp(score.CameraShake.Evaluate(time), 0, 12) * (blocked ? .25f : 1);
                    float phase = (time - instance.ContactTime) * instance.Duration * 80;
                    cameraFrame.Pan += new Vector2(Mathf.Cos(phase) * direction, Mathf.Sin(phase * .73f) * .6f) * shake;
                    if (!AevarethUiPreferences.ReducedFlash)
                        receiver.color = Color.Lerp(receiver.color, BattleSkillGraphic.ElementColor(skill.Element), kick * .35f);
                }
            }
            float strength = instance.CameraStrength * BattleCinematicPlayer.ContactCameraWeight(
                time, instance.ContactTime, instance.Duration, attacking);
            cameraFrame.Zoom = Mathf.Lerp(1, cameraFrame.Zoom, strength);
            cameraFrame.Pan *= strength;
            cameraFrame.Tilt *= strength;
            return cameraFrame;
        }

        private void SetPrefab(BattleSkillPresentation prefab) { _prefab = prefab; _time = 0; Rebuild(); }

        private void Rebuild()
        {
            DisposePreview();
            if (_prefab == null) return;
            _preview = new PreviewRenderUtility();
            var camera = _preview.camera;
            camera.cameraType = CameraType.Game;
            camera.orthographic = true; camera.orthographicSize = .96f;
            camera.transform.position = new Vector3(0, 0, -10);
            camera.nearClipPlane = .01f; camera.farClipPlane = 100;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.025f, .035f, .055f);
            _root = new GameObject("Independent Skill Preview", typeof(RectTransform), typeof(Canvas));
            _preview.AddSingleGO(_root);
            var canvas = _root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace; canvas.worldCamera = camera;
            // The same per-vertex channels as the battle cast canvas, so elemental glow layers preview as in battle.
            canvas.additionalShaderChannels |= SkillShaderParticlePolishAuthoring.GlowChannels;
            var rect = (RectTransform)_root.transform; rect.sizeDelta = new Vector2(1080, 1920); rect.localScale = Vector3.one * .001f;
            _caster = Actor("Caster"); _receiver = Actor("Receiver");
            _instance = Instantiate(_prefab, rect, false);
            var effect = (RectTransform)_instance.transform;
            effect.anchorMin = Vector2.zero; effect.anchorMax = Vector2.one;
            effect.offsetMin = effect.offsetMax = Vector2.zero; effect.localScale = Vector3.one;
            // The preview always shows the glow layers, whatever the Editor's own quality level.
            if (_instance.AuthoredSequence != null) _instance.AuthoredSequence.GlowMinimumQuality = 0;
            _instance.BeginCast(1, false);
        }

        private Image Actor(string label)
        {
            var go = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(_root.transform, false);
            var image = go.GetComponent<Image>(); image.rectTransform.sizeDelta = new Vector2(210, 230);
            image.preserveAspect = true; image.raycastTarget = false; image.color = new Color(1, 1, 1, .65f);
            return image;
        }

        private void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (_playing && _instance != null)
            {
                _time += (float)(now - _lastUpdate) / _instance.Duration;
                if (_time >= 1) { _time = 1; _playing = false; }
                Repaint();
            }
            _lastUpdate = now;
        }

        private void DisposePreview()
        {
            if (_instance != null) _instance.ResetEffect();
            _preview?.Cleanup(); _preview = null; _root = null; _instance = null;
        }
    }
}
