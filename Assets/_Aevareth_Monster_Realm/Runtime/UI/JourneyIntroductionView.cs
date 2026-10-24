using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Aevareth.UI
{
    /// <summary>Only elapsed presentation time can finish the first introduction. Input has no advance path.</summary>
    public sealed class JourneyIntroductionView : MonoBehaviour
    {
        public const string OpeningStory="Across the ten realms of Aevareth, an ancient concord joins the elemental worlds.\n\nBut the lantern road is growing dim. Lira's forest lanterns are fading, and Mira's sea beacon has lost its song. The bond between root and wave is waiting to be restored.\n\nA new adventurer and a first monster bond begin a journey to earn the guardians' trust. From the green paths of Verdant Reach, their light will lead toward the keepers of all ten realms.\n\nEvery friendship carries a spark. Every promise can bring the concord home.";
        private static readonly string[] ReadablePages={"Across the ten realms of Aevareth, an ancient concord joins the elemental worlds.\n\nBut the lantern road is growing dim.","Lira's forest lanterns are fading. Mira's sea beacon has lost its song.\n\nThe bond between root and wave is waiting to be restored.","An adventurer and a first monster bond begin in Verdant Reach.\n\nEarn the guardians' trust. Carry the keepers' promises.\n\nBring the concord home."};
        [SerializeField] private CanvasGroup _fade,_titleFade,_crawlFade;
        [SerializeField] private JourneyCrawlText _crawl;
        [SerializeField] private Text _stillText,_error;
        [SerializeField] private GameObject _failure;
        [SerializeField] private Button _retry;
        [SerializeField] private float _titleSeconds=4,_crawlSeconds=42,_fadeSeconds=1.2f;
        private Action _completed;
        private Func<bool> _canPlay;
        private float _elapsed;
        private bool _playing,_finished,_paused;
        public bool IsPlaying=>_playing;
        public bool HasFinished=>_finished;
        public float PlaybackSeconds=>_elapsed;
        public float TotalDurationSeconds=>_titleSeconds+_crawlSeconds+_fadeSeconds;
        public void Play(Action completed,Func<bool> canPlay)
        {
            _completed=completed;_canPlay=canPlay;_elapsed=0;_finished=false;_playing=true;
            gameObject.SetActive(true);_failure.SetActive(false);_crawl.text=OpeningStory;RenderFrame(0);
            if(EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(null);
        }
        private void OnEnable(){_retry?.onClick.AddListener(Retry);}
        private void OnDisable(){_retry?.onClick.RemoveListener(Retry);_playing=false;}
        private void OnApplicationPause(bool paused)=>_paused=paused;
        private void Update()
        {
            if(!_playing||_paused||(_canPlay!=null&&!_canPlay()))return;
            _elapsed=Mathf.Min(TotalDurationSeconds,_elapsed+Mathf.Min(Time.unscaledDeltaTime,.1f));RenderFrame(_elapsed/TotalDurationSeconds);
            if(_elapsed<TotalDurationSeconds)return;
            _playing=false;_finished=true;_completed?.Invoke();
        }
        private void RenderFrame(float normalized)
        {
            float elapsed=Mathf.Clamp01(normalized)*TotalDurationSeconds;
            _fade.alpha=elapsed<=_titleSeconds+_crawlSeconds?1:1-Mathf.Clamp01((elapsed-_titleSeconds-_crawlSeconds)/Mathf.Max(.01f,_fadeSeconds));
            _titleFade.alpha=elapsed<_titleSeconds?Mathf.Min(Mathf.Clamp01(elapsed/.8f),Mathf.Clamp01((_titleSeconds-elapsed)/.8f)):0;
            float progress=Mathf.Clamp01((elapsed-_titleSeconds)/Mathf.Max(.01f,_crawlSeconds));
            _crawlFade.alpha=elapsed<_titleSeconds?0:Mathf.Clamp01((elapsed-_titleSeconds)/.9f);
            bool reduced=AevarethUiPreferences.ReducedMotion;
            _crawl.gameObject.SetActive(!reduced);_stillText.gameObject.SetActive(reduced);
            if(reduced)
            {
                string text=ReadablePages[Mathf.Min(2,Mathf.FloorToInt(progress*3))];if(_stillText.text!=text)_stillText.text=text;
            }
            else _crawl.SetProgress(progress);
        }
        public void ShowSaveError(string message)
        {
            _playing=false;_finished=true;_fade.alpha=1;_titleFade.alpha=_crawlFade.alpha=0;
            _failure.SetActive(true);_error.text=message;
            if(EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(_retry.gameObject);
        }
        public void ShowRecovery(string message,Action retry){_completed=retry;gameObject.SetActive(true);ShowSaveError(message);}
        private void Retry(){if(_finished)_completed?.Invoke();}
    }
}
