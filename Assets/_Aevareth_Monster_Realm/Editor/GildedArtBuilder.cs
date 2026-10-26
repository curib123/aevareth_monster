using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    /// <summary>Imports approved painted ornaments as editable sprite regions, never as live screen controls.</summary>
    internal static class GildedArtBuilder
    {
        internal const string Art = "Assets/_Aevareth_Monster_Realm/Art/UI/Sigil/";
        internal static readonly Color Ink = new Color(.063f, .173f, .188f);
        internal static readonly Color Gold = new Color(.73f, .58f, .33f);
        internal static readonly Color Paper = new Color(.955f, .921f, .830f);
        internal static Font Heading => AssetDatabase.LoadAssetAtPath<Font>("Assets/_Aevareth_Monster_Realm/Art/UI/Selection/Enhanced/Fonts/Cinzel.ttf");
        internal static Sprite Sprite(string name)
        {
            if (new[]{"PanelBorder","CardBorder","CharacterBorder","HeaderBorder","DockBorder"}.Contains(name)) name="CleanPanel";
            return AssetDatabase.LoadAllAssetsAtPath(Art + Source(name)).OfType<Sprite>().First(s => s.name == name);
        }
        private static string Source(string name)
        {
            if(name=="CleanPanel"||name=="Paper")return "gilded-panel.png";
            if(name=="CleanButton")return "gilded-button.png";
            if (name.StartsWith("Terrace")) return "gilded-terrace.png";
            if (name == "TitleArt" || name == "OuterFrame") return "gilded-title-source.png";
            if (name == "BackIcon" || name == "CharacterBorder") return "gilded-character-source.png";
            if (name == "Loading" || name == "Paper") return "gilded-loading-source.png";
            if (name == "CardBorder") return "gilded-starter-source.png";
            return "gilded-home-source.png";
        }
        internal static void Import()
        {
            Sheet("gilded-panel.png",new SpriteMetaData{name="CleanPanel",rect=new Rect(0,0,2172,724),pivot=Vector2.one*.5f,alignment=9,border=new Vector4(70,70,70,70)},
                new SpriteMetaData{name="Paper",rect=new Rect(980,300,160,90),pivot=Vector2.one*.5f,alignment=9});
            Sheet("gilded-button.png",new SpriteMetaData{name="CleanButton",rect=new Rect(0,0,2172,724),pivot=Vector2.one*.5f,alignment=9,border=new Vector4(300,100,300,100)});
            Sheet("gilded-terrace.png", Slice("Terrace", 0, 0, 941, 1672), Slice("TerraceCard", 0, 180, 941, 320));
            Sheet("gilded-title-source.png", Slice("TitleArt", 0, 0, 941, 1450), Slice("OuterFrame", 0, 0, 941, 1672, new Vector4(20,20,20,20)));
            Sheet("gilded-character-source.png", Slice("BackIcon", 44, 26, 103, 103), Slice("CharacterBorder", 60, 387, 402, 850, new Vector4(24,24,24,24)));
            Sheet("gilded-loading-source.png", Slice("Loading", 0, 0, 941, 1672), Slice("Paper", 320, 54, 160, 90));
            Sheet("gilded-starter-source.png", Slice("CardBorder", 48, 484, 845, 286, new Vector4(30, 20, 30, 20)));
            Sheet("gilded-home-source.png",
                Slice("HeaderBorder", 0, 0, 941, 152, new Vector4(18, 12, 18, 12)),
                Slice("PanelBorder", 82, 789, 777, 156, new Vector4(35, 18, 35, 18)),
                Slice("ButtonBorder", 32, 1382, 877, 106, new Vector4(24, 17, 24, 17)),
                Slice("DockBorder", 0, 1504, 941, 168, new Vector4(16, 12, 16, 14)),
                Slice("Divider", 301, 239, 337, 23),
                Slice("HomeIcon", 107, 1511, 115, 115), Slice("AdventureIcon", 417, 1511, 115, 115), Slice("CodexIcon", 717, 1511, 115, 115),
                Slice("CoinIcon", 204, 49, 61, 62), Slice("CrystalIcon", 470, 43, 55, 75),
                Slice("BagIcon", 744, 50, 43, 58), Slice("SettingsIcon", 840, 48, 59, 59));
        }
        private static SpriteMetaData Slice(string name, float x, float top, float width, float height, Vector4 border = default) =>
            new SpriteMetaData { name = name, rect = new Rect(x, 1672 - top - height, width, height), pivot = Vector2.one * .5f, alignment = 9, border = border };
        private static void Sheet(string file, params SpriteMetaData[] slices)
        {
            string path = Art + file;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new InvalidOperationException("Missing approved artwork: " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 100;
            importer.mipmapEnabled = false; importer.alphaIsTransparency = true;
            importer.maxTextureSize = 4096; importer.npotScale=TextureImporterNPOTScale.None; importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear; importer.wrapMode = TextureWrapMode.Clamp;
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            if (provider == null) throw new InvalidOperationException("Missing sprite data provider: " + path);
            provider.InitSpriteEditorDataProvider();
            var existing = provider.GetSpriteRects().ToDictionary(sprite => sprite.name);
            var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            var nameIds = names.GetNameFileIdPairs().ToList();
            var regions = new SpriteRect[slices.Length];
            for (int i = 0; i < slices.Length; i++)
            {
                SpriteMetaData slice = slices[i];
                // Reuse each region and its name/file-ID mapping so authored references survive reimport.
                if (!existing.TryGetValue(slice.name, out var region))
                {
                    var previousName = nameIds.FirstOrDefault(pair => pair.name == slice.name);
                    region = new SpriteRect { name = slice.name,
                        spriteID = previousName != null ? previousName.GetFileGUID() : GUID.Generate() };
                }
                region.rect = slice.rect;
                region.pivot = slice.pivot;
                region.alignment = (SpriteAlignment)slice.alignment;
                region.border = slice.border;
                regions[i] = region;
                if (!nameIds.Any(pair => pair.name == slice.name))
                    nameIds.Add(new SpriteNameFileIdPair(slice.name, region.spriteID));
            }
            provider.SetSpriteRects(regions);
            names.SetNameFileIdPairs(nameIds);
            provider.Apply();
            importer.SaveAndReimport();
        }
        internal static Image Surface(string name, Transform parent, string border = "PanelBorder", bool primary = false)
        {
            if(primary){var button=CreateImage(name,parent,Sprite("CleanButton"));button.type=Image.Type.Sliced;button.pixelsPerUnitMultiplier=5;return button;}
            Image face = CreateImage(name, parent, primary ? null : Sprite("Paper"));
            face.color = primary ? Ink : Color.white;
            Image edge = CreateImage("Gilded Ornament", face.transform, Sprite(border));
            Stretch(edge.rectTransform); edge.type = Image.Type.Sliced; edge.fillCenter = false;
            if(edge.sprite.name=="CleanPanel")edge.pixelsPerUnitMultiplier=3;
            edge.raycastTarget = false;
            return face;
        }
        internal static void StyleSurface(Image image, string border = "PanelBorder", bool primary = false)
        {
            if (image == null) return;
            foreach(Transform child in image.transform.Cast<Transform>().Where(t=>t.name=="Surface"||t.name=="Button Face"||t.name=="Parchment Input Face"||t.name=="Ivory Button Face").ToArray())UnityEngine.Object.DestroyImmediate(child.gameObject);
            image.sprite = primary ? null : Sprite("Paper"); image.type = Image.Type.Simple;
            image.color = primary ? Ink : Color.white;
            foreach (var outline in image.GetComponents<Outline>()) UnityEngine.Object.DestroyImmediate(outline);
            Transform previous = image.transform.Find("Gilded Ornament"); if (previous != null) UnityEngine.Object.DestroyImmediate(previous.gameObject);
            if(primary){image.sprite=Sprite("CleanButton");image.type=Image.Type.Sliced;image.pixelsPerUnitMultiplier=5;image.color=Color.white;return;}
            Image edge = CreateImage("Gilded Ornament", image.transform, Sprite(border));
            Stretch(edge.rectTransform); edge.type = Image.Type.Sliced; edge.fillCenter = false; edge.raycastTarget = false;
            if(edge.sprite.name=="CleanPanel")edge.pixelsPerUnitMultiplier=3;
        }
        internal static void Format(Text text, int size = 32, bool heading = false, Color? tint = null)
        {
            if (text == null) return;
            text.color = tint ?? Ink; text.fontSize = text.resizeTextMaxSize = size;
            text.resizeTextForBestFit = true; text.resizeTextMinSize = Mathf.Min(20, size);
            if (heading) text.font = Heading;
            text.fontStyle=heading?FontStyle.Bold:FontStyle.Normal;
            foreach (var shadow in text.GetComponents<Shadow>()) UnityEngine.Object.DestroyImmediate(shadow);
        }
        internal static void Primary(Button button, string caption)
        {
            StyleSurface(button.GetComponent<Image>(), "ButtonBorder", true);
            button.transition = Selectable.Transition.ColorTint; button.spriteState = default;
            var colors = ColorBlock.defaultColorBlock; colors.highlightedColor = new Color(.90f, .96f, .93f);
            colors.selectedColor = new Color(.84f, .95f, .91f); button.colors = colors; button.targetGraphic = button.GetComponent<Image>();
            Text label = button.GetComponentsInChildren<Text>(true).FirstOrDefault();
            if (label != null) { label.text = caption; Format(label, 39, true, new Color(.96f, .89f, .68f)); SanctuaryUi.Region(label.rectTransform, .08f, .10f, .92f, .90f); }
        }
    }
}
