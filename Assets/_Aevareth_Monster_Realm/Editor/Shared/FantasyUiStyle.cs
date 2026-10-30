using System.IO;
using System.Linq;
using Aevareth.Adventure;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Explicit imports for the original fantasy skin, shared by scene builders.</summary>
    internal static class FantasyUiStyle
    {
        internal const string Art = "Assets/_Aevareth_Monster_Realm/Art/UI/Generated/";
        internal static Sprite Sprite(string relativePath)
        {
            string path = Art + relativePath;
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
                throw new System.InvalidOperationException("Generated UI sprite is missing; regenerate/import the UI kit: " + path);
            return sprite;
        }

        public static void Panel(Image image, float detailScale = 1f)
        {
            image.sprite = Sprite("Panels/panel.png");
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f;
            image.color = Color.white;
        }

        public static Sprite[] ElementCards() => Elements.All.Select(element =>
            Sprite("Frames/skill_frame_" +
                (element == MapElement.Grass ? "land" : element.ToString().ToLowerInvariant()) + ".png")).ToArray();

        internal static void ApplyToScene(UnityEngine.SceneManagement.Scene scene)
        {
            var theme = AssetDatabase.LoadAssetAtPath<Aevareth.UI.AevarethUiTheme>(
                "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/AevarethUiTheme.asset");
            if (theme == null) throw new System.InvalidOperationException("The generated Aevareth UI theme is missing.");
            foreach (GameObject root in scene.GetRootGameObjects())
                Aevareth.UI.AevarethUiSkin.Apply(root.transform, theme);
        }

        internal static Rect VisibleRect(Sprite sprite)
        {
            var texture = new Texture2D(2,2,TextureFormat.RGBA32,false);
            try
            {
                texture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite)),false);
                Color32[] pixels = texture.GetPixels32();
                Vector2 scale = new Vector2(texture.width/(float)sprite.texture.width,texture.height/(float)sprite.texture.height);
                Rect source = new Rect(Vector2.Scale(sprite.rect.position,scale),Vector2.Scale(sprite.rect.size,scale));
                int l=(int)source.xMin,r=(int)source.xMax,b=(int)source.yMin,t=(int)source.yMax;
                int minX=r,minY=t,maxX=-1,maxY=-1;
                for(int y=b;y<t;y++) for(int x=l;x<r;x++)
                {
                    if(pixels[y*texture.width+x].a<32) continue;
                    minX=Mathf.Min(minX,x); minY=Mathf.Min(minY,y); maxX=Mathf.Max(maxX,x); maxY=Mathf.Max(maxY,y);
                }
                return maxX<minX ? new Rect(0,0,1,1) : Rect.MinMaxRect((minX-source.x)/source.width,(minY-source.y)/source.height,
                    (maxX+1-source.x)/source.width,(maxY+1-source.y)/source.height);
            }
            finally { Object.DestroyImmediate(texture); }
        }
    }
}
