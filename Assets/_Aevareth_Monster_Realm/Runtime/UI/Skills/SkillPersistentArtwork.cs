using System;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Prefab-owned loops and hit/exit art. Observes counters; never changes combat.</summary>
    [DisallowMultipleComponent]
    public sealed class SkillPersistentArtwork : MonoBehaviour
    {
        [Serializable] public sealed class LoopTrack
        {
            public Image Image;
            public Sprite[] Frames = Array.Empty<Sprite>();
            public Vector2 Position;
            public Vector2 Size = new Vector2(100,100);
            public int MinimumHits = 1;
            public float FramesPerSecond = 5, Phase, Bob = 7, Sway = 3;
            public Vector2 Drift;
            public float CycleSeconds = 2;
            [Range(0,1)] public float Opacity = 1;
            // Authored frontal barriers may breathe gently without spinning or changing hit logic.
            [Range(0, .15f)] public float ScalePulse;
            [Range(0, .5f)] public float OpacityPulse;
        }
        public LoopTrack[] Loops = Array.Empty<LoopTrack>();
        public Image Reaction;
        public Sprite[] ReactionFrames = Array.Empty<Sprite>();
        [Tooltip("How many reaction frames play on a normal absorb hit; zero retains the legacy full sequence.")]
        public int HitFrameCount;
        public Vector2 ReactionTravel = new Vector2(150,-100);
        public Vector2 ReactionOrigin = new Vector2(0,400);
        public Vector2 ExitTravel = new Vector2(0,-160);
        public int ExitStartFrame;
        public float ReactionDuration = .55f;
        public AudioSource Voice;
        public AudioClip HitCue, ExitCue;
        [Range(0,1)] public float Volume = .35f;
        public float ReferenceHeight = 400;
        private int _hits, _reactingHit;
        private float _hitAt = float.NegativeInfinity, _scale = 1, _direction = 1;
        private bool _exiting;
        private Vector2 _reactionOrigin;
        public int VisibleLoops { get { int n=0; foreach(var t in Loops) if(t.Image!=null && t.Image.enabled)n++; return n; } }
        public bool IsExiting => _exiting;

        public void SetCounter(int hits) { if(hits>_hits)_hitAt=float.NegativeInfinity; _hits=hits; _exiting=false; }
        public void Fit(float height, bool enemy = false)
        { _scale = Mathf.Clamp(height / Mathf.Max(1,ReferenceHeight),.6f,1.5f); _direction=enemy?-1:1; }
        public void React()
        {
            if(_hits<=0)return;
            _reactingHit=_hits; _hitAt=Time.unscaledTime;
            _reactionOrigin=ReactionOrigin;
            foreach(var t in Loops) if(t.MinimumHits==_hits) _reactionOrigin=t.Position;
            Play(HitCue);
        }
        public bool BeginExit()
        {
            if(_exiting)return true;
            if(Reaction==null || ReactionFrames.Length==0)return false;
            _exiting=true; _hits=0; _hitAt=Time.unscaledTime;
            _reactionOrigin=ReactionOrigin; Play(ExitCue);
            return true;
        }
        public void Sample(float time,bool reducedMotion,bool reducedFlash)
        {
            if(Voice!=null)
            {
                Voice.mute=AevarethUiPreferences.Muted;
                Voice.volume=Volume*AevarethUiPreferences.WorldSfxVolume;
            }
            float age=Time.unscaledTime-_hitAt;
            bool reacting=age>=0 && age<ReactionDuration;
            foreach(var t in Loops)
            {
                if(t.Image==null)continue;
                t.Image.enabled=!_exiting && _hits>=t.MinimumHits && !(reacting && t.MinimumHits==_reactingHit) && t.Frames.Length>0;
                if(!t.Image.enabled)continue;
                int frame=reducedMotion?0:Mathf.FloorToInt((time+t.Phase)*t.FramesPerSecond)%t.Frames.Length;
                t.Image.sprite=t.Frames[Mathf.Max(0,frame)];
                float wave=reducedMotion?0:Mathf.Sin((time+t.Phase)*2);
                var rect=t.Image.rectTransform;
                float drift=reducedMotion?0:Mathf.Repeat((time+t.Phase)/Mathf.Max(.1f,t.CycleSeconds),1);
                Vector2 position=(t.Position+Vector2.up*(wave*t.Bob)+t.Drift*drift)*_scale;
                rect.anchoredPosition=new Vector2(position.x*_direction,position.y);
                rect.sizeDelta=t.Size*_scale;
                rect.localRotation=Quaternion.Euler(0,0,wave*t.Sway);
                if(t.ScalePulse>0)rect.localScale=Vector3.one*
                    (1f+(reducedMotion?0f:t.ScalePulse*Mathf.Sin((time+t.Phase)*2f*Mathf.PI/Mathf.Max(.1f,t.CycleSeconds))));
                float shimmer=reducedMotion?0f:Mathf.Sin((time+t.Phase)*2f*Mathf.PI/Mathf.Max(.1f,t.CycleSeconds));
                var tint=t.Image.color;
                tint.a=Mathf.Clamp01(t.Opacity*(1f-t.OpacityPulse*.5f+shimmer*t.OpacityPulse*.5f))*(reducedFlash?.5f:1);
                t.Image.color=tint;
            }
            if(Reaction!=null)
            {
                Reaction.enabled=reacting && ReactionFrames.Length>0;
                if(Reaction.enabled)
                {
                    float u=Mathf.Clamp01(age/ReactionDuration);
                    // Shield hits should play the impact portion only; reserve the
                    // shattered/fading frames for the final consumed shield charge.
                    int first=_exiting?Mathf.Clamp(ExitStartFrame,0,ReactionFrames.Length-1):0;
                    int limit=_exiting?ReactionFrames.Length:
                        (HitFrameCount>0?Mathf.Clamp(HitFrameCount,1,ReactionFrames.Length):ReactionFrames.Length);
                    Reaction.sprite=ReactionFrames[Mathf.Min(limit-1,first+(int)(u*(limit-first)))];
                    Vector2 position=(_reactionOrigin+(reducedMotion?Vector2.zero:(_exiting?ExitTravel:ReactionTravel)*u))*_scale;
                    Reaction.rectTransform.anchoredPosition=new Vector2(position.x*_direction,position.y);
                    var tint=Reaction.color; tint.a=(1-u)*(reducedFlash?.5f:1); Reaction.color=tint;
                }
            }
            if(_exiting && !reacting) { Stop(); gameObject.SetActive(false); }
        }
        private void Play(AudioClip clip)
        {
            if(Voice==null || clip==null || AevarethUiPreferences.Muted)return;
            Voice.Stop(); Voice.volume=Volume*AevarethUiPreferences.WorldSfxVolume; Voice.clip=clip; Voice.Play();
        }
        public void Stop()
        {
            _hits=0; _exiting=false; _hitAt=float.NegativeInfinity;
            foreach(var t in Loops)if(t.Image!=null)t.Image.enabled=false;
            if(Reaction!=null)Reaction.enabled=false;
            if(Voice!=null)Voice.Stop();
        }
        private void OnDisable()=>Stop();
    }
}
