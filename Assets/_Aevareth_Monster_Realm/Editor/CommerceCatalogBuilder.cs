using System;
using System.IO;
using Aevareth.Adventure;
using UnityEditor;
using UnityEngine;
namespace Aevareth.Editor
{
    public static class CommerceCatalogBuilder
    {
        private const string Root="Assets/_Aevareth_Monster_Realm";
        public static void Build()
        {
            string project=Path.GetFullPath(Path.Combine(Application.dataPath,"..")).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            if(!string.Equals(project,Path.GetFullPath("C:/Users/studi/aevareth-sigil-validation"),StringComparison.OrdinalIgnoreCase)||PlayerSettings.companyName!="CodexValidation"||PlayerSettings.productName!="AevarethExplorationValidated")
                throw new InvalidOperationException("Commerce asset authoring requires the disposable validation project/identity.");
            foreach(string path in AssetDatabase.FindAssets("t:Texture2D",new[]{Root+"/Art/UI/Commerce"}))
            {
                string file=AssetDatabase.GUIDToAssetPath(path);var importer=(TextureImporter)AssetImporter.GetAtPath(file);
                importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;importer.mipmapEnabled=false;importer.alphaIsTransparency=true;
                importer.maxTextureSize=2048;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.filterMode=FilterMode.Bilinear;importer.SaveAndReimport();
            }
            string folder=Root+"/Resources/Aevareth/Commerce";Directory.CreateDirectory(folder);AssetDatabase.Refresh();string assetPath=folder+"/CommerceCatalog.asset";
            var defaults=CommerceCatalog.CreateDefaults();var catalog=AssetDatabase.LoadAssetAtPath<CommerceCatalog>(assetPath);
            if(catalog==null){catalog=UnityEngine.Object.Instantiate(defaults);AssetDatabase.CreateAsset(catalog,assetPath);}
            else EditorUtility.CopySerialized(defaults,catalog);
            UnityEngine.Object.DestroyImmediate(defaults);
            foreach(var item in catalog.Items)
            {
                item.Icon=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/UI/Commerce/Items/"+item.Id+".png");
                if(item.Icon==null)throw new InvalidOperationException("Missing approved item artwork: "+item.Id);
            }
            EditorUtility.SetDirty(catalog);AssetDatabase.SaveAssets();
        }
    }
}
