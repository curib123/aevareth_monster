using Aevareth.Core.Advertising;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Authored UI marker. Release scene processing strips the marked tree; runtime also fails closed.</summary>
    public sealed class DevelopmentAdsOnly : MonoBehaviour
    {
        private void Awake() { if (!AdsSafety.DevelopmentEnvironment) gameObject.SetActive(false); }
    }
}
