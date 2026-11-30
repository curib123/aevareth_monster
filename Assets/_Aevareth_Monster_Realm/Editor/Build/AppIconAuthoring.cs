using System;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Applies the game's launcher icons to the player settings. The PNGs in <see cref="Folder"/> are generated from the source art by
    /// <c>tools/icons/make_app_icons.py</c>; this tool imports them as uncompressed, readable textures and assigns every Android slot.
    /// </summary>
    public static class AppIconAuthoring
    {
        public const string Folder = "Assets/_Aevareth_Monster_Realm/Art/AppIcon/";

        [MenuItem("Tools/Aevareth/Project/Apply Game Icon")]
        public static void Apply()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder.TrimEnd('/') }))
                ConfigureTexture(AssetDatabase.GUIDToAssetPath(guid));
            SetKind(AndroidPlatformIconKind.Adaptive, size => new[] { Load("app-icon-adaptive-background-" + size), Load("app-icon-adaptive-foreground-" + size) });
            SetKind(AndroidPlatformIconKind.Round, size => new[] { Load("app-icon-round-" + size) });
            SetKind(AndroidPlatformIconKind.Legacy, size => new[] { Load("app-icon-legacy-" + size) });
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { Load("app-icon-default-512") }, IconKind.Any);
            AssetDatabase.SaveAssets();
        }

        private static Texture2D Load(string name)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + name + ".png");
            if (texture == null) throw new InvalidOperationException("Missing icon " + name + ". Run tools/icons/make_app_icons.py.");
            return texture;
        }

        private static void SetKind(PlatformIconKind kind, Func<int, Texture2D[]> textures)
        {
            var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            foreach (var icon in icons) icon.SetTextures(textures(icon.width));
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
        }

        private static void ConfigureTexture(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            bool source = path.EndsWith("app-icon-source.png", StringComparison.Ordinal);
            // The source art is documentation for the generator; only the launcher icons must be exact and readable.
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaSource = source ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = !source;
            importer.isReadable = !source;
            importer.textureCompression = source ? TextureImporterCompression.Compressed : TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }
    }
}
