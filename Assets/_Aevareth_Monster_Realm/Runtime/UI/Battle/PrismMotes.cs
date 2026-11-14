using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>
    /// Elemental energy motes for the Prism capture and summon sequences. The particle system, its material, size, colour and noise are
    /// authored in the scene; this only places single emissions (a trail, a burst, a stream into or out of the Prism, a convergence)
    /// in world space. It never touches gameplay and holds no per-frame allocations, a fixed particle budget keeps Android cheap.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PrismMotes : MonoBehaviour
    {
        [SerializeField] private ParticleSystem _system;
        [Tooltip("Particles emitted by one call at most; the system's own Max Particles is the hard budget.")]
        [SerializeField, Min(1)] private int _maxPerCall = 18;
        [SerializeField] private Vector2 _sizeRange = new Vector2(26f, 52f);

        public bool IsConfigured => _system != null;
        public int LiveCount => _system != null ? _system.particleCount : 0;

        public void Configure(ParticleSystem system) => _system = system;

        // Per-call cap, thinned by the graphics tier (High keeps every mote); a requested emission always shows one mote.
        private int Budget(int count) => count <= 0 ? 0 :
            Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(count, _maxPerCall) * GraphicsQualityService.ParticleDensity));

        private void OnEnable() => Prepare();
        private void OnDisable() => Clear();

        private void Prepare()
        {
            if (_system == null) return;
            var emission = _system.emission; emission.enabled = false;
            if (!_system.isPlaying) _system.Play(true);
        }

        private bool Ready { get { if (_system == null) return false; if (!_system.isPlaying) Prepare(); return true; } }

        private void Emit(Vector3 fromWorld, Vector3 toWorld, float life, Color color, float size)
        {
            var from = _system.transform.InverseTransformPoint(fromWorld);
            var to = _system.transform.InverseTransformPoint(toWorld);
            var emit = new ParticleSystem.EmitParams
            {
                position = from, velocity = (to - from) / Mathf.Max(.05f, life), startLifetime = life,
                startColor = color, startSize = size, applyShapeToPosition = false
            };
            _system.Emit(emit, 1);
        }

        private float RandomSize() => Random.Range(_sizeRange.x, _sizeRange.y);

        /// <summary>A short, subtle trail: a few motes left behind a moving Prism.</summary>
        public void Trail(Vector3 world, Vector3 behindWorld, int count, float life, Color color)
        {
            if (!Ready) return;
            count = Budget(count);
            for (int i = 0; i < count; i++)
                Emit(world + Random.insideUnitSphere * 6f, Vector3.Lerp(world, behindWorld, Random.Range(.5f, 1f)), life, color, RandomSize() * .6f);
        }

        /// <summary>A controlled radial burst, for a Prism opening or a successful capture's glow.</summary>
        public void Burst(Vector3 centerWorld, int count, float radius, float life, Color color)
        {
            if (!Ready) return;
            count = Budget(count);
            for (int i = 0; i < count; i++)
            {
                Vector2 direction = Random.insideUnitCircle.normalized;
                Emit(centerWorld, centerWorld + (Vector3)(direction * radius * Random.Range(.55f, 1f)), life, color, RandomSize());
            }
        }

        /// <summary>Motes drawn from a monster body toward the Prism (absorption), or from the Prism back to the monster (release).</summary>
        public void Stream(Vector3 fromWorld, Vector3 toWorld, int count, float spread, float life, Color color)
        {
            if (!Ready) return;
            count = Budget(count);
            for (int i = 0; i < count; i++)
                Emit(fromWorld + (Vector3)(Random.insideUnitCircle * spread), toWorld + Random.insideUnitSphere * 5f, life, color, RandomSize());
        }

        /// <summary>Motes gathering from a ring into one point, for a monster materialising from energy.</summary>
        public void Converge(Vector3 centerWorld, int count, float radius, float life, Color color)
        {
            if (!Ready) return;
            count = Budget(count);
            for (int i = 0; i < count; i++)
                Emit(centerWorld + (Vector3)(Random.insideUnitCircle.normalized * radius * Random.Range(.6f, 1f)), centerWorld, life, color, RandomSize());
        }

        public void Clear() { if (_system != null) _system.Clear(true); }
    }
}
