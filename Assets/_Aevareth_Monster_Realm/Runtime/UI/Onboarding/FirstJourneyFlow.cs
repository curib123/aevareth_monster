using System.Collections;
using Aevareth.Core;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Owns presentation and input isolation; only AppRoot commits onboarding checkpoints.</summary>
    public sealed class FirstJourneyFlow : MonoBehaviour
    {
        [SerializeField] private JourneyIntroductionView _introduction;
        [SerializeField] private FirstWorldTutorialView _tutorial;
        private AppRoot _root;
        private WorldMapScreen _owner;
        private CanvasGroup _gameplayGate;
        private bool _previousInteraction,_previousRaycasts,_gateRestored;
        private bool _fieldPrepared;
        private Coroutine _begin;
        private System.Action _worldInitialized;
        public JourneyIntroductionView Introduction => _introduction;
        public bool IsTutorialVisible => _tutorial != null && _tutorial.isActiveAndEnabled;
        public bool IsBlocking {get;private set;}
        public static FirstJourneyFlow Create(WorldMapScreen owner,AppRoot root)
        {
            var prefab=Resources.Load<GameObject>("Aevareth/UI/FirstJourneyExperience");
            if(prefab==null||prefab.GetComponent<FirstJourneyFlow>()==null)
            {Debug.LogError("The first-journey presentation resource is missing. Progress has not advanced.",owner);return null;}
            var gate=owner.GetComponent<CanvasGroup>();
            if(gate==null){Debug.LogError("The first-journey gameplay gate must be authored. Progress has not advanced.",owner);return null;}
            var flow=Instantiate(prefab).GetComponent<FirstJourneyFlow>();flow._owner=owner;flow._root=root;flow._gameplayGate=gate;
            flow._previousInteraction=flow._gameplayGate.interactable;flow._previousRaycasts=flow._gameplayGate.blocksRaycasts;
            flow._gameplayGate.interactable=flow._gameplayGate.blocksRaycasts=false;flow.IsBlocking=true;
            owner.PrepareFirstJourneyPresentation();flow._begin=flow.StartCoroutine(flow.BeginWhenReady());return flow;
        }
        /// <summary>Reuse storage recovery for a completed journey, without replaying its story or tutorial.</summary>
        public static FirstJourneyFlow CreateWorldRecovery(WorldMapScreen owner,AppRoot root,System.Action restored)
        {
            var flow=Create(owner,root);
            if(flow!=null)flow._worldInitialized=restored;
            return flow;
        }
        private void OnEnable(){if(_root!=null&&IsBlocking)_begin=StartCoroutine(BeginWhenReady());}
        private void OnDisable()
        {
            if(_begin!=null)StopCoroutine(_begin);_begin=null;
            if(_introduction!=null)_introduction.gameObject.SetActive(false);
            if(_tutorial!=null)_tutorial.gameObject.SetActive(false);
        }
        private IEnumerator BeginWhenReady()
        {
            yield return null;
            while(GildedLoadingScreen.IsVisible||_owner==null||!_owner.isActiveAndEnabled)yield return null;
            _begin=null;ResumeSavedStage();
        }
        private void ResumeSavedStage()
        {
            if(_root==null||_owner==null)return;
            if(_worldInitialized!=null)
            {
                if(_begin!=null)return;
                if(!_owner.TryInitializeFirstJourneyWorld())
                {_introduction.ShowRecovery("Your saved world could not be prepared. Check storage and retry; your journey and items remain preserved.",ResumeSavedStage);return;}
                _begin=StartCoroutine(ReleaseNextFrame());return;
            }
            if(_root.SavedProfile.OnboardingStage==JourneyOnboardingStage.Complete){StartCoroutine(ReleaseNextFrame());return;}
            if(!_owner.TryInitializeFirstJourneyWorld())
            {_introduction.ShowRecovery("Your world could not be prepared. Retry after checking storage. If the saved world could not be read, restart to retry; the original file is preserved.",ResumeSavedStage);return;}
            EnterFirstWorld();
        }
        private bool CanPlay()=>_root!=null&&_owner!=null&&_owner.isActiveAndEnabled&&!GildedLoadingScreen.IsVisible;
        private void Update()
        {
            if(!IsBlocking||_root==null||!CanPlay()||_begin!=null)return;
            // External view disable is an interruption, never an acknowledgement.
            if(_root.SavedProfile.OnboardingStage<JourneyOnboardingStage.Complete&&!_introduction.gameObject.activeSelf)ResumeSavedStage();
        }
        // Exploration has no story yet, so a new journey skips the introduction and tutorial and starts walking in the first world.
        private void EnterFirstWorld()
        {
            if(!CanPlay())return;
            if(!_fieldPrepared&&!_owner.TryOpenFirstJourneyField())
            {_introduction.ShowRecovery("Your world could not be opened or saved. Retry to continue your journey.",EnterFirstWorld);return;}
            _fieldPrepared=true;
            if(!_root.SkipFirstJourney())
            {_introduction.ShowRecovery("Your journey could not be saved. Your choices are safe. Retry to continue.",EnterFirstWorld);return;}
            _introduction.gameObject.SetActive(false);
            _begin=StartCoroutine(ReleaseNextFrame());
        }
        private IEnumerator ReleaseNextFrame()
        {
            yield return null;_begin=null;IsBlocking=false;RestoreGate();_owner?.FinishFirstJourneyPresentation();
            var restored=_worldInitialized;_worldInitialized=null;restored?.Invoke();
            Destroy(gameObject);
        }
        private void RestoreGate()
        {
            if(_gateRestored||_gameplayGate==null)return;_gateRestored=true;
            _gameplayGate.interactable=_previousInteraction;_gameplayGate.blocksRaycasts=_previousRaycasts;
        }
        private void OnDestroy()=>RestoreGate();
    }
}
