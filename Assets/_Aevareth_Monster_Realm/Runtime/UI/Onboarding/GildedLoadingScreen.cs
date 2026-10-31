using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Actual asynchronous progress with a short visual settle, shared by existing scene transitions.</summary>
    public sealed class GildedLoadingScreen : MonoBehaviour
    {
        [SerializeField] private RectTransform _accent;
        [SerializeField] private Image _progressFill;
        [SerializeField] private Text _progressLabel;
        [SerializeField] private RectTransform _progressMarker;
        [SerializeField] private CanvasGroup _fade;
        private static GildedLoadingScreen _instance;
        private static int _pendingSceneSetup;
        private AsyncOperation _operation;
        private float _displayedProgress,_finishTime;
        private bool _completed;
        private int _lastPercent=-1;
        public static bool IsVisible=>_instance!=null || _pendingSceneSetup > 0;
        public float DisplayedProgress=>_displayedProgress;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { _instance = null; _pendingSceneSetup = 0; }

        internal static void BeginSceneSetup() => _pendingSceneSetup++;
        internal static void EndSceneSetup() => _pendingSceneSetup = Mathf.Max(0, _pendingSceneSetup - 1);

        public static AsyncOperation LoadSceneAsync(string path, LoadSceneMode mode = LoadSceneMode.Single)
        {
            if (_instance != null && _instance._operation != null && !_instance._operation.isDone) return _instance._operation;
            GildedLoadingScreen overlay = _instance!=null?_instance:Show();
            try
            {
                AsyncOperation operation = SceneManager.LoadSceneAsync(path, mode);
                if (overlay != null)
                {
                    if(overlay._operation!=null)overlay._operation.completed-=overlay.Finished;
                    overlay._completed=false;overlay._finishTime=0;overlay._displayedProgress=0;overlay._lastPercent=-1;
                    if(overlay._fade!=null)overlay._fade.alpha=1;
                    overlay._operation = operation;
                    if (operation != null) operation.completed += overlay.Finished;
                    else Destroy(overlay.gameObject);
                }
                return operation;
            }
            catch { if (overlay != null) Destroy(overlay.gameObject); throw; }
        }

        public static AsyncOperation LoadSceneAsync(int index, LoadSceneMode mode = LoadSceneMode.Single) =>
            LoadSceneAsync(SceneUtility.GetScenePathByBuildIndex(index), mode);

        private static GildedLoadingScreen Show()
        {
            GameObject prefab = Resources.Load<GameObject>("Aevareth/UI/GildedLoading");
            if (prefab == null) return null;
            _instance = Instantiate(prefab).GetComponent<GildedLoadingScreen>();
            if (_instance != null) DontDestroyOnLoad(_instance.gameObject);
            return _instance;
        }
        private void Finished(AsyncOperation operation) => _completed=true;
        private void Update()
        {
            if (_accent != null && !AevarethUiPreferences.ReducedMotion)
                _accent.Rotate(0, 0, -Time.unscaledDeltaTime * 24f);
            if(_operation==null)return;
            // Never report completion before activation; 90% is Unity's preload boundary.
            float target=_completed||_operation.isDone?1:Mathf.Min(.97f,_operation.progress/.9f);
            _displayedProgress=Mathf.MoveTowards(_displayedProgress,target,Time.unscaledDeltaTime*3f);
            ApplyProgress(_displayedProgress);
            if(EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(null);
            if(!_operation.isDone||_displayedProgress<1||_pendingSceneSetup>0)return;
            _finishTime+=Time.unscaledDeltaTime;
            if(_fade!=null)_fade.alpha=1-Mathf.Clamp01(_finishTime/.18f);
            if(_finishTime>=.18f)Destroy(gameObject);
        }
        private void SetPreviewProgress(float value){_displayedProgress=Mathf.Clamp01(value);ApplyProgress(_displayedProgress);}
        private void ApplyProgress(float value)
        {
            if(_progressFill!=null)_progressFill.fillAmount=value;
            int percent=Mathf.RoundToInt(value*100);
            if(_progressLabel!=null&&percent!=_lastPercent){_progressLabel.text="Loading · "+percent+"%";_lastPercent=percent;}
            if(_progressMarker!=null&&_progressFill!=null)
            {
                float width=((RectTransform)_progressFill.transform.parent).rect.width;
                float phase=AevarethUiPreferences.ReducedMotion?1:Mathf.Repeat(Time.unscaledTime*.65f,1);
                _progressMarker.anchoredPosition=new Vector2(width*value*phase,0);
                _progressMarker.gameObject.SetActive(value>0);
            }
        }
        private void OnDestroy()
        {
            if (_operation != null) _operation.completed -= Finished;
            if (_instance == this)
            {
                _instance = null;
                var events=EventSystem.current;
                if(events!=null&&events.currentSelectedGameObject==null&&events.firstSelectedGameObject!=null)
                {
                    var first=events.firstSelectedGameObject.GetComponent<Selectable>();
                    if(first!=null&&first.IsActive()&&first.IsInteractable())events.SetSelectedGameObject(first.gameObject);
                }
            }
        }
    }
}
