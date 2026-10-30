using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Tracks native popup lifetime so parent Cancel/focus handling respects the top overlay.</summary>
    public sealed class CodexDropdown : Dropdown
    {
        public bool IsOpen { get; private set; }
        protected override GameObject CreateDropdownList(GameObject template)
        {GameObject popup=base.CreateDropdownList(template);IsOpen=true;return popup;}
        protected override void DestroyDropdownList(GameObject dropdownList)
        {IsOpen=false;base.DestroyDropdownList(dropdownList);}
        protected override void OnDisable(){IsOpen=false;base.OnDisable();}
    }
}
