using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Independent painted layers. No monster, label or control is baked into these surfaces.</summary>
    public sealed class CommerceUiTheme : ScriptableObject
    {
        public Font Heading, Body;
        public Sprite Paper, Border, Primary, Terrace, Coin, Bag, Gear, Circle;
        public Sprite[] MonsterSprites = new Sprite[0];
        public Rect[] MonsterVisibleRects = new Rect[0];
        public Rect VisibleBounds(Sprite sprite)
        { for(int i=0;i<Mathf.Min(MonsterSprites.Length,MonsterVisibleRects.Length);i++)if(MonsterSprites[i]==sprite)return MonsterVisibleRects[i];return new Rect(0,0,1,1); }
        public Sprite[] Elements = new Sprite[10];
        public Sprite[] SkillRoles = new Sprite[0];
        public Sprite[] Dock = new Sprite[3];
        public Sprite Wanderer, Wayfarer;
        public static CommerceUiTheme Load() => Resources.Load<CommerceUiTheme>("Aevareth/UI/CommerceUiTheme");
        public Sprite Background(int element) => Elements != null && element >= 0 && element < Elements.Length ? Elements[element] : Terrace;
    }
}
