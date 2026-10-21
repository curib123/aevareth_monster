using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Clips an atlas pose with its baked convex hull without mutating runtime sprite geometry.</summary>
    [DisallowMultipleComponent]
    public sealed class ExplorationAvatarMesh : BaseMeshEffect
    {
        private Vector2[] _outline;
        private Vector2 _sourceSize;

        public void Configure(Vector2[] outline, Vector2 sourceSize)
        {
            if (ReferenceEquals(_outline, outline) && _sourceSize == sourceSize) return;
            _outline = outline;
            _sourceSize = sourceSize;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || _outline == null || _outline.Length < 3 || _sourceSize.x <= 0 || _sourceSize.y <= 0) return;
            var image = graphic as Image;
            if (image == null || image.sprite == null) return;
            Rect bounds = image.GetPixelAdjustedRect();
            Vector4 uv = DataUtility.GetOuterUV(image.sprite);
            mesh.Clear();
            for (int i = 0; i < _outline.Length; i++)
            {
                Vector2 point = new Vector2(Mathf.Clamp01(_outline[i].x / _sourceSize.x),
                    Mathf.Clamp01(_outline[i].y / _sourceSize.y));
                var vertex = UIVertex.simpleVert;
                vertex.position = new Vector3(bounds.xMin + point.x * bounds.width, bounds.yMin + point.y * bounds.height);
                vertex.uv0 = new Vector2(Mathf.Lerp(uv.x,uv.z,point.x),Mathf.Lerp(uv.y,uv.w,point.y));
                vertex.color = image.color;
                mesh.AddVert(vertex);
            }
            for (int i = 1; i < _outline.Length - 1; i++) mesh.AddTriangle(0,i,i+1);
        }
    }
}
