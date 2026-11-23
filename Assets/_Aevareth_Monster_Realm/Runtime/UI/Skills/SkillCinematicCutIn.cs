using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>A bounded stage ribbon, sampled without an Animator or a monster asset dependency.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(CanvasRenderer))]
    public sealed class SkillCinematicCutIn : MaskableGraphic
    {
        [SerializeField] private SkillCinematicProfile _profile;
        [SerializeField] private Image _casterPortrait;
        [SerializeField] private Image _skillArtwork;
        [SerializeField] private Text _title;
        private SkillCinematicFrame _frame;
        private bool _enemy;
        public SkillCinematicProfile Profile => _profile;
        public float Opacity => _frame.CutInAlpha;
        public Image CasterPortrait => _casterPortrait;
        public const int MaximumVertices = 512;
        // This entire mesh and its image children stay inside the arena's reserved stage area.
        public static Rect LogicalBounds => new Rect(76, 1058, 928, 234);

        public void Configure(SkillCinematicProfile profile, Image casterPortrait, Image artwork, Text title, Sprite skillSprite)
        {
            _profile = profile; _casterPortrait = casterPortrait; _skillArtwork = artwork; _title = title;
            raycastTarget = false;
            if (_casterPortrait != null) { _casterPortrait.raycastTarget = false; _casterPortrait.preserveAspect = true; }
            if (_skillArtwork != null) { _skillArtwork.sprite = skillSprite; _skillArtwork.raycastTarget = false; _skillArtwork.preserveAspect = true; }
            if (_title != null) { _title.text = profile == null ? string.Empty : profile.Title; _title.raycastTarget = false; }
            ResetEffect();
        }

        public void BeginCast(Image caster, bool enemy)
        {
            _enemy = enemy;
            if (_casterPortrait != null) _casterPortrait.sprite = caster != null ? caster.sprite : null;
        }

        public void Sample(float canonicalTime, bool reducedMotion, bool reducedFlash, bool critical = false)
        {
            _frame = _profile == null ? SkillCinematicFrame.Neutral : _profile.Sample(canonicalTime, _enemy, critical, reducedMotion, reducedFlash);
            raycastTarget = false;
            float alpha = _frame.CutInAlpha;
            Place(_casterPortrait, new Vector2(_enemy ? 808 : 272, 1175), new Vector2(192, 206), alpha * 1.32f, Color.white);
            Place(_skillArtwork, new Vector2(_enemy ? 164 : 916, 1175), new Vector2(100, 124), alpha * 1.25f, Color.white);
            if (_title != null)
            {
                RectTransform rect = _title.rectTransform;
                rect.anchorMin = rect.anchorMax = Vector2.zero;
                rect.anchoredPosition = Project(new Vector2(_enemy ? 480 : 600, 1175) + Vector2.right * _frame.CutInOffset);
                rect.sizeDelta = Vector2.Scale(new Vector2(390, 116), rectTransform.rect.size / new Vector2(1080, 1920));
                _title.color = new Color(1f, .96f, .85f, Mathf.Clamp01(alpha * 1.38f));
            }
            SetVerticesDirty();
        }

        public void ResetEffect()
        {
            _frame = SkillCinematicFrame.Neutral;
            if (_casterPortrait != null) { _casterPortrait.sprite = null; _casterPortrait.color = Color.clear; _casterPortrait.rectTransform.localScale = Vector3.one; }
            if (_skillArtwork != null) _skillArtwork.color = Color.clear;
            if (_title != null) _title.color = Color.clear;
            SetVerticesDirty();
        }
        protected override void OnDisable() { ResetEffect(); base.OnDisable(); }

        private void Place(Image image, Vector2 center, Vector2 size, float alpha, Color tint)
        {
            if (image == null) return;
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.zero;
            image.rectTransform.anchoredPosition = Project(center + Vector2.right * _frame.CutInOffset);
            image.rectTransform.sizeDelta = Vector2.Scale(size, rectTransform.rect.size / new Vector2(1080, 1920));
            if (image == _casterPortrait && image.sprite != null)
            {
                var rect = image.rectTransform;
                var slot = new Rect((Vector2)rect.localPosition - rect.sizeDelta * .5f, rect.sizeDelta);
                MonsterSilhouetteLayout.FitInRect(image, image.sprite, new Rect(0, 0, 1, 1), slot, MonsterSizeContext.SkillCutIn);
            }
            tint.a = image.sprite == null ? 0f : Mathf.Clamp01(alpha);
            image.color = tint;
        }
        private Vector2 Project(Vector2 logical) => Vector2.Scale(logical / new Vector2(1080, 1920), rectTransform.rect.size);

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (_profile == null || _frame.CutInAlpha <= 0f) return;
            float alpha = _frame.CutInAlpha;
            float slope = _profile.SafePanelSlope * 140f;
            Color panel = Color.Lerp(new Color(.018f, .033f, .052f), _profile.SafePrimary, .1f); panel.a = Mathf.Clamp01(alpha * 1.35f);
            Quad(vertices, new Vector2(158, 1088 + slope), new Vector2(930, 1088 - slope), new Vector2(960, 1262 - slope), new Vector2(128, 1262 + slope), panel);
            Color primary = _profile.SafePrimary; primary.a = alpha * .64f;
            Color secondary = _profile.SafeSecondary; secondary.a = alpha * .8f;
            // Side facets and passing light trails give the portrait a sense of speed while
            // leaving the centre of the ribbon dark enough for the skill name to remain legible.
            Color facet = _profile.SafePrimary; facet.a = alpha * .16f;
            Quad(vertices, new Vector2(158,1090+slope), new Vector2(326,1090+slope*.55f),
                new Vector2(377,1260+slope*.4f), new Vector2(128,1260+slope), facet);
            facet = _profile.SafeSecondary; facet.a = alpha * .10f;
            Quad(vertices, new Vector2(775,1090-slope*.55f), new Vector2(930,1090-slope),
                new Vector2(960,1260-slope), new Vector2(825,1260-slope*.4f), facet);
            int streaks = Mathf.Clamp(_profile.AccentCount, 3, 10);
            Color streak = _profile.SafeSecondary; streak.a = alpha * .22f;
            float travel = (_frame.CutInFlow-.5f) * (32f + Mathf.Abs(_profile.SafePanelSlope) * 100f);
            for (int i=0; i<streaks; i++)
            {
                float jitter = ((_profile.DesignSeed >> (i % 12)) & 7) * 3f;
                float y = 1107f + i * (130f / streaks) + jitter * .2f;
                float x = 172f + jitter + travel;
                float length = 40f + ((_profile.DesignSeed >> (i % 9)) & 15) * 2f;
                Line(vertices, new Vector2(x,y), new Vector2(x+length,y+8f), 1.8f, streak);
                x = 854f - jitter - travel;
                Line(vertices, new Vector2(x,y+5f), new Vector2(x+length*.8f,y+13f), 1.5f, streak);
            }
            Line(vertices, new Vector2(158, 1088 + slope), new Vector2(930, 1088 - slope), 3, primary);
            Line(vertices, new Vector2(128, 1262 + slope), new Vector2(960, 1262 - slope), 3, secondary);
            // Element-specific silhouettes and role-specific rhythm are authored independently from the artwork.
            int count = Mathf.Clamp(_profile.AccentCount, 3, 10);
            for (int i = 0; i < count; i++)
            {
                float x = 360 + i * (480f / count);
                float offset = ((_profile.DesignSeed >> (i % 12)) & 7) * 2f;
                float y = 1109 + offset;
                switch (_profile.Element)
                {
                    case MapElement.Grass: Line(vertices, new Vector2(x-12,y),new Vector2(x+8,y+18),3,primary); Line(vertices,new Vector2(x+8,y+18),new Vector2(x+18,y+13),3,secondary); break;
                    case MapElement.Water: Line(vertices,new Vector2(x-16,y+6),new Vector2(x,y+16),3,primary); Line(vertices,new Vector2(x,y+16),new Vector2(x+18,y+4),3,primary); break;
                    case MapElement.Fire: Triangle(vertices,new Vector2(x-12,y),new Vector2(x+13,y),new Vector2(x+4,y+26),primary); break;
                    case MapElement.Air: Line(vertices,new Vector2(x-20,y),new Vector2(x+17,y+12),2,primary);Line(vertices,new Vector2(x-8,y+12),new Vector2(x+25,y+22),2,secondary);break;
                    case MapElement.Electric: Line(vertices,new Vector2(x+10,y),new Vector2(x-4,y+14),3,primary);Line(vertices,new Vector2(x-4,y+14),new Vector2(x+12,y+13),3,primary);Line(vertices,new Vector2(x+12,y+13),new Vector2(x,y+29),3,primary);break;
                    case MapElement.Ice: Triangle(vertices,new Vector2(x-9,y+13),new Vector2(x,y+29),new Vector2(x+9,y+13),secondary);Triangle(vertices,new Vector2(x-9,y+13),new Vector2(x+9,y+13),new Vector2(x,y),primary);break;
                    case MapElement.Light: Line(vertices,new Vector2(x-13,y+13),new Vector2(x+13,y+13),3,secondary);Line(vertices,new Vector2(x,y),new Vector2(x,y+26),3,secondary);break;
                    case MapElement.Dark: Line(vertices,new Vector2(x+12,y),new Vector2(x-6,y+13),4,primary);Line(vertices,new Vector2(x-6,y+13),new Vector2(x+12,y+26),4,primary);break;
                    case MapElement.Land: Line(vertices,new Vector2(x-16,y),new Vector2(x+16,y),4,primary);Line(vertices,new Vector2(x-11,y+9),new Vector2(x+11,y+9),3,secondary);break;
                    case MapElement.Dragonic: for(int claw=0;claw<3;claw++) Line(vertices,new Vector2(x-12+claw*9,y),new Vector2(x-6+claw*9,y+25-claw*3),3,primary);break;
                    case MapElement.Metal: Line(vertices,new Vector2(x-14,y+4),new Vector2(x+14,y+4),3,primary);Line(vertices,new Vector2(x-14,y+18),new Vector2(x+14,y+18),3,primary);Line(vertices,new Vector2(x-10,y+11),new Vector2(x+10,y+11),2,secondary);break;
                    case MapElement.Crystal: Triangle(vertices,new Vector2(x-12,y),new Vector2(x-5,y+22),new Vector2(x+2,y),primary);Triangle(vertices,new Vector2(x-1,y),new Vector2(x+6,y+28),new Vector2(x+13,y),secondary);break;
                    case MapElement.Wood: Line(vertices,new Vector2(x-14,y+12),new Vector2(x+14,y+12),7,primary);Line(vertices,new Vector2(x-6,y+12),new Vector2(x+6,y+12),2,secondary);break;
                    case MapElement.Glass: Triangle(vertices,new Vector2(x-9,y+10),new Vector2(x,y+28),new Vector2(x+9,y+10),secondary);Triangle(vertices,new Vector2(x-9,y+10),new Vector2(x+9,y+10),new Vector2(x,y),primary);break;
                    case MapElement.Hybrid: Line(vertices,new Vector2(x-14,y+6),new Vector2(x,y+20),3,primary);Line(vertices,new Vector2(x,y+20),new Vector2(x+14,y+6),3,secondary);break;
                    case MapElement.Tech: Line(vertices,new Vector2(x-10,y+4),new Vector2(x+10,y+4),2,primary);Line(vertices,new Vector2(x+10,y+4),new Vector2(x+10,y+22),2,primary);Line(vertices,new Vector2(x+10,y+22),new Vector2(x-10,y+22),2,primary);Line(vertices,new Vector2(x-10,y+22),new Vector2(x-10,y+4),2,primary);Line(vertices,new Vector2(x,y+13),new Vector2(x+20,y+13),2,secondary);break;
                    case MapElement.Mythic: Line(vertices,new Vector2(x-16,y+3),new Vector2(x,y+25),2,primary);Line(vertices,new Vector2(x,y+25),new Vector2(x+16,y+6),2,secondary);Line(vertices,new Vector2(x-16,y+3),new Vector2(x+16,y+6),1,primary);break;
                    case MapElement.Poison: Triangle(vertices,new Vector2(x-11,y),new Vector2(x+11,y),new Vector2(x,y+19),primary);Line(vertices,new Vector2(x-15,y+23),new Vector2(x+15,y+23),2,secondary);break;
                    default: Line(vertices,new Vector2(x-15,y+13),new Vector2(x,y+25),2,primary);Line(vertices,new Vector2(x,y+25),new Vector2(x+15,y+13),2,primary);Line(vertices,new Vector2(x+15,y+13),new Vector2(x,y),2,secondary);Line(vertices,new Vector2(x,y),new Vector2(x-15,y+13),2,secondary);break;
                }
                float top = 1242 - offset * .3f;
                switch (_profile.Category)
                {
                    case SkillRole.Direct: Line(vertices,new Vector2(x-14,top-9),new Vector2(x+15,top+10),3,secondary);break;
                    case SkillRole.Shield: Line(vertices,new Vector2(x-14,top+5),new Vector2(x,top-8),3,secondary);Line(vertices,new Vector2(x,top-8),new Vector2(x+14,top+5),3,secondary);break;
                    case SkillRole.Buff: Line(vertices,new Vector2(x-10,top-6),new Vector2(x,top+6),3,secondary);Line(vertices,new Vector2(x,top+6),new Vector2(x+10,top-6),3,secondary);break;
                    case SkillRole.Debuff: Line(vertices,new Vector2(x,top-13),new Vector2(x,top+8),2,secondary);break;
                    default: Line(vertices,new Vector2(x-14,top),new Vector2(x+14,top),2,secondary);break;
                }
            }
            // Tactical variants carry a second narrow signature rail, without covering the subject/title.
            int behavior = (int)_profile.Behavior;
            for (int i = 0; i < behavior; i++)
            {
                float x = 390 + i * 64;
                Line(vertices,new Vector2(x,1070),new Vector2(x+26,1070 + (behavior % 2 == 0 ? 7 : -7)),2,secondary);
            }
        }
        private Vector2 VertexPoint(Vector2 logical)
        {
            logical.x = _enemy ? 1080f - logical.x : logical.x;
            // Clamp the complete slide, panel and all accents to the reserved stage rectangle.
            logical.x = Mathf.Clamp(logical.x + _frame.CutInOffset, LogicalBounds.xMin, LogicalBounds.xMax);
            logical.y = Mathf.Clamp(logical.y, LogicalBounds.yMin, LogicalBounds.yMax);
            return rectTransform.rect.min + Project(logical);
        }
        private void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color tint)
        {
            Vector2 normal = new Vector2(-(b-a).y,(b-a).x).normalized * width * .5f;
            Quad(vh,a-normal,b-normal,b+normal,a+normal,tint);
        }
        private void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tint)
        {
            if (vh.currentVertCount + 4 > MaximumVertices) return;
            int first=vh.currentVertCount;vh.AddVert(VertexPoint(a),tint,Vector2.zero);vh.AddVert(VertexPoint(b),tint,Vector2.zero);
            vh.AddVert(VertexPoint(c),tint,Vector2.zero);vh.AddVert(VertexPoint(d),tint,Vector2.zero);
            vh.AddTriangle(first,first+1,first+2);vh.AddTriangle(first,first+2,first+3);
        }
        private void Triangle(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color tint)
        {
            if (vh.currentVertCount + 3 > MaximumVertices) return;
            int first=vh.currentVertCount;vh.AddVert(VertexPoint(a),tint,Vector2.zero);vh.AddVert(VertexPoint(b),tint,Vector2.zero);vh.AddVert(VertexPoint(c),tint,Vector2.zero);vh.AddTriangle(first,first+1,first+2);
        }
    }
}
