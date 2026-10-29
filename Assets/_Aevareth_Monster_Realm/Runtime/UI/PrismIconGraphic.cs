using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;
namespace Aevareth.UI
{
    /// <summary>A single native faceted crystal mesh with element-specific color and native atlas glyph geometry.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PrismIconGraphic : MaskableGraphic
    {
        [SerializeField] private MapElement _element;
        public MapElement Element {get=>_element;set{_element=value;SetVerticesDirty();RefreshGlyph();}}
        [SerializeField] private MapElementGraphic _glyph;
        [SerializeField] private Image _glyphDisc;
#if UNITY_EDITOR
        public static PrismIconGraphic Author(Transform parent,float left,float bottom,float right,float top)
        {return Create(parent,null,left,bottom,right,top);}
        public static PrismIconGraphic Create(Transform parent,ItemDefinition item,float left,float bottom,float right,float top)
        {
            var rect=CommerceUi.Rect(item!=null?"Prism "+Elements.DisplayName(item.PrismElement):"Prism Icon",parent,left,bottom,right,top);
            var graphic=rect.gameObject.AddComponent<PrismIconGraphic>();graphic.raycastTarget=false;graphic.Element=item!=null?item.PrismElement:default;graphic.AuthorGlyph();return graphic;
        }
        public void AuthorGlyph()
        {
            if(_glyphDisc==null){var found=transform.Find("Prism Glyph Ground");_glyphDisc=found!=null?found.GetComponent<Image>():CommerceUi.Art("Prism Glyph Ground",transform,CommerceUiTheme.Load()?.Circle,.27f,.29f,.73f,.71f);_glyphDisc.color=CommerceUi.Ink;}
            if(_glyph==null)
            {
                // Old edit-mode samples may still have the sprite child; it must not cover the native symbol.
                var old=transform.Find("Elemental Prism Glyph");
                if(old!=null){old.gameObject.SetActive(false);old.name="Retired Prism Glyph";if(Application.isPlaying)Destroy(old.gameObject);else DestroyImmediate(old.gameObject);}
                var socket=transform.Find("Prism Glyph Socket") as RectTransform;
                if(socket==null)socket=CommerceUi.Rect("Prism Glyph Socket",transform,.32f,.35f,.68f,.65f);
                _glyph=socket.GetComponentInChildren<MapElementGraphic>(true);
                if(_glyph==null)
                {
                    var rect=CommerceUi.Rect("Elemental Prism Glyph",socket);
                    rect.gameObject.AddComponent<CanvasRenderer>();_glyph=rect.gameObject.AddComponent<MapElementGraphic>();
                    var aspect=rect.gameObject.AddComponent<AspectRatioFitter>();aspect.aspectMode=AspectRatioFitter.AspectMode.FitInParent;aspect.aspectRatio=1;
                }
            }
            RefreshGlyph();
        }
#endif
        protected override void OnEnable(){base.OnEnable();RefreshGlyph();}
        private void RefreshGlyph()
        {
            if(_glyph==null)return;
            _glyph.Element=_element;_glyph.Symbol=MapNodeSymbol.Element;_glyph.enabled=true;
            _glyph.color=new Color(.98f,.94f,.80f);_glyph.raycastTarget=false;
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=GetPixelAdjustedRect();float size=Mathf.Min(r.width,r.height)*.47f;var c=r.center;
            var hue=MapElementGraphic.ElementColor(_element);
            Vector2[] pts={c+new Vector2(0,size),c+new Vector2(size*.64f,size*.48f),c+new Vector2(size*.58f,-size*.55f),c+new Vector2(0,-size),c+new Vector2(-size*.58f,-size*.55f),c+new Vector2(-size*.64f,size*.48f)};
            for(int i=0;i<6;i++)
            {
                Color facet=Color.Lerp(hue,i%2==0?Color.white:CommerceUi.Ink,i%2==0?.28f:.32f)*color;
                int at=vh.currentVertCount;vh.AddVert(c,facet,Vector2.zero);vh.AddVert(pts[i],facet,Vector2.zero);vh.AddVert(pts[(i+1)%6],facet,Vector2.zero);vh.AddTriangle(at,at+1,at+2);
                Edge(vh,pts[i],pts[(i+1)%6],Mathf.Max(1,size*.025f),CommerceUi.Gold*color);
            }
        }
        private static void Edge(VertexHelper vh,Vector2 a,Vector2 b,float width,Color tint)
        {var d=(b-a).normalized;var n=new Vector2(-d.y,d.x)*width*.5f;int at=vh.currentVertCount;vh.AddVert(a+n,tint,Vector2.zero);vh.AddVert(b+n,tint,Vector2.zero);vh.AddVert(b-n,tint,Vector2.zero);vh.AddVert(a-n,tint,Vector2.zero);vh.AddTriangle(at,at+1,at+2);vh.AddTriangle(at,at+2,at+3);}
    }
}
