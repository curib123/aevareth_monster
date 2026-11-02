using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class MonsterCodexView
    {
        // Retained so the explicit scene migration can clear bindings in older authored scenes.
        [SerializeField] private RectTransform _skillFilterRoot;
        [SerializeField] private InputField _skillFilterSearch;
        [SerializeField] private Button _skillFilterClear, _skillFilterElement, _skillFilterKnown, _skillFilterReset;
        [SerializeField] private Text _skillFilterElementLabel, _skillFilterKnownLabel, _skillFilterEmpty;
        [SerializeField, Min(100f)] private float _skillFilterHeight=176f;
    }
}
