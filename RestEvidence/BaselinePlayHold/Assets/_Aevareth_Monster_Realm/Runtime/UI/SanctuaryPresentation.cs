using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Bounded farm ambience using the shared leaf and firefly artwork.</summary>
    public sealed class SanctuaryPresentation : MonoBehaviour
    {
        [SerializeField] private BattleAtmosphereGraphic _motes;
        private float _clock, _sample;
        public void Configure(BattleAtmosphereGraphic motes) { _motes=motes; }
        private void OnEnable() { _clock=_sample=0; }
        private void OnDisable() { if(_motes != null) _motes.Sample(0,0); }
        private void Update()
        {
            if(_motes==null) return;
            bool reduced = PlayerPrefs.GetInt("Aevareth.Presentation.ReducedMotion",0)!=0;
            _clock += Time.unscaledDeltaTime; _sample += Time.unscaledDeltaTime;
            if(_sample<1f/30f) return; _sample=0;
            _motes.Sample(reduced ? 0 : _clock,reduced ? 0 : .5f);
        }
    }
}
