using System;
using UnityEngine;

namespace Aevareth.UI
{
    [CreateAssetMenu(menuName = "Aevareth/Presentation/Journey Cinematic")]
    public sealed class JourneyCinematicSequence : ScriptableObject
    {
        [Serializable]
        public sealed class Shot
        {
            [Min(.5f)] public float Seconds = 4;
            public Sprite Environment, Landmark, Companion;
            public bool ShowFirstBond;
            public bool Silhouette;
            public string Heading;
            [TextArea] public string Caption;
            public Color Light = Color.white;
            public HeroMotion Motion = HeroMotion.Drift;
            public string Sound;
        }

        public enum HeroMotion { Drift, Approach, Still }
        public string Music;
        public Shot[] Shots = Array.Empty<Shot>();

        public float Duration
        {
            get
            {
                float duration = 0;
                foreach (var shot in Shots)
                    if (shot != null) duration += Mathf.Max(.5f, shot.Seconds);
                return duration;
            }
        }
    }
}
