using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>A compact symbol for the gameplay role of a skill.</summary>
    [DisallowMultipleComponent]
    public sealed class SkillRoleIcon : MaskableGraphic
    {
        [SerializeField] private SkillRole _role;
        [SerializeField] private Color _artworkTint = Color.white;
        public SkillRole Role => _role;

        private Sprite Artwork
        {
            get
            {
                var theme = CommerceUiTheme.Load();
                int index = (int)_role;
                return theme != null && theme.SkillRoles != null && index >= 0 && index < theme.SkillRoles.Length
                    ? theme.SkillRoles[index] : null;
            }
        }

        public override Texture mainTexture => Artwork != null ? Artwork.texture : base.mainTexture;

        public void SetType(SkillType type) => SetRole(type == SkillType.Attack ? SkillRole.Direct :
            type == SkillType.Buff ? SkillRole.Buff : type == SkillType.Debuff ? SkillRole.Debuff :
            type == SkillType.Shield ? SkillRole.Shield : SkillRole.Ultimate);

        public void SetRole(SkillRole role)
        {
            if (_role == role) return;
            _role = role;
            SetVerticesDirty();
            SetMaterialDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect rect = GetPixelAdjustedRect();
            float size = Mathf.Min(rect.width, rect.height);
            if (size <= 0) return;
            Vector2 center = rect.center;
            var artwork = Artwork;
            if (artwork != null)
            {
                var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(artwork);
                var tint = _artworkTint;
                tint.a *= color.a;
                float half = size * .5f;
                mesh.AddVert(center + new Vector2(-half, -half), tint, new Vector2(uv.x, uv.y));
                mesh.AddVert(center + new Vector2(-half, half), tint, new Vector2(uv.x, uv.w));
                mesh.AddVert(center + new Vector2(half, half), tint, new Vector2(uv.z, uv.w));
                mesh.AddVert(center + new Vector2(half, -half), tint, new Vector2(uv.z, uv.y));
                mesh.AddTriangle(0, 1, 2); mesh.AddTriangle(0, 2, 3);
                return;
            }
            void Line(float ax,float ay,float bx,float by,float width=0.09f)
            {
                Vector2 a=center+new Vector2(ax,ay)*size, b=center+new Vector2(bx,by)*size;
                Vector2 d=b-a;
                if (d.sqrMagnitude < .0001f) return;
                Vector2 n=new Vector2(-d.y,d.x).normalized*(width*size*.5f);
                int i=mesh.currentVertCount;
                mesh.AddVert(a-n,color,Vector2.zero);mesh.AddVert(a+n,color,Vector2.zero);
                mesh.AddVert(b+n,color,Vector2.zero);mesh.AddVert(b-n,color,Vector2.zero);
                mesh.AddTriangle(i,i+1,i+2);mesh.AddTriangle(i,i+2,i+3);
            }
            switch (_role)
            {
                case SkillRole.Ranged: // arrow
                    Line(-.34f,-.30f,.30f,.34f);Line(.04f,.34f,.30f,.34f);Line(.30f,.34f,.30f,.08f);
                    Line(-.34f,-.30f,-.14f,-.30f);Line(-.34f,-.30f,-.34f,-.10f);break;
                case SkillRole.Direct: // crossed blades
                    Line(-.31f,-.31f,.29f,.29f);Line(-.31f,.29f,.29f,-.31f);
                    Line(-.32f,-.13f,-.13f,-.32f);Line(.13f,-.32f,.32f,-.13f);break;
                case SkillRole.Buff: // rising arrow and plus
                    Line(-.24f,-.30f,-.24f,.28f);Line(-.38f,.12f,-.24f,.28f);Line(-.24f,.28f,-.10f,.12f);
                    Line(.12f,0,.38f,0);Line(.25f,-.13f,.25f,.13f);break;
                case SkillRole.Shield:
                    Line(-.32f,.30f,.32f,.30f);Line(-.32f,.30f,-.29f,-.08f);
                    Line(.32f,.30f,.29f,-.08f);Line(-.29f,-.08f,0,-.36f);Line(.29f,-.08f,0,-.36f);break;
                case SkillRole.Debuff: // falling arrow and minus
                    Line(-.24f,.30f,-.24f,-.28f);Line(-.38f,-.12f,-.24f,-.28f);Line(-.24f,-.28f,-.10f,-.12f);
                    Line(.12f,0,.38f,0);break;
                case SkillRole.Ultimate: // eight-point star
                    Line(-.36f,0,.36f,0);Line(0,-.36f,0,.36f);
                    Line(-.25f,-.25f,.25f,.25f,.065f);Line(-.25f,.25f,.25f,-.25f,.065f);break;
            }
        }
    }
}
