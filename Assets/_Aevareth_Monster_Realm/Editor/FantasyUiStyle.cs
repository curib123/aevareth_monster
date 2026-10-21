using System.IO;
using System.Linq;
using Aevareth.Adventure;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Explicit imports for the original fantasy skin, shared by scene builders.</summary>
    internal static class FantasyUiStyle
    {
        private const string Art = "Assets/_Aevareth_Monster_Realm/Art/UI/Fantasy/";
        public static void Panel(Image image, float detailScale = 4f)
        {
            string path = Art + "fantasy-panel-v4.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) { AssetDatabase.ImportAsset(path); importer = (TextureImporter)AssetImporter.GetAtPath(path); }
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteBorder.x == 0)
            {
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.spriteBorder = new Vector4(180,180,180,180); importer.SaveAndReimport();
            }
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            image.type = Image.Type.Sliced; image.pixelsPerUnitMultiplier = detailScale; image.color = Color.white;
        }
        public static Sprite[] ElementCards()
        {
            string path = Art + "element-cards-v4.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) { AssetDatabase.ImportAsset(path); importer = (TextureImporter)AssetImporter.GetAtPath(path); }
            if (importer.userData != "Aevareth.ElementCards.Layout3" ||
                AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Count(s => s.name.StartsWith("card-")) != 10)
            {
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
                importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
                var factories = new SpriteDataProviderFactories(); factories.Init();
                var provider = factories.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
                var previous = provider.GetSpriteRects();
                int[] tops = { 15, 295, 567, 851, 1166 };
                int[] bottoms = { 294, 566, 850, 1165, 1515 };
                var cells = new SpriteRect[10];
                for (int i = 0; i < 10; i++)
                {
                    string name = "card-" + ((MapElement)i).ToString().ToLowerInvariant();
                    SpriteRect existing = previous.FirstOrDefault(cell => cell.name == name);
                    cells[i] = new SpriteRect { name = name,
                        rect = new Rect((i % 2) * 512, 1536 - bottoms[i / 2], 512, bottoms[i / 2] - tops[i / 2]),
                        alignment = SpriteAlignment.Center, pivot = Vector2.one * .5f,
                        border = new Vector4(140,110,120,110), spriteID = existing != null ? existing.spriteID : GUID.Generate() };
                }
                provider.SetSpriteRects(cells);
                provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(cells.Select(c=>new SpriteNameFileIdPair(c.name,c.spriteID)));
                provider.Apply();
                importer.userData = "Aevareth.ElementCards.Layout3";
                importer.SaveAndReimport();
            }
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            return Elements.All.Select(e => sprites.Single(s => s.name == "card-"+e.ToString().ToLowerInvariant())).ToArray();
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
