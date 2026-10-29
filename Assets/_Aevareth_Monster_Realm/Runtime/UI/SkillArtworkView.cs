using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;
namespace Aevareth.UI
{
    /// <summary>One lightweight rune source and a circular, aspect-safe artwork socket for every skill surface.</summary>
    [DisallowMultipleComponent]
    public sealed class SkillArtworkView : MonoBehaviour
    {
        [SerializeField] private Image _icon;
        [SerializeField] private Image _ring, _disc;
        private static SkillRuneLibrary _library;
        public Image Icon => _icon;
        public static Sprite Resolve(BattleSkill skill)
        {
            if(skill==null)return null;
            var icon=AevarethUiRuntime.ResolveTheme()?.FindSprite("rune_"+skill.Id);
            if(icon!=null)return icon;
            if(_library==null)_library=Resources.Load<SkillRuneLibrary>("Aevareth/SkillRunes");
            return _library!=null?_library.Find(skill.Id):null;
        }
        public const string PrefabResource = "Aevareth/UI/SkillArtwork";
        public static SkillArtworkView Create(Transform parent, string name="Circular Skill Artwork")
        {
            if(Application.isPlaying)
            {
                var prefab=Resources.Load<SkillArtworkView>(PrefabResource);
                if(prefab==null)return null;
                var instance=Instantiate(prefab,parent,false);instance.name=name;return instance;
            }
#if UNITY_EDITOR
            var area=CommerceUi.Rect(name,parent,.025f,.08f,.255f,.92f);
            var view=area.gameObject.AddComponent<SkillArtworkView>();
            var square=CommerceUi.Rect("Circular Socket",area);
            var aspect=square.gameObject.AddComponent<AspectRatioFitter>();aspect.aspectMode=AspectRatioFitter.AspectMode.FitInParent;aspect.aspectRatio=1;
            var circle=CommerceUiTheme.Load()?.Circle;
            view._ring=CommerceUi.Art("Brass Rune Ring",square,circle,0,0,1,1);view._ring.color=CommerceUi.Gold;
            view._disc=CommerceUi.Art("Ink Rune Disc",square,circle,.045f,.045f,.955f,.955f);view._disc.color=CommerceUi.Ink;
            view._icon=CommerceUi.Art("Centered Skill Rune",square,null,.16f,.16f,.84f,.84f);
            return view;
#else
            return null;
#endif
        }
        public void Show(BattleSkill skill,bool muted=false)
        {
            _icon.sprite=Resolve(skill);_icon.enabled=_icon.sprite!=null;_icon.color=muted?new Color(.55f,.58f,.57f):Color.white;
            if(_disc!=null)_disc.color=skill!=null?Color.Lerp(CommerceUi.Ink,MapElementGraphic.ElementColor(skill.Element),.22f):CommerceUi.Ink;
            if(_ring!=null)_ring.color=muted?new Color(.53f,.50f,.41f):CommerceUi.Gold;
        }
    }
}
