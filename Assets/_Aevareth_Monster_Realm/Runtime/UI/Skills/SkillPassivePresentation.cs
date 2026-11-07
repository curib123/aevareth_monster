using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Quiet indicator of an existing passive; never grants stats or executes a skill.</summary>
    public sealed class SkillPassivePresentation : MonoBehaviour
    {
        public ElementalVfxPreset Preset; // Retained Electric design and cue for compatibility.
        [Tooltip("One authored visual palette per element. Keep these references on the saved prefab.")]
        public ElementalVfxPreset[] ElementPresets = Array.Empty<ElementalVfxPreset>();
        public Image Sigil, Spark;
        public Text Caption;
        public AudioSource Voice;
        public AudioClip ActivationCue;
        public float Clearance = 28;
        private ElementalVfxPreset _selectedPreset;
        private Sprite _originalSigil, _originalSpark;
        private bool _hasOriginalArtwork;
        public ElementalVfxPreset SelectedPreset => _selectedPreset;

        public ElementalVfxPreset FindPreset(MapElement element)
        {
            if (ElementPresets != null)
                foreach (var palette in ElementPresets)
                    if (palette != null && palette.Element == element) return palette;
            return Preset != null && Preset.Element == element ? Preset : null;
        }

        private MonsterDefinition _monster;
        private int _fighterSlot = -1;
        private Image _actor;
        private BattleStageLayout _layout;
        private PassiveKind _passive;
        private bool _visible, _active;
        private float _activatedAt = float.NegativeInfinity;

        public void Bind(MonsterDefinition monster, int hp, int maxHp, Image actor, BattleStageLayout layout,
            int fighterSlot = -1)
        {
            var nextPreset = monster != null ? FindPreset(monster.Element) : null;
            // The same MonsterDefinition can occupy different party slots; sprite Images
            // are reused when switching. Track slot identity as well as the definition.
            bool changed = _monster != monster || _fighterSlot != fighterSlot || _actor != actor ||
                _passive != (monster != null ? monster.Passive : PassiveKind.None) ||
                _selectedPreset != nextPreset;
            _monster = monster;
            _fighterSlot = fighterSlot;
            _actor = actor; _layout = layout;
            _passive = monster != null ? monster.Passive : PassiveKind.None;
            _selectedPreset = nextPreset;
            // Retain original Electric sprites when this reusable prefab is first bound.
            // For other elements, use only already-authored sprite references from their presets.
            if (!_hasOriginalArtwork)
            {
                _originalSigil = Sigil != null ? Sigil.sprite : null;
                _originalSpark = Spark != null ? Spark.sprite : null;
                _hasOriginalArtwork = true;
            }
            if (changed)
            {
                bool originalStyle = nextPreset == null || nextPreset == Preset;
                if (Sigil != null)
                    Sigil.sprite = originalStyle ? _originalSigil : nextPreset.ImpactMask != null ?
                        nextPreset.ImpactMask : _originalSigil;
                if (Spark != null)
                    Spark.sprite = originalStyle ? _originalSpark : nextPreset.DeliveryMask != null ?
                        nextPreset.DeliveryMask : _originalSpark;
            }
            _visible = monster != null && _selectedPreset != null && _passive != PassiveKind.None && hp > 0;
            bool active = _visible && IsFunctionallyActive(_passive, hp, maxHp);
            // A disappearing or replaced monster cannot leave its old passive cue playing.
            if (Voice != null && (changed || (!active && _active))) Voice.Stop();
            if (active && (!_active || changed))
            {
                _activatedAt = Time.unscaledTime;
                // The retained cue was authored for Electric; do not reuse it on other elements.
                if (Voice != null && ActivationCue != null && _selectedPreset == Preset && !AevarethUiPreferences.Muted)
                { Voice.volume = .12f * AevarethUiPreferences.WorldSfxVolume; Voice.PlayOneShot(ActivationCue); }
            }
            _active = active;
            if (Caption != null) Caption.text = _passive + (_active ? "" : " · dormant");
        }

        public static bool IsFunctionallyActive(PassiveKind passive, int hp, int maxHp)
        {
            if (hp <= 0 || maxHp <= 0 || passive == PassiveKind.None) return false;
            if (passive == PassiveKind.Momentum) return (long)hp * 2 > maxHp;
            if (passive == PassiveKind.LastStand) return (long)hp * 100 < (long)maxHp * 35;
            return true;
        }

        public void Sample(float time, bool reducedMotion, bool reducedFlash)
        {
            bool visible = _visible && _selectedPreset != null && _actor != null && _actor.isActiveAndEnabled && _actor.color.a > .5f;
            if (Sigil != null) Sigil.enabled = visible;
            if (Spark != null) Spark.enabled = visible && _active;
            if (Caption != null) Caption.enabled = visible;
            if (!visible) return;
            float height = _layout != null ? (_layout.VisualCenter(_actor).y - _actor.rectTransform.anchoredPosition.y) * 2 : _actor.rectTransform.rect.height;
            transform.position = _actor.rectTransform.position;
            var rect = (RectTransform)transform;
            rect.anchoredPosition += Vector2.up * (height + Clearance);
            float pulse = reducedMotion ? 0 : Mathf.Sin(time * 2.4f);
            float flash = Mathf.Clamp01(1 - (Time.unscaledTime - _activatedAt) / .5f);
            var tint = _active ? _selectedPreset.Secondary : new Color(.42f,.45f,.48f);
            tint.a = (reducedFlash ? .3f : .62f) + (reducedFlash ? 0 : flash * .2f);
            if (Sigil != null)
            {
                Sigil.color = tint;
                Sigil.rectTransform.localRotation = Quaternion.Euler(0,0,reducedMotion ? 0 : time * 16);
                Sigil.rectTransform.localScale = Vector3.one * (1 + pulse * .045f + (reducedMotion ? 0 : flash * .15f));
            }
            if (Spark != null) { var color = _selectedPreset.Primary; color.a = tint.a * (.65f + .15f * pulse); Spark.color = color; }
            if (Voice != null) Voice.mute = AevarethUiPreferences.Muted;
        }

        public void Clear()
        {
            _visible = _active = false; _monster = null; _fighterSlot = -1; _actor = null; _passive = PassiveKind.None; _selectedPreset = null;
            if (Sigil != null)
            {
                Sigil.enabled = false;
                if (_hasOriginalArtwork) Sigil.sprite = _originalSigil;
            }
            if (Spark != null)
            {
                Spark.enabled = false;
                if (_hasOriginalArtwork) Spark.sprite = _originalSpark;
            }
            if (Caption != null) Caption.enabled = false;
            if (Voice != null) Voice.Stop();
        }
        private void OnDisable() => Clear();
    }
}
