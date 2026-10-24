using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Native text projected toward a fading horizon; no render textures or external video.</summary>
    public sealed class JourneyCrawlText : Text
    {
        private float _progress;
        public void SetProgress(float progress){progress=Mathf.Clamp01(progress);if(Mathf.Approximately(progress,_progress))return;_progress=progress;SetVerticesDirty();}
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            base.OnPopulateMesh(mesh);if(mesh.currentVertCount==0)return;
            UIVertex vertex=default;float top=float.MinValue,bottom=float.MaxValue;
            for(int i=0;i<mesh.currentVertCount;i++){mesh.PopulateUIVertex(ref vertex,i);top=Mathf.Max(top,vertex.position.y);bottom=Mathf.Min(bottom,vertex.position.y);}
            Rect rect=rectTransform.rect;float height=Mathf.Max(1,rect.height),travel=_progress*(top-bottom+height*3);
            for(int i=0;i<mesh.currentVertCount;i++)
            {
                mesh.PopulateUIVertex(ref vertex,i);float depth=(travel-(top-vertex.position.y))/height;
                float safe=Mathf.Max(0,depth),scale=1/(1+safe*1.35f);
                float opacity=Mathf.SmoothStep(0,1,Mathf.Clamp01(depth/.055f))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.5f,2.5f,depth)));
                vertex.position=new Vector3(rect.center.x+(vertex.position.x-rect.center.x)*scale,rect.yMin+height*1.2f*safe/(1+safe),0);
                Color32 tint=vertex.color;tint.a=(byte)(tint.a*opacity);vertex.color=tint;mesh.SetUIVertex(vertex,i);
            }
        }
    }
}
