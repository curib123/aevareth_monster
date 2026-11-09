using System;
using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    public enum MonsterSizeContext { Interface, Card, Home, Detail, Sanctuary, Shop, Dialogue, Progression, Result, Identity, SkillCutIn, Battle, World }

    /// <summary>Shared visual growth, independent of combat stats and texture padding.</summary>
    [CreateAssetMenu(menuName = "Aevareth/UI/Monster Stage Sizing")]
    public sealed class MonsterStageSizing : ScriptableObject
    {
        [Tooltip("Visible silhouette multipliers for stages one through five.")]
        public float[] StageScales = { .5f, .67f, .85f, 1.1f, 1.4f };
        [Tooltip("Reference bounds in course world units, before the stage multiplier.")]
        public Vector2 WorldReferenceSize = new Vector2(2.5f, 2.5f);
        [Header("Battle-inspired full-screen monster portraits")]
        [Tooltip("Width of full Home and Monster View portrait artwork relative to the safe viewport.")]
        [Range(.1f, 1f)] public float HeroViewportWidth = .86f;
        [Tooltip("Height of full Home and Monster View portrait artwork relative to the safe viewport.")]
        [Range(.1f, .8f)] public float HeroViewportHeight = .4f;
        [Tooltip("Extra size for early forms on the large Home and Monster View portrait only. Battle and compact cards remain unchanged.")]
        public float[] HeroStageBoosts = { 2.25f, 1.85f, 1.55f, 1.25f, 1f };

        [Serializable] public struct SpriteForm { public Sprite Sprite; public MonsterDefinition Monster; public int Stage; }
        [Serializable] public struct FamilyAdjustment
        {
            public MonsterDefinition Monster;
            [Range(.25f, 2f)] public float Scale;
        }
        [Serializable] public struct StageAdjustment
        {
            public MonsterDefinition Monster;
            [Min(1)] public int Stage;
            [Range(.1f, 2f)] public float Scale;
        }
        [Serializable] public struct SpriteAdjustment
        {
            public Sprite Sprite;
            public bool OverrideVisibleBounds;
            public Rect VisibleBounds;
            public bool OverrideGroundContact;
            public Vector2 GroundContact;
        }
        [Serializable] public struct ContextSetting { public MonsterSizeContext Context; [Range(.1f, 1f)] public float Fill; }

        [Tooltip("Explicitly baked by the monster author; no texture reads or catalog searches at runtime.")]
        public SpriteForm[] Forms = Array.Empty<SpriteForm>();
        [Tooltip("Whole-family tuning. Applied before the common stage ratio, so large forms never plateau at the slot limit.")]
        public FamilyAdjustment[] FamilyAdjustments = Array.Empty<FamilyAdjustment>();
        [Tooltip("Optional visual size for an existing family stage. Does not change evolution requirements or combat stats.")]
        public StageAdjustment[] StageAdjustments = Array.Empty<StageAdjustment>();
        [Tooltip("Optional artist body bounds and natural ground contacts in normalized sprite coordinates. Original artwork stays unchanged.")]
        public SpriteAdjustment[] SpriteAdjustments = Array.Empty<SpriteAdjustment>();
        public ContextSetting[] Contexts = {
            new ContextSetting { Context = MonsterSizeContext.Interface, Fill = .9f },
            new ContextSetting { Context = MonsterSizeContext.Battle, Fill = .9f },
            new ContextSetting { Context = MonsterSizeContext.World, Fill = .8f }
        };
        private Dictionary<Sprite, SpriteForm> _forms;
        private Dictionary<MonsterDefinition, Vector2> _envelopes;
        private Dictionary<Sprite, Rect> _visibleOverrides;
        private Dictionary<Sprite, Vector2> _groundOverrides;
        private CommerceUiTheme _theme;

        /// <summary>
        /// Shared near-side Battle World silhouette footprint for large portrait displays.
        /// Home and the full Monster View use the same target; individual panels may
        /// reduce it only when their actual available artwork space is smaller.
        /// Units are in the caller's responsive UI coordinate space.
        /// </summary>
        public static Vector2 BattleReferencePortraitMaximum(Vector2 viewport, Vector2 available)
        {
            if (viewport.x <= 0f || viewport.y <= 0f || available.x <= 0f || available.y <= 0f)
                return Vector2.zero;
            // Reference sizing is authored in the shared Inspector policy, not
            // separately hard-coded in each presentation screen.
            var sizing = Load();
            float width = sizing != null ? sizing.HeroViewportWidth : .86f;
            float height = sizing != null ? sizing.HeroViewportHeight : .4f;
            return new Vector2(
                Mathf.Min(viewport.x * Mathf.Clamp(width, .1f, 1f), available.x),
                Mathf.Min(viewport.y * Mathf.Clamp(height, .1f, .8f), available.y));
        }

        public float ForStage(int stage) => StageScales != null && StageScales.Length > 0
            && Positive(StageScales[Mathf.Clamp(stage - 1, 0, StageScales.Length - 1)])
            ? Mathf.Clamp(StageScales[Mathf.Clamp(stage - 1, 0, StageScales.Length - 1)], .1f, 2f) : 1f;
        public float ForStage(MonsterDefinition monster, int stage)
        {
            if (monster != null && StageAdjustments != null)
                foreach (var setting in StageAdjustments)
                    if (setting.Monster == monster && setting.Stage == stage && Positive(setting.Scale))
                        return Mathf.Clamp(setting.Scale, .1f, 2f);
            return ForStage(stage);
        }
        public float MaximumScaleFor(MonsterDefinition monster)
        {
            if (monster == null) return MaximumScale;
            float largest = .1f;
            for (int stage = 1; stage <= Mathf.Max(1, monster.EvolutionFront?.Length ?? 0); stage++)
                largest = Mathf.Max(largest, ForStage(monster, stage));
            return largest;
        }
        public float MaximumScale
        {
            get
            {
                float largest = .1f;
                for (int stage = 1; stage <= Mathf.Max(5, StageScales?.Length ?? 0); stage++) largest = Mathf.Max(largest, ForStage(stage));
                return largest;
            }
        }
        public Vector2 WorldSize(int stage) => WorldSize(null, stage);
        public Vector2 WorldSize(MonsterDefinition monster, int stage) => WorldReferenceSize * ForStage(monster, stage) * FamilyFill(monster, MonsterSizeContext.World);

        public bool TryGetForm(Sprite sprite, out SpriteForm form)
        {
            EnsureLookup();
            if (sprite != null && _forms.TryGetValue(sprite, out form)) return true;
            form = default; return false;
        }
        public bool TryGetForm(Sprite sprite, out MonsterDefinition monster, out int stage)
        {
            bool found = TryGetForm(sprite, out SpriteForm form);
            monster = form.Monster; stage = found ? form.Stage : 1; return found;
        }

        public Rect VisibleBounds(Sprite sprite, Rect fallback)
        {
            EnsureAdjustmentLookups();
            if (sprite != null && _visibleOverrides.TryGetValue(sprite, out Rect overridden)) return overridden;
            if (sprite == null && SpriteAdjustments != null)
                foreach (var adjustment in SpriteAdjustments)
                    if (adjustment.Sprite == null && adjustment.OverrideVisibleBounds && ValidRect(adjustment.VisibleBounds)) return adjustment.VisibleBounds;
            if (_theme == null) _theme = CommerceUiTheme.Load();
            if (sprite != null && TryGetForm(sprite, out _) && _theme != null && _theme.TryVisibleBounds(sprite, out Rect authored)) fallback = authored;
            return ValidRect(fallback) ? fallback : new Rect(0, 0, 1, 1);
        }

        public Vector2 GroundContact(Sprite sprite, Rect visible)
        {
            EnsureAdjustmentLookups();
            if (sprite != null && _groundOverrides.TryGetValue(sprite, out Vector2 overridden)) return overridden;
            if (sprite == null && SpriteAdjustments != null)
                foreach (var adjustment in SpriteAdjustments)
                    if (adjustment.Sprite == null && adjustment.OverrideGroundContact && UnitPoint(adjustment.GroundContact)) return adjustment.GroundContact;
            return new Vector2(visible.center.x, visible.yMin);
        }

        /// <summary>Full image size in its authored slot. A family shares one framing envelope across every stage and facing.</summary>
        public Vector2 FitSpriteSize(Sprite sprite, Rect fallback, Vector2 maximum, MonsterSizeContext context = MonsterSizeContext.Interface)
        {
            if (sprite == null || !Positive(maximum.x) || !Positive(maximum.y)) return Vector2.zero;
            Rect visible = VisibleBounds(sprite, fallback);
            Vector2 pixels = sprite.rect.size, body = Vector2.Scale(pixels, visible.size);
            if (!TryGetForm(sprite, out SpriteForm form))
                // Unregistered preview/legacy sprites must obey the same slot fill as
                // registered battle monsters instead of appearing oversized.
                return pixels * (Mathf.Min(maximum.x / body.x, maximum.y / body.y) * FamilyFill(null, context));
            Vector2 envelope = Envelope(form.Monster);
            float extent = Mathf.Min(maximum.x / envelope.x, maximum.y / envelope.y);
            float stage = ForStage(form.Monster, form.Stage) / MaximumScaleFor(form.Monster);
            return pixels * (extent * stage * FamilyFill(form.Monster, context) / Mathf.Max(body.x, body.y));
        }

        /// <summary>
        /// Full Home / Codex-detail artwork uses the battle family's shared visible
        /// bounds, with an authored low-form readability boost. This does NOT change
        /// evolution, smaller cards, exploration colliders, or actual battle sizing.
        /// </summary>
        public Vector2 FitHeroSpriteSize(Sprite sprite, Rect fallback, Vector2 maximum, MonsterSizeContext context)
        {
            Vector2 fitted = FitSpriteSize(sprite, fallback, maximum, context);
            if (sprite == null || fitted.x <= 0f || fitted.y <= 0f ||
                !TryGetForm(sprite, out SpriteForm form)) return fitted;
            int index = form.Stage - 1;
            float boost = HeroStageBoosts != null && index >= 0 && index < HeroStageBoosts.Length &&
                Positive(HeroStageBoosts[index]) ? HeroStageBoosts[index] : 1f;
            // A three-stage family reaches its last form sooner than a five-stage
            // family. Relative growth, not a fixed five-stage multiplier, must
            // limit card enlargement or early forms would become larger than
            // their evolved forms. Keep compact collection portraits readable.
            float relativeStage = Mathf.Clamp01(
                ForStage(form.Monster, form.Stage) / Mathf.Max(.001f, MaximumScaleFor(form.Monster)));
            float readableFraction = Mathf.Lerp(.70f, 1f, relativeStage);
            boost = Mathf.Min(boost, readableFraction / Mathf.Max(.001f, relativeStage));
            Rect body = VisibleBounds(sprite, fallback);
            // Clamp after the stage-specific boost so unusual aspect ratios and
            // artist overrides can never push the silhouette outside its slot.
            float capacity = Mathf.Min(maximum.x / (fitted.x * body.width),
                maximum.y / (fitted.y * body.height));
            return fitted * Mathf.Min(boost, Mathf.Max(0f, capacity));
        }

        private Vector2 Envelope(MonsterDefinition monster)
        {
            EnsureLookup();
            if (_theme == null) _theme = CommerceUiTheme.Load();
            if (_envelopes.TryGetValue(monster, out Vector2 cached)) return cached;
            Vector2 size = Vector2.zero;
            foreach (var form in _forms.Values)
            {
                if (form.Monster != monster) continue;
                bool knownBounds = _theme != null && _theme.TryVisibleBounds(form.Sprite, out _);
                if (SpriteAdjustments != null)
                    foreach (var adjustment in SpriteAdjustments)
                        if (adjustment.Sprite == form.Sprite && adjustment.OverrideVisibleBounds && ValidRect(adjustment.VisibleBounds)) knownBounds = true;
                // New forms can supply caller bounds before the explicit bounds bake. Reserve
                // both axes until those bounds are known for every form in the family.
                if (!knownBounds) { size = Vector2.one; break; }
                Vector2 body = Vector2.Scale(form.Sprite.rect.size, VisibleBounds(form.Sprite, new Rect(0, 0, 1, 1)).size);
                size = Vector2.Max(size, body / Mathf.Max(body.x, body.y));
            }
            if (size.x <= 0 || size.y <= 0) size = Vector2.one;
            _envelopes.Add(monster, size); return size;
        }

        private float FamilyFill(MonsterDefinition monster, MonsterSizeContext context)
        {
            // Battle World is the visual-size baseline for every monster UI socket.
            // A screen can still opt into its own Inspector fill; exploration keeps
            // a smaller world-space default for camera and collision clearance.
            float fill = context == MonsterSizeContext.World ? .8f : .9f;
            if (Contexts != null)
            {
                if (context != MonsterSizeContext.World)
                    foreach (var setting in Contexts)
                        if (setting.Context == MonsterSizeContext.Battle && Positive(setting.Fill))
                        { fill = setting.Fill; break; }
                foreach (var setting in Contexts)
                    if (setting.Context == context && Positive(setting.Fill))
                    { fill = setting.Fill; break; }
            }
            float adjustment = 1f;
            if (FamilyAdjustments != null)
                foreach (var setting in FamilyAdjustments) if (setting.Monster == monster && Positive(setting.Scale)) { adjustment = setting.Scale; break; }
            return Mathf.Clamp(fill * adjustment, .025f, 1f);
        }

        // Index the author's sprite overrides once, keeping first-valid-entry precedence.
        // The public InvalidateCache method already handles Inspector and authoring updates.
        private void EnsureAdjustmentLookups()
        {
            if (_visibleOverrides != null && _groundOverrides != null) return;
            int capacity = SpriteAdjustments?.Length ?? 0;
            var visible = new Dictionary<Sprite, Rect>(capacity);
            var ground = new Dictionary<Sprite, Vector2>(capacity);
            if (SpriteAdjustments != null)
                foreach (var adjustment in SpriteAdjustments)
                {
                    Sprite key = adjustment.Sprite;
                    if (key == null) continue;
                    if (adjustment.OverrideVisibleBounds && ValidRect(adjustment.VisibleBounds) && !visible.ContainsKey(key))
                        visible.Add(key, adjustment.VisibleBounds);
                    if (adjustment.OverrideGroundContact && UnitPoint(adjustment.GroundContact) && !ground.ContainsKey(key))
                        ground.Add(key, adjustment.GroundContact);
                }
            _visibleOverrides = visible;
            _groundOverrides = ground;
        }

        private void EnsureLookup()
        {
            if (_forms != null) return;
            _forms = new Dictionary<Sprite, SpriteForm>(); _envelopes = new Dictionary<MonsterDefinition, Vector2>();
            if (Forms == null) return;
            foreach (var form in Forms)
                if (form.Sprite != null && form.Monster != null && form.Stage > 0 && !_forms.ContainsKey(form.Sprite)) _forms.Add(form.Sprite, form);
        }
        public void InvalidateCache() { _forms = null; _envelopes = null; _theme = null; _visibleOverrides = null; _groundOverrides = null; }
        private void OnEnable() => InvalidateCache();
        private void OnValidate() => InvalidateCache();

        public bool IsValid(out string error)
        {
            error = null;
            if (StageScales == null || StageScales.Length < 5) error = "Author at least five increasing stage sizes.";
            else for (int i = 0; i < StageScales.Length; i++)
                if (!Positive(StageScales[i]) || StageScales[i] < .1f || StageScales[i] > 2f || i > 0 && StageScales[i] <= StageScales[i - 1])
                { error = "Stage sizes must be finite, increasing and between 0.1 and 2."; break; }
            if (error != null) return false;
            if (!Positive(WorldReferenceSize.x) || !Positive(WorldReferenceSize.y)) error = "World reference dimensions must be positive and finite.";
            if (!Positive(HeroViewportWidth) || HeroViewportWidth > 1f ||
                !Positive(HeroViewportHeight) || HeroViewportHeight > .8f)
                error = "Hero viewport width and height must be finite, positive fractions.";
            if (HeroStageBoosts == null || HeroStageBoosts.Length < 5)
                error = "Author five positive hero portrait boosts.";
            else
                for (int i = 0; i < 5; i++)
                {
                    if (!Positive(HeroStageBoosts[i]) || HeroStageBoosts[i] > 3f ||
                        (i > 0 && ForStage(i + 1) * HeroStageBoosts[i] <= ForStage(i) * HeroStageBoosts[i - 1]))
                    { error = "Hero stage boosts must preserve visible evolution growth."; break; }
                }
            var sprites = new HashSet<Sprite>();
            if (Forms == null || FamilyAdjustments == null || StageAdjustments == null || SpriteAdjustments == null || Contexts == null) error = "Sizing tables cannot be null.";
            if (error != null) return false;
            foreach (var form in Forms)
                if (form.Sprite == null || form.Monster == null || form.Stage < 1 || form.Stage > StageScales.Length || !sprites.Add(form.Sprite))
                { error = "Each sprite needs one valid family and stage."; return false; }
            var families = new HashSet<MonsterDefinition>();
            foreach (var adjustment in FamilyAdjustments)
                if (adjustment.Monster == null || !Positive(adjustment.Scale) || !families.Add(adjustment.Monster))
                { error = "Family adjustments need a unique family and positive finite scale."; return false; }
            var stageKeys = new HashSet<(MonsterDefinition, int)>();
            foreach (var adjustment in StageAdjustments)
            {
                int count = adjustment.Monster != null ? Mathf.Max(1, adjustment.Monster.EvolutionFront?.Length ?? 0) : 0;
                if (adjustment.Monster == null || adjustment.Stage < 1 || adjustment.Stage > count ||
                    !Positive(adjustment.Scale) || adjustment.Scale < .1f || adjustment.Scale > 2f ||
                    !stageKeys.Add((adjustment.Monster, adjustment.Stage)))
                { error = "Stage sizes need a unique existing family stage and a finite scale between 0.1 and 2."; return false; }
                for (int stage = 2; stage <= count; stage++)
                    if (ForStage(adjustment.Monster, stage) <= ForStage(adjustment.Monster, stage - 1))
                    { error = "Authored sizes must increase across each family's existing stages."; return false; }
            }
            sprites.Clear();
            foreach (var adjustment in SpriteAdjustments)
                if (adjustment.Sprite == null || !sprites.Add(adjustment.Sprite) ||
                    adjustment.OverrideVisibleBounds && !ValidRect(adjustment.VisibleBounds) ||
                    adjustment.OverrideGroundContact && !UnitPoint(adjustment.GroundContact))
                { error = "Body and ground overrides must use finite normalized sprite coordinates."; return false; }
            var contexts = new HashSet<MonsterSizeContext>();
            foreach (var setting in Contexts)
                if (!Enum.IsDefined(typeof(MonsterSizeContext), setting.Context) || !Positive(setting.Fill) || setting.Fill > 1f || !contexts.Add(setting.Context))
                { error = "Context fills must be unique, positive and no greater than one."; return false; }
            return true;
        }
        private static bool Positive(float value) => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool UnitPoint(Vector2 point) => !float.IsNaN(point.x) && !float.IsNaN(point.y) && point.x >= 0f && point.x <= 1f && point.y >= 0f && point.y <= 1f;
        private static bool ValidRect(Rect rect) => Positive(rect.width) && Positive(rect.height) && UnitPoint(rect.min) && UnitPoint(rect.max);
        public static MonsterStageSizing Load() => Resources.Load<MonsterStageSizing>("Aevareth/UI/MonsterStageSizing");
    }
}
