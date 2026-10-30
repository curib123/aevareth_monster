using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicit isolated-project entry point for the complete ten-realm delivery.</summary>
    public static class ElementalOverhaulSceneBuilder
    {
        public static void BuildAndRender()
        {
            ElementalSkillAssetBuilder.Build();
            AdventureSceneBuilder.BuildAndRender();
            Debug.Log("Ten realms, fifty companions and sixty reusable skill prefabs authored.");
        }
    }
}
