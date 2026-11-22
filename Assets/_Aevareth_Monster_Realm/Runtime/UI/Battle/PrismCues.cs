using Aevareth.Adventure;

namespace Aevareth.UI
{
    /// <summary>Cue ids for the elemental Prism capture and summon sequences (authored in Resources/Aevareth/Audio/NonSkillSfxCatalog.json).</summary>
    public static class PrismCues
    {
        public const string Throw = "sfx_prism_throw", Open = "sfx_prism_open", Absorb = "sfx_prism_absorb", Close = "sfx_prism_close",
            Land = "sfx_prism_land", CaptureSuccess = "sfx_capture_success", CaptureFailure = "sfx_capture_failure",
            SummonMaterialize = "sfx_summon_materialize", SummonComplete = "sfx_summon_complete";

        /// <summary>The element's own release layer, played with the Prism opening.</summary>
        public static string Element(MapElement element) => "sfx_prism_element_" +
            (element == MapElement.Grass ? "grass" : Elements.AssetKey(element));

        /// <summary>Shake beats build tension: 1, 2 then 3 (any later beat repeats the strongest).</summary>
        public static string Shake(int beat) => "sfx_prism_shake_" + (beat < 0 ? 1 : beat > 2 ? 3 : beat + 1);
    }
}
