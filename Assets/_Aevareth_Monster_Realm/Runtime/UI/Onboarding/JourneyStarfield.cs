using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class JourneyStarfield : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();var random=new System.Random(41721);Rect bounds=rectTransform.rect;
            for(int i=0;i<150;i++)
            {
                float x=bounds.xMin+(float)random.NextDouble()*bounds.width,y=bounds.yMin+(float)random.NextDouble()*bounds.height;
                float size=.6f+(float)random.NextDouble()*1.5f;Color tint=Color.Lerp(new Color(.28f,.42f,.50f,.35f),new Color(.98f,.91f,.72f,.9f),(float)random.NextDouble())*color;
                Quad(mesh,x,y,size,size,tint);
                if(i%31==0){Quad(mesh,x,y,size*4,.6f,tint);Quad(mesh,x,y,.6f,size*4,tint);}
            }
        }
        private static void Quad(VertexHelper mesh,float x,float y,float w,float h,Color tint)
        {
            int start=mesh.currentVertCount;mesh.AddVert(new Vector3(x-w/2,y-h/2),tint,Vector2.zero);mesh.AddVert(new Vector3(x-w/2,y+h/2),tint,Vector2.zero);mesh.AddVert(new Vector3(x+w/2,y+h/2),tint,Vector2.zero);mesh.AddVert(new Vector3(x+w/2,y-h/2),tint,Vector2.zero);mesh.AddTriangle(start,start+1,start+2);mesh.AddTriangle(start,start+2,start+3);
        }
    }
}
