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
            [Tooltip("Size of the idle loop after head fitting. Hit and exit drawings keep their authored scale.")]
            [Range(.1f, 1f)] public float IdleScale = 1f;
            [Tooltip("Horizontal offset in fitted idle widths, mirrored for the opposing fighter. Reactions retain their own origin.")]
            [Range(-2f, 2f)] public float IdleHeadOffsetX;
            public int MinimumHits = 1;
            public float FramesPerSecond = 5, Phase, Bob = 7, Sway = 3;
            public Vector2 Drift;
            public float CycleSeconds = 2;
            [Range(0,1)] public float Opacity = 1;
            // Authored barriers may breathe gently without spinning or changing hit logic.
            [Range(0, .15f)] public float ScalePulse;
            [Range(0, .5f)] public float OpacityPulse;
        }
        public LoopTrack[] Loops = Array.Empty<LoopTrack>();
        public Image Reaction;
        public Sprite[] ReactionFrames = Array.Empty<Sprite>();
        [Tooltip("How many reaction frames play on a normal absorb hit; zero retains the legacy full sequence.")]
        public int HitFrameCount;
        [Tooltip("Hide the persistent loop briefly while its hit reaction plays, to avoid stacked artwork.")]
        public bool HideLoopDuringReaction;
        public Vector2 ReactionTravel = new Vector2(150,-100);
        public Vector2 ReactionOrigin = new Vector2(0,400);
        public Vector2 ExitTravel = new Vector2(0,-160);
        public int ExitStartFrame;
        public float ReactionDuration = .55f;
        public AudioSource Voice;
        public AudioClip HitCue, ExitCue;
        [Range(0,1)] public float Volume = .35f;
        public float ReferenceHeight = 400;
        [Tooltip("This skill's own size multiplier on top of the Battle status controller's baseline effect scale. 1 keeps the baseline; tune each Buff, Debuff and Shield to its art.")]
        [Range(.25f, 2f)] public float EffectScale = 1f;
        [Tooltip("Position this artwork entirely above the monster silhouette, rather than over its body.")]
        public bool FollowMonsterHead;
        [Min(0f)] public float HeadGap = 12f;
        [Tooltip("Share of the frame's height, at its top, that is transparent. Lets large effects use the free space above a monster without being shrunk for padding.")]
        [Range(0f, .6f)] public float TransparentTopMargin = .3f;
        private float _visibleTop;
        // Size multiplier and the horizontal limits (in this artwork's local space) that keep enlarged effects on screen.
        private float _sizeScale = 1f, _minX = float.NegativeInfinity, _maxX = float.PositiveInfinity, _maxTop = float.PositiveInfinity;
        private int _hits, _reactingHit;
        private float _hitAt = float.NegativeInfinity, _scale = 1, _direction = 1;
        private bool _exiting, _artDelegated;
        private Vector2 _reactionOrigin;
        public int VisibleLoops { get { int n=0; foreach(var t in Loops) if(t.Image!=null && t.Image.enabled)n++; return n; } }
        public bool IsExiting => _exiting;
        private float _fade = 1f;
        /// <summary>Quiet presentation-only opacity multiplier used while another support replaces this effect.</summary>
        public void SetFade(float fade) => _fade = Mathf.Clamp01(fade);

        public void SetCounter(int hits, bool artDelegated = false)
        {
            if (hits > _hits) _hitAt = float.NegativeInfinity;
            _hits = hits;
            _exiting = false;
            _artDelegated = artDelegated;
        }
        public void Fit(float height, bool enemy = false, float visibleTop = 0f, float sizeScale = 1f,
            float minX = float.NegativeInfinity, float maxX = float.PositiveInfinity, float maxTop = float.PositiveInfinity)
        {
            _scale = Mathf.Clamp(height / Mathf.Max(1, ReferenceHeight), .6f, 1.5f);
            _direction = enemy ? -1 : 1;
            _visibleTop = visibleTop;
            _sizeScale = Mathf.Max(.1f, sizeScale * EffectScale);
            _minX = minX; _maxX = maxX; _maxTop = maxTop;
        }

        /// <summary>Keeps an enlarged sprite inside the horizontal limits; a sprite wider than the space centres in it.</summary>
        private float ClampX(float x, float width)
        {
            float half = width * .5f, low = _minX + half, high = _maxX - half;
            return low <= high ? Mathf.Clamp(x, low, high) : (_minX + _maxX) * .5f;
        }

        // Place head-anchored effects directly above the visible silhouette.
        // Do not take the maximum of the authored Y and the head: that makes
        // smaller monsters' shields hover far too high above their heads.
        private Vector2 FittedSize(Vector2 authoredSize)
        {
            Vector2 size=authoredSize*_scale*_sizeScale;
            if(FollowMonsterHead)
            {
                // Large debuff sheets originally wrapped the monster's ankles.
                // Present the same frames as compact overhead effects instead.
                // The compact limit grows with the configured effect size.
                float fit=Mathf.Min(1f,Mathf.Min(180f*_sizeScale/Mathf.Max(1f,size.x),
                    190f*_sizeScale/Mathf.Max(1f,size.y)));
                size*=fit;
                // Never let the visible art reach into a HUD panel above the monster: shrink only as far as the free
                // space requires. Authored frames keep transparent padding above their art, so that margin may
                // extend into the panel area (TransparentTopMargin of the frame) without covering anything.
                if(_maxTop<float.PositiveInfinity)
                {
                    float room=_maxTop-(_visibleTop+Mathf.Max(0f,HeadGap)*_scale+4f);
                    float visibleHeight=size.y*(1f-TransparentTopMargin);
                    if(visibleHeight>room)size*=Mathf.Clamp(room/Mathf.Max(1f,visibleHeight),.3f,1f);
                }
            }
            return size;
        }

        private Vector2 DisplayPosition(Vector2 authored, Vector2 size)
        {
            Vector2 position=authored*_scale*_sizeScale;
            if(FollowMonsterHead)
                position.y=_visibleTop+Mathf.Max(0f,HeadGap)*_scale+
                    size.y*.5f+3f;
            return position;
        }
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
                t.Image.enabled=!_artDelegated && !_exiting && _hits>=t.MinimumHits &&
                    !(reacting && (HideLoopDuringReaction || t.MinimumHits==_reactingHit)) &&
                    t.Frames.Length>0;
                if(!t.Image.enabled)continue;
                int frame=reducedMotion?0:Mathf.FloorToInt((time+t.Phase)*t.FramesPerSecond)%t.Frames.Length;
                t.Image.sprite=t.Frames[Mathf.Max(0,frame)];
                float wave=reducedMotion?0:Mathf.Sin((time+t.Phase)*2);
                var rect=t.Image.rectTransform;
                float drift=reducedMotion?0:Mathf.Repeat((time+t.Phase)/Mathf.Max(.1f,t.CycleSeconds),1);
                Vector2 size=FittedSize(t.Size);
                if (t.IdleScale > 0f) size *= t.IdleScale;
                Vector2 position=DisplayPosition(t.Position,size)+
                    (Vector2.up*(wave*t.Bob)+t.Drift*drift)*_scale*_sizeScale;
                if(FollowMonsterHead)
                {
                    position.x += t.IdleHeadOffsetX * size.x;
                    position.y=Mathf.Max(position.y,
                        _visibleTop+Mathf.Max(0f,HeadGap)*_scale+size.y*.5f+1f);
                }
                rect.anchoredPosition=new Vector2(ClampX(position.x*_direction,size.x),position.y);
                rect.sizeDelta=size;
                rect.localRotation=Quaternion.Euler(0,0,wave*t.Sway);
                if(t.ScalePulse>0)rect.localScale=Vector3.one*
                    (1f+(reducedMotion?0f:t.ScalePulse*Mathf.Sin((time+t.Phase)*2f*Mathf.PI/Mathf.Max(.1f,t.CycleSeconds))));
                float shimmer=reducedMotion?0f:Mathf.Sin((time+t.Phase)*2f*Mathf.PI/Mathf.Max(.1f,t.CycleSeconds));
                var tint=t.Image.color;
                tint.a=Mathf.Clamp01(t.Opacity*(1f-t.OpacityPulse*.5f+shimmer*t.OpacityPulse*.5f))*(reducedFlash?.5f:1)*_fade;
                t.Image.color=tint;
            }
            if(Reaction!=null)
            {
                Reaction.enabled=!_artDelegated && reacting && ReactionFrames.Length>0;
                if(Reaction.enabled)
                {
                    float u=Mathf.Clamp01(age/ReactionDuration);
                    // Shield hits should play the impact portion only; reserve the
                    // shattered/fading frames for the final consumed shield charge.
                    int first=_exiting?Mathf.Clamp(ExitStartFrame,0,ReactionFrames.Length-1):0;
                    int limit=_exiting?ReactionFrames.Length:
                        (HitFrameCount>0?Mathf.Clamp(HitFrameCount,1,ReactionFrames.Length):ReactionFrames.Length);
                    Reaction.sprite=ReactionFrames[Mathf.Min(limit-1,first+(int)(u*(limit-first)))];
                    Vector2 authoredSize=Loops.Length>0?Loops[0].Size:Reaction.rectTransform.sizeDelta;
                    Vector2 size=FittedSize(authoredSize);
                    Vector2 position=DisplayPosition(_reactionOrigin,size)+
                        (reducedMotion?Vector2.zero:(_exiting?ExitTravel:ReactionTravel)*u)*_scale*_sizeScale;
                    if(FollowMonsterHead)
                    {
                        position.y=Mathf.Max(position.y,
                            _visibleTop+Mathf.Max(0f,HeadGap)*_scale+size.y*.5f+1f);
                        Reaction.rectTransform.sizeDelta=size;
                    }
                    Reaction.rectTransform.anchoredPosition=new Vector2(ClampX(position.x*_direction,size.x),position.y);
                    var tint=Reaction.color; tint.a=(1-u)*(reducedFlash?.5f:1)*_fade; Reaction.color=tint;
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
            _hits=0; _exiting=false; _hitAt=float.NegativeInfinity; _fade=1f;
            foreach(var t in Loops)if(t.Image!=null)t.Image.enabled=false;
            if(Reaction!=null)Reaction.enabled=false;
            if(Voice!=null)Voice.Stop();
        }
        private void OnDisable()=>Stop();
    }
}
