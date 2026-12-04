using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Independent painted layers. No monster, label or control is baked into these surfaces.</summary>
    public sealed class CommerceUiTheme : ScriptableObject
    {
        public Material DivineSilhouette;
        public Font Heading, Body;
        public Sprite Paper, Border, Primary, Terrace, Coin, Bag, Gear, Circle, Crystal;
        public Sprite[] MonsterSprites = new Sprite[0];
        public Rect[] MonsterVisibleRects = new Rect[0];
        public Rect VisibleBounds(Sprite sprite)
        { return TryVisibleBounds(sprite, out Rect rect) ? rect : new Rect(0,0,1,1); }
        public bool TryVisibleBounds(Sprite sprite, out Rect rect)
        {
            for (int i = 0; i < Mathf.Min(MonsterSprites?.Length ?? 0, MonsterVisibleRects?.Length ?? 0); i++)
                if (MonsterSprites[i] == sprite) { rect = MonsterVisibleRects[i]; return true; }
            rect = default; return false;
        }
        public Sprite[] Elements = new Sprite[Aevareth.Adventure.Elements.All.Count];
        public Sprite[] SkillRoles = new Sprite[0];
        public Sprite[] Dock = new Sprite[3];
        public Sprite Wanderer, Wayfarer;
        public static CommerceUiTheme Load() => Resources.Load<CommerceUiTheme>("Aevareth/UI/CommerceUiTheme");
        public Sprite Background(int element) => Elements != null && element >= 0 && element < Elements.Length ? Elements[element] : Terrace;
    }
}
