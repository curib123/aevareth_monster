using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    public sealed partial class WorldMapScreen
    {
        private Vector2? _realmAtlasModalOffset;
        private MapDefinition _realmAtlasModalInspected;

        private void CaptureRealmAtlasModalState()
        {
            _realmAtlasModalOffset=null;_realmAtlasModalInspected=null;
            if(!IsWorldSelectionOpen||_worldSelection.Scroll==null||_worldSelection.Scroll.content==null)return;
            _realmAtlasModalOffset=_worldSelection.Scroll.content.anchoredPosition;
            _realmAtlasModalInspected=_worldSelection.InspectedMap;
        }

        private bool RestoreRealmAtlasModalState()
        {
            var offset=_realmAtlasModalOffset;var inspected=_realmAtlasModalInspected;
            _realmAtlasModalOffset=null;_realmAtlasModalInspected=null;
            if(!offset.HasValue)return false;
            // As with Codex, focus may reveal its realm. Restore the accepted manual
            // camera only after that focus work, and never across field/travel changes.
            if(!isActiveAndEnabled||_isLoading||IsTravelling||!IsWorldSelectionOpen)return true;
            if(inspected!=null)_worldSelection.Inspect(inspected);
            _worldSelection.RestoreFocus(inspected);
            _worldSelection.RestoreCamera(offset.Value);
            return true;
        }
    }
}
