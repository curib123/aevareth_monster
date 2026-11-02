using UnityEngine;

namespace Aevareth.UI
{
    public sealed partial class MonsterCodexView
    {
        private void LayoutGildedLibrary(Vector2 size)
        {
            var root = (RectTransform)_library.transform;
            root.GetComponent<GildedLayout>()?.ApplyLayout();
            float width=size.x,height=size.y;
            if(_progressFill!=null)_progressFill.parent.gameObject.SetActive(false);
            if(_resultLabel!=null)_resultLabel.gameObject.SetActive(false);
            foreach(var control in new Component[]{_close,_search,_clear,_filterToggle,_element,_discovery})if(control!=null)control.gameObject.SetActive(false);
            if(_filterPanel!=null)_filterPanel.SetActive(false);
            LayoutPartyLibraryTabs(width,height*.765f,width*.87f,Mathf.Clamp(height*.055f,72f,100f));
            float bottom=height*.105f,top=height*.725f;
            PortraitResponsiveLayout.Place((RectTransform)_monsterScroll.transform,width*.5f,(top+bottom)*.5f,width*.87f,top-bottom);
            PortraitResponsiveLayout.Place(_empty.rectTransform,width*.5f,(top+bottom)*.5f,width*.82f,220);
            float gap=18f,cardWidth=(width*.87f-gap-22f)*.5f,cardHeight=cardWidth*.96f;
            float rowHeight=cardHeight+(_ownedLibrary?_collectionActionsHeight:0f);
            SetContentSize(_monsterScroll.content,Mathf.Max(1,Mathf.CeilToInt(_results.Count/2f)*(rowHeight+gap)-gap));
            for(int i=0;i<_cards.Length;i++)if(_cards[i]!=null&&_cards[i].gameObject.activeSelf)
            {PlaceTop((RectTransform)_cards[i].transform,cardWidth*.5f+(i%2)*(cardWidth+gap),(i/2)*(rowHeight+gap),cardWidth,cardHeight);_cards[i].FitPortrait();}
        }
    }
}
