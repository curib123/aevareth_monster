using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Aevareth.UI
{
    /// <summary>A brief stationary prologue; Continue and elapsed time share the same saved completion path.</summary>
    public sealed class JourneyIntroductionView : MonoBehaviour
    {
        public const string OpeningStory="Across the ten realms of Aevareth, an ancient concord joins the elemental worlds.\n\nBut the lantern road is growing dim. Lira's forest lanterns are fading, and Mira's sea beacon has lost its song. The bond between root and wave is waiting to be restored.\n\nA new adventurer and a first monster bond begin a journey to earn the guardians' trust. From the green paths of Verdant Reach, their light will lead toward the keepers of all ten realms.\n\nEvery friendship carries a spark. Every promise can bring the concord home.";
        public const string Prologue="The lantern road is fading. In Verdant Reach, a new adventurer and their first monster companion carry a spark of hope. Restore the lanterns, earn the guardians' trust, and bring Aevareth's ten realms together.";
        [SerializeField] private CanvasGroup _fade,_titleFade,_crawlFade;
        [SerializeField] private JourneyCrawlText _crawl;
        [SerializeField] private Text _stillText,_error;
        [SerializeField] private GameObject _failure;
        [SerializeField] private Button _retry,_continue;
        [SerializeField] private float _titleSeconds=0,_crawlSeconds=7.6f,_fadeSeconds=.4f;
        private Action _completed;
        private Func<bool> _canPlay;
        private float _elapsed;
        private double _lastTick;
        private bool _playing,_finished,_paused,_focusLost;
        public bool IsPlaying=>_playing;
        public bool CanAdvancePresentation=>_playing&&!_paused&&!_focusLost&&(_canPlay==null||_canPlay());
        public bool HasFinished=>_finished;
        public float PlaybackSeconds=>_elapsed;
        // Legacy serialized timings remain compatible, but can never restore the old long crawl.
        public float TotalDurationSeconds=>Mathf.Clamp(_titleSeconds+_crawlSeconds+_fadeSeconds,.1f,8f);
        public void Play(Action completed,Func<bool> canPlay)
        {
            if(Application.isPlaying)_focusLost=!Application.isFocused;
            _completed=completed;_canPlay=canPlay;_elapsed=0;_lastTick=Time.realtimeSinceStartupAsDouble;_finished=false;_playing=true;
            gameObject.SetActive(true);_failure.SetActive(false);RenderFrame(0);
            AevarethUiRuntime.PlayCue("sfx_intro_lantern_ignite");
            if(_continue!=null){_continue.gameObject.SetActive(true);_continue.interactable=true;CommerceUi.Focus(_continue);}
        }
        private void OnEnable(){_retry?.onClick.AddListener(Retry);_continue?.onClick.AddListener(Continue);}
        private void OnDisable(){_retry?.onClick.RemoveListener(Retry);_continue?.onClick.RemoveListener(Continue);_playing=false;}
        private void OnApplicationPause(bool paused){_paused=paused;_lastTick=Time.realtimeSinceStartupAsDouble;}
        private void OnApplicationFocus(bool focused){_focusLost=!focused;_lastTick=Time.realtimeSinceStartupAsDouble;}
        private void Update()=>AdvancePresentation(Time.realtimeSinceStartupAsDouble);
        private void AdvancePresentation(double now)
        {
            float delta=(float)Math.Max(0,now-_lastTick);_lastTick=now;
            if(!_playing||_paused||_focusLost||(_canPlay!=null&&!_canPlay()))return;
            _elapsed=Mathf.Min(TotalDurationSeconds,_elapsed+delta);RenderFrame(_elapsed/TotalDurationSeconds);
            if(_elapsed<TotalDurationSeconds)return;
            Finish();
        }
        public void Continue()
        {
            if(!_playing||_finished||_paused||_focusLost||(_canPlay!=null&&!_canPlay()))return;
            Finish();
        }
        private void Finish()
        {
            if(!_playing||_finished)return;_playing=false;_finished=true;
            if(_continue!=null)_continue.interactable=false;
            _completed?.Invoke();
        }
        private void RenderFrame(float normalized)
        {
            float elapsed=Mathf.Clamp01(normalized)*TotalDurationSeconds;
            float fade=Mathf.Clamp(_fadeSeconds,0,.4f);
            _fade.alpha=AevarethUiPreferences.ReducedMotion||fade<=0?1:1-Mathf.Clamp01((elapsed-(TotalDurationSeconds-fade))/Mathf.Max(.01f,fade));
            if(_titleFade!=null)_titleFade.alpha=1;
            if(_crawlFade!=null)_crawlFade.alpha=1;
            if(_crawl!=null)_crawl.gameObject.SetActive(false);
            if(_stillText!=null){_stillText.gameObject.SetActive(true);_stillText.text=Prologue;}
        }
        public void ShowSaveError(string message)
        {
            _playing=false;_finished=true;_fade.alpha=1;_titleFade.alpha=_crawlFade.alpha=0;
            _failure.SetActive(true);_failure.transform.SetAsLastSibling();_error.text=message;
            if(_continue!=null)_continue.gameObject.SetActive(false);
            if(EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(_retry.gameObject);
        }
        public void ShowRecovery(string message,Action retry){_completed=retry;gameObject.SetActive(true);ShowSaveError(message);}
        private void Retry(){if(_finished)_completed?.Invoke();}
    }
}
