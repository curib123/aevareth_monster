using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Aevareth.UI
{
    /// <summary>Shared presentation preferences and contextual Help/Title actions in every commerce host.</summary>
    public sealed class SharedSettingsView : MonoBehaviour
    {
        private CommerceUiTheme _theme;
        [SerializeField] private GameObject _settingsPage,_helpPage;
        [SerializeField] private Toggle[] _toggles;
        [SerializeField] private Slider[] _volumes;
        [SerializeField] private Button _closeSettings,_closeHelp,_helpButton,_backButton,_titleButton;
        [SerializeField] private Button _replayTutorialButton;
        [SerializeField] private SaveDataSection _saveData;
        [SerializeField] private Button[] _graphicsButtons;   // Auto, Smooth, Medium, High, FPS limit
        [SerializeField] private Text _graphicsLabel;
        [SerializeField] private GameObject[] _graphicsMarkers;   // Auto, Smooth, Medium, High: shown under the chosen mode
        private Action _close,_title,_replayTutorial;
        private bool _help,_bound;
        public bool IsHelpOpen => _help;
        public void Open(CommerceUiTheme theme,Action close,Action title,Action replayTutorial=null)
        {
            _theme=theme;_close=close;_title=title;_replayTutorial=replayTutorial;_help=false;
            if(!_bound)
            {
                _closeSettings.onClick.AddListener(()=>_close?.Invoke());_closeHelp.onClick.AddListener(()=>_close?.Invoke());
                _helpButton.onClick.AddListener(()=>ShowHelp(true));_backButton.onClick.AddListener(()=>ShowHelp(false));_titleButton.onClick.AddListener(()=>_title?.Invoke());
                if(_replayTutorialButton!=null)_replayTutorialButton.onClick.AddListener(()=>_replayTutorial?.Invoke());
                _toggles[0].onValueChanged.AddListener(v=>{AevarethUiPreferences.Muted=v;RefreshPreferences();});
                _toggles[1].onValueChanged.AddListener(v=>{AevarethUiPreferences.ReducedMotion=v;RefreshPreferences();});
                _toggles[2].onValueChanged.AddListener(v=>{AevarethUiPreferences.ReducedFlash=v;RefreshPreferences();});
                _volumes[0].onValueChanged.AddListener(v=>{AevarethUiPreferences.MusicVolume=v;RefreshPreferences();});
                _volumes[1].onValueChanged.AddListener(v=>{AevarethUiPreferences.UiVolume=v;RefreshPreferences();});
                _volumes[2].onValueChanged.AddListener(v=>{AevarethUiPreferences.WorldSfxVolume=v;RefreshPreferences();});
                foreach(var slider in _volumes){var feedback=slider.GetComponent<SharedSettingsVolumeFeedback>();slider.onValueChanged.AddListener(_=>feedback.MarkChanged());}
                foreach(var toggle in _toggles)toggle.onValueChanged.AddListener(v=>AevarethUiRuntime.PlayCue(v?"sfx_ui_toggle_on":"sfx_ui_toggle_off"));
                BindGraphics();
                _bound=true;
            }
            RefreshPreferences();Build();_saveData?.Refresh();
        }
        private void ShowHelp(bool help){_help=help;Build();AevarethUiRuntime.PlayCue("sfx_ui_page_turn");}
        private void Build()
        {
            _settingsPage.SetActive(!_help);_helpPage.SetActive(_help);
            CommerceUi.Navigate(transform);CommerceUi.Focus(_help?_closeHelp:_closeSettings);
        }
        private void BindGraphics()
        {
            if(_graphicsButtons==null||_graphicsButtons.Length<5)return;
            for(int i=0;i<4;i++){var mode=(GraphicsQualityMode)i;_graphicsButtons[i].onClick.AddListener(()=>{AevarethUiPreferences.GraphicsMode=mode;RefreshPreferences();});}
            _graphicsButtons[4].onClick.AddListener(()=>{AevarethUiPreferences.FpsLimit=NextFpsLimit(AevarethUiPreferences.FpsLimit);RefreshPreferences();});
        }
        /// <summary>Automatic, 30, 60, then higher rates only when the display reports them.</summary>
        public static int NextFpsLimit(int current)
        {
            int display=Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
            int[] steps=display>=120?new[]{0,30,60,90,120}:display>=90?new[]{0,30,60,90}:new[]{0,30,60};
            for(int i=0;i<steps.Length;i++)if(steps[i]==current)return steps[(i+1)%steps.Length];
            return 0;
        }
        private void RefreshGraphics()
        {
            if(_graphicsButtons==null||_graphicsButtons.Length<5)return;
            var mode=AevarethUiPreferences.GraphicsMode;
            // Authored parchment buttons keep their own styling; only the authored selection marker changes.
            if(_graphicsMarkers!=null)
                for(int i=0;i<_graphicsMarkers.Length;i++)
                    if(_graphicsMarkers[i]!=null&&_graphicsMarkers[i].activeSelf!=(i==(int)mode))_graphicsMarkers[i].SetActive(i==(int)mode);
            int fps=AevarethUiPreferences.FpsLimit;
            var fpsCaption=_graphicsButtons[4].GetComponentInChildren<Text>(true);
            if(fpsCaption!=null)fpsCaption.text=fps==0?"FPS\nAuto":"FPS\n"+fps;
            if(_graphicsLabel!=null)_graphicsLabel.text="Graphics - "+(mode==GraphicsQualityMode.Auto?"Auto ("+GraphicsQualityService.Tier+")":mode.ToString());
        }
        private void RefreshPreferences()
        {
            RefreshGraphics();
            bool[] values={AevarethUiPreferences.Muted,AevarethUiPreferences.ReducedMotion,AevarethUiPreferences.ReducedFlash};
            for(int i=0;i<_toggles.Length;i++)
            {
                var toggle=_toggles[i];toggle.SetIsOnWithoutNotify(values[i]);var track=toggle.transform.Find("Preference Track");
                track.GetComponent<Image>().color=values[i]?CommerceUi.Ink:new Color(.57f,.57f,.51f);
                CommerceUi.Region((RectTransform)track.Find("Preference On"),values[i]?.52f:.05f,.12f,values[i]?.95f:.48f,.88f);
            }
            float[] volumes={AevarethUiPreferences.MusicVolume,AevarethUiPreferences.UiVolume,AevarethUiPreferences.WorldSfxVolume};
            string[] names={"Music","UI","World SFX"};
            for(int i=0;i<_volumes.Length;i++)
            {
                _volumes[i].SetValueWithoutNotify(volumes[i]);
                _volumes[i].transform.parent.GetComponentInChildren<Text>().text=names[i]+" Volume - "+Mathf.RoundToInt(volumes[i]*100)+"%";
            }
        }
#if UNITY_EDITOR
        private const string HelpText="EXPLORE\nPress Continue to follow the story. Talk opens an optional conversation; Open claims a chest. Open the quest panel for Journal clues, Side quests and guided Visits. Acknowledge a wild encounter to start battle. Progress saves after completed interactions.\n\nAT HOME\nCompanions recover automatically. Open a monster's artwork for shared details, skills and growth. Camps restore HP and move uses, and resupply Prisms for free.\n\nINVENTORY & SHOP\nThe bag shows owned items. Confirm purchases to spend saved coins. Healing items target an eligible companion.\n\nIN BATTLE\nUse up to four equipped skills, with finite uses. Accepted items and Prism attempts take one turn. Every Prism can capture a legal wild monster; its shown chance accounts for health, element and rarity. Cancelling the item picker spends nothing.\n\nCONTROLS\nArrows/controller move focus; Enter confirms and Escape goes back. Mouse and touch work too.";
        private RectTransform _page;
        public void Author(CommerceUiTheme theme)
        {
            if(_settingsPage!=null)
            {
                foreach(var text in _helpPage.GetComponentsInChildren<Text>(true))if(text.name=="Actual Journey Help")text.text=HelpText;
                AuthorSaveData(theme);
                return;
            }
            _theme=theme;_help=false;BuildAuthoredPage();_settingsPage=_page.gameObject;_settingsPage.name="Settings Controls";
            _toggles=_settingsPage.GetComponentsInChildren<Toggle>(true);_volumes=_settingsPage.GetComponentsInChildren<Slider>(true);
            foreach(var button in _settingsPage.GetComponentsInChildren<Button>(true))
            {if(button.name=="Close Settings")_closeSettings=button;else if(button.name=="How to Play")_helpButton=button;else if(button.name=="Title Screen")_titleButton=button;}
            _help=true;BuildAuthoredPage();_helpPage=_page.gameObject;_helpPage.name="Help Content";
            foreach(var button in _helpPage.GetComponentsInChildren<Button>(true))
            {if(button.name=="Close Settings")_closeHelp=button;else if(button.name=="Back to Settings")_backButton=button;}
            _help=false;Build();AuthorSaveData(theme);
        }

        private static void Place(Transform face,string name,float l,float b,float r,float t)
        {
            var child=face.Find(name) as RectTransform;
            if(child==null)throw new InvalidOperationException("The saved settings page is missing '"+name+"'.");
            CommerceUi.Region(child,l,b,r,t);
        }
        /// <summary>Additive, idempotent: adds the Save Data block and its dialog to an already authored page.</summary>
        public bool AuthorSaveData(CommerceUiTheme theme)
        {
            if(_saveData!=null||_settingsPage==null)return false;
            var face=_settingsPage.transform.Find("Shared Settings Panel") as RectTransform;
            if(face==null)throw new InvalidOperationException("The saved settings panel is missing.");
            CommerceUi.Region(face,.045f,.05f,.955f,.94f);
            Place(face,"Settings Title",.10f,.905f,.78f,.99f);
            Place(face,"Mute all sound",.05f,.805f,.95f,.885f);
            Place(face,"Music Volume Row",.05f,.705f,.95f,.795f);
            Place(face,"UI Volume Row",.05f,.605f,.95f,.695f);
            Place(face,"World SFX Volume Row",.05f,.505f,.95f,.595f);
            Place(face,"Reduce motion",.05f,.415f,.95f,.495f);
            Place(face,"Reduce flashes",.05f,.325f,.95f,.405f);
            Place(face,"How to Play",.05f,.015f,.49f,.115f);
            Place(face,"Title Screen",.51f,.015f,.95f,.115f);
            var panel=CommerceUi.Surface("Save Data",face,theme,.05f,.13f,.95f,.31f);
            var status=CommerceUi.Text("Autosave Status",panel.transform,"Autosave on",theme,.05f,.64f,.95f,.97f,30);
            var export=CommerceUi.Button("Export Save Game",panel.transform,"Export Save",theme,.04f,.22f,.49f,.62f,null,false,28);
            var import=CommerceUi.Button("Import Save Game",panel.transform,"Import Save",theme,.51f,.22f,.96f,.62f,null,false,28);
            var feedback=CommerceUi.Text("Save Feedback",panel.transform,string.Empty,theme,.05f,.02f,.95f,.2f,24);
            var dialog=SaveDialog.Author(_settingsPage.transform,new SaveDialog.AuthorStyle
            {
                Panel=theme.Paper,PrimaryButton=theme.Primary,SecondaryButton=null,Heading=theme.Heading,Body=theme.Body,
                PanelColor=CommerceUi.Paper,Ink=CommerceUi.Ink,PrimaryFace=CommerceUi.Ink,PrimaryInk=new Color(.96f,.89f,.68f),
                SecondaryFace=new Color(.9f,.85f,.72f),Border=CommerceUi.Gold,PanelMin=new Vector2(.06f,.2f),PanelMax=new Vector2(.94f,.8f)
            });
            // Primary buttons use a dark face in this theme, so light ink; secondary use the parchment face with dark ink.
            foreach(var label in dialog.GetComponentsInChildren<Text>(true))
                if(label.name=="Label"&&label.transform.parent.name!="Primary Action")label.color=CommerceUi.Ink;
            panel.gameObject.AddComponent<SaveDataSection>().Author(export,import,status,feedback,dialog);
            _saveData=panel.GetComponent<SaveDataSection>();
            return true;
        }
        /// <summary>Additive, idempotent: adds the Graphics Quality block and makes room for it above Save Data.</summary>
        public bool AuthorGraphicsQuality(CommerceUiTheme theme)
        {
            if(_graphicsButtons!=null&&_graphicsButtons.Length>=5||_settingsPage==null)return false;
            var face=_settingsPage.transform.Find("Shared Settings Panel") as RectTransform;
            if(face==null)throw new InvalidOperationException("The saved settings panel is missing.");
            Place(face,"Mute all sound",.05f,.819f,.95f,.885f);
            Place(face,"Music Volume Row",.05f,.747f,.95f,.813f);
            Place(face,"UI Volume Row",.05f,.675f,.95f,.741f);
            Place(face,"World SFX Volume Row",.05f,.603f,.95f,.669f);
            Place(face,"Reduce motion",.05f,.531f,.95f,.597f);
            Place(face,"Reduce flashes",.05f,.459f,.95f,.525f);
            var block=CommerceUi.Surface("Graphics Quality",face,theme,.05f,.322f,.95f,.452f);
            _graphicsLabel=CommerceUi.Text("Graphics Quality Label",block.transform,"Graphics - Auto",theme,.06f,.52f,.94f,.97f,34,true);
            string[] captions={"Auto","Smooth","Medium","High","FPS Auto"};
            _graphicsButtons=new Button[5];
            for(int i=0;i<5;i++)
                _graphicsButtons[i]=CommerceUi.Button("Graphics "+captions[i].Split(' ')[0],block.transform,captions[i],theme,.02f+i*.195f,.06f,.195f+i*.195f,.5f,null,false,i==4?20:24);
            return true;
        }
        /// <summary>
        /// Additive, idempotent: a gold selection marker under each mode button and a two-line FPS caption. Runtime only
        /// toggles the marker, so the authored parchment buttons keep their styling.
        /// </summary>
        public bool AuthorGraphicsQualityMarkers(CommerceUiTheme theme)
        {
            if(_graphicsButtons==null||_graphicsButtons.Length<5)return false;
            if(_graphicsMarkers!=null&&_graphicsMarkers.Length==4&&System.Array.TrueForAll(_graphicsMarkers,m=>m!=null))return false;
            _graphicsMarkers=new GameObject[4];
            for(int i=0;i<4;i++)
            {
                var marker=CommerceUi.Rect("Selected Marker",_graphicsButtons[i].transform,.18f,.05f,.82f,.15f);
                var bar=marker.gameObject.AddComponent<Image>();bar.color=CommerceUi.Gold;bar.raycastTarget=false;
                marker.gameObject.SetActive(i==0);
                _graphicsMarkers[i]=marker.gameObject;
            }
            var fps=_graphicsButtons[4].GetComponentInChildren<Text>(true);
            if(fps!=null){fps.text="FPS\nAuto";fps.fontSize=24;fps.resizeTextMaxSize=24;fps.resizeTextMinSize=18;fps.lineSpacing=.9f;}
            return true;
        }
        private void BuildAuthoredPage()
        {
            _page=CommerceUi.Rect("Shared Settings Page",transform);
            var face=CommerceUi.Surface("Shared Settings Panel",_page,_theme,.045f,.135f,.955f,.84f);
            CommerceUi.Text("Settings Title",face.transform,_help?"How to Play":"Settings",_theme,.10f,.84f,.9f,.98f,52,true);
            CommerceUi.CloseButton("Close Settings",face.transform,_theme,.88f,.90f,.98f,.985f,null);
            if(_help)
            {
                var text=CommerceUi.Text("Actual Journey Help",face.transform,
                    HelpText,_theme,.08f,.17f,.92f,.83f,27);
                text.alignment=TextAnchor.UpperLeft;
                CommerceUi.Button("Back to Settings",face.transform,"Back to Settings",_theme,.16f,.045f,.84f,.14f,null);
            }
            else
            {
                Toggle(face.transform,"Mute all sound",.72f,.83f,AevarethUiPreferences.Muted,value=>AevarethUiPreferences.Muted=value);
                Volume(face.transform,"Music",.585f,.715f,AevarethUiPreferences.MusicVolume,value=>AevarethUiPreferences.MusicVolume=value);
                Volume(face.transform,"UI",.45f,.58f,AevarethUiPreferences.UiVolume,value=>AevarethUiPreferences.UiVolume=value);
                Volume(face.transform,"World SFX",.315f,.445f,AevarethUiPreferences.WorldSfxVolume,value=>AevarethUiPreferences.WorldSfxVolume=value);
                Toggle(face.transform,"Reduce motion",.215f,.31f,AevarethUiPreferences.ReducedMotion,value=>AevarethUiPreferences.ReducedMotion=value);
                Toggle(face.transform,"Reduce flashes",.115f,.21f,AevarethUiPreferences.ReducedFlash,value=>AevarethUiPreferences.ReducedFlash=value);
                CommerceUi.Button("How to Play",face.transform,"How to Play",_theme,.05f,.015f,.49f,.105f,null,true,28);
                CommerceUi.Button("Title Screen",face.transform,"Title Screen",_theme,.51f,.015f,.95f,.105f,null,true,28);
            }
            CommerceUi.Navigate(transform);CommerceUi.Focus(face.GetComponentInChildren<Button>());
        }
        private void Volume(Transform parent,string caption,float bottom,float top,float value,Action<float> changed)
        {
            var volume=CommerceUi.Surface(caption+" Volume Row",parent,_theme,.05f,bottom,.95f,top);
            var label=CommerceUi.Text(caption+" Volume Value",volume.transform,caption+" Volume - "+Mathf.RoundToInt(value*100)+"%",_theme,.06f,.51f,.94f,.97f,36,true);
            // The full row is the drag target; the small painted handle is only a visual.
            var sliderRect=CommerceUi.Rect(caption+" Volume Slider",volume.transform,0,0,1,1);
            var hit=sliderRect.gameObject.AddComponent<Image>();hit.color=Color.clear;hit.raycastTarget=true;
            var slider=sliderRect.gameObject.AddComponent<Slider>();slider.minValue=0;slider.maxValue=1;
            var track=CommerceUi.Art("Volume Track",sliderRect,_theme.Circle,.08f,.20f,.92f,.34f);track.preserveAspect=false;track.color=CommerceUi.Ink;
            var fill=CommerceUi.Rect("Volume Fill",track.transform);var fi=fill.gameObject.AddComponent<Image>();fi.color=CommerceUi.Gold;slider.fillRect=fill;
            var area=CommerceUi.Rect("Volume Handle Area",sliderRect,.101f,.04f,.899f,.51f);
            var handle=CommerceUi.Art("Volume Handle",area,_theme.Circle,0,0,0,1);handle.color=CommerceUi.Gold;handle.raycastTarget=true;
            handle.rectTransform.sizeDelta=new Vector2(45,0);slider.handleRect=handle.rectTransform;slider.targetGraphic=handle;
            var feedback=sliderRect.gameObject.AddComponent<SharedSettingsVolumeFeedback>();
            slider.SetValueWithoutNotify(value);
        }
        private void Toggle(Transform parent,string caption,float bottom,float top,bool value,Action<bool> changed)
        {
            var row=CommerceUi.Surface(caption,parent,_theme,.05f,bottom,.95f,top);CommerceUi.Text("Preference Label",row.transform,caption,_theme,.06f,.15f,.76f,.85f,36,true);
            var toggle=row.gameObject.AddComponent<Toggle>();toggle.targetGraphic=row;
            var track=CommerceUi.Art("Preference Track",row.transform,_theme.Circle,.79f,.31f,.96f,.69f);track.preserveAspect=false;
            var thumb=CommerceUi.Art("Preference On",track.transform,_theme.Circle,0,0,1,1);thumb.color=CommerceUi.Paper;toggle.graphic=null;
            track.color=value?CommerceUi.Ink:new Color(.57f,.57f,.51f);CommerceUi.Region(thumb.rectTransform,value?.52f:.05f,.12f,value?.95f:.48f,.88f);toggle.SetIsOnWithoutNotify(value);
        }
#endif
        public bool Back(){if(_saveData!=null&&_saveData.Back())return true;if(!_help)return false;_help=false;Build();AevarethUiRuntime.PlayCue("sfx_ui_page_turn");return true;}
    }
}
