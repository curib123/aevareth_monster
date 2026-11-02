using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicitly binds the shared skill-role illustrations to the existing UI theme.</summary>
    public static class SkillRoleArtworkAuthoring
    {
        [MenuItem("Tools/Aevareth/Skills/Bind Role Artwork")]
        public static void BindRoleArtwork()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var theme = CommerceUiTheme.Load();
            if (theme == null) throw new InvalidOperationException("The commerce UI theme is missing.");
            var sprites = Enum.GetValues(typeof(SkillRole)).Cast<SkillRole>()
                .Select(role => AssetDatabase.LoadAssetAtPath<Sprite>(
                    "Assets/_Aevareth_Monster_Realm/Art/UI/Skills/role_" + role.ToString().ToLowerInvariant() + ".png"))
                .ToArray();
            if (sprites.Any(sprite => sprite == null)) throw new InvalidOperationException("Skill-role artwork is missing.");
            theme.SkillRoles = sprites;
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssetIfDirty(theme);
        }
    }
}
