using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public enum MapNodeSymbol { Element, Lock, Star, Crown, Story, Dialogue, Battle, Treasure, Camp, Portal }

    /// <summary>Draws a small elemental badge symbol with bounded native UI geometry.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MapElementGraphic : MaskableGraphic
    {
        [SerializeField] private MapElement _element;
        [SerializeField] private MapNodeSymbol _symbol;

        private static readonly Vector2[] Leaf =
        {
            new Vector2(0f, 0.5f), new Vector2(0.28f, 0.27f), new Vector2(0.42f, -0.04f),
            new Vector2(0.26f, -0.35f), new Vector2(0f, -0.5f), new Vector2(-0.26f, -0.35f),
            new Vector2(-0.42f, -0.04f), new Vector2(-0.28f, 0.27f)
        };
        private static readonly Vector2[] Droplet =
        {
            new Vector2(0f, 0.5f), new Vector2(0.28f, 0.10f), new Vector2(0.42f, -0.10f),
            new Vector2(0.36f, -0.33f), new Vector2(0.20f, -0.47f), new Vector2(0f, -0.5f),
            new Vector2(-0.20f, -0.47f), new Vector2(-0.36f, -0.33f),
            new Vector2(-0.42f, -0.10f), new Vector2(-0.28f, 0.10f)
        };
        private static readonly Vector2[] Flame =
        {
            new Vector2(0.08f, 0.5f), new Vector2(0.17f, 0.20f), new Vector2(0.33f, 0.25f),
            new Vector2(0.42f, 0f), new Vector2(0.36f, -0.30f), new Vector2(0.18f, -0.47f),
            new Vector2(-0.08f, -0.5f), new Vector2(-0.32f, -0.35f),
            new Vector2(-0.42f, -0.10f), new Vector2(-0.33f, 0.15f), new Vector2(-0.12f, 0.35f)
        };
        private static readonly Vector2[] Bolt =
        {
            new Vector2(.06f,.49f), new Vector2(-.38f,-.08f), new Vector2(-.07f,-.08f),
            new Vector2(-.18f,-.49f), new Vector2(.38f,.14f), new Vector2(.06f,.14f)
        };

        private static readonly Vector2[] Star =
        {
            new Vector2(0f, 0.50f), new Vector2(0.13f, 0.18f), new Vector2(0.48f, 0.15f),
            new Vector2(0.21f, -0.07f), new Vector2(0.29f, -0.40f), new Vector2(0f, -0.21f),
            new Vector2(-0.29f, -0.40f), new Vector2(-0.21f, -0.07f),
            new Vector2(-0.48f, 0.15f), new Vector2(-0.13f, 0.18f)
        };
        private static readonly Vector2[] Crown =
        {
            new Vector2(-0.48f, 0.28f), new Vector2(-0.24f, 0.04f), new Vector2(0f, 0.48f),
            new Vector2(0.24f, 0.04f), new Vector2(0.48f, 0.28f),
            new Vector2(0.35f, -0.38f), new Vector2(-0.35f, -0.38f)
        };

        public MapNodeSymbol Symbol
        {
            get => _symbol;
            set
            {
                if (_symbol == value) return;
                _symbol = value;
                SetVerticesDirty();
            }
        }

        public MapElement Element
        {
            get => _element;
            set
            {
                if (_element == value) return;
                _element = value;
                SetVerticesDirty();
            }
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            if (AddEventSymbol(vertices)) return;
            if (_symbol == MapNodeSymbol.Lock)
            {
                AddRectangle(vertices, -0.34f, -0.45f, 0.68f, 0.54f);
                AddRectangle(vertices, -0.28f, 0.02f, 0.16f, 0.35f);
                AddRectangle(vertices, 0.12f, 0.02f, 0.16f, 0.35f);
                AddRectangle(vertices, -0.20f, 0.30f, 0.40f, 0.16f);
                return;
            }
            if (_symbol == MapNodeSymbol.Element)
            {
                switch (_element)
                {
                    case MapElement.Air: AddWind(vertices); return;
                    case MapElement.Electric: AddFan(vertices, Bolt, new Vector2(-.01f,.015f)); return;
                    case MapElement.Ice: AddSnowflake(vertices); return;
                    case MapElement.Light: AddSun(vertices); return;
                    case MapElement.Dark: AddCrescent(vertices); return;
                    case MapElement.Poison: AddFlask(vertices); return;
                    case MapElement.Psychic: AddEye(vertices); return;
                    case MapElement.Land:
                        AddStroke(vertices, new[] { new Vector2(-.45f,-.35f), new Vector2(-.22f,.12f), new Vector2(0,.42f), new Vector2(.22f,.12f), new Vector2(.45f,-.35f), new Vector2(-.45f,-.35f) }, .06f);
                        AddLine(vertices,new Vector2(-.3f,-.12f),new Vector2(.3f,-.12f),.06f); return;
                    case MapElement.Dragonic:
                        for(int i=0;i<3;i++) AddStroke(vertices,new[] { new Vector2(-.34f+i*.27f,.40f-i*.07f),new Vector2(-.43f+i*.27f,.04f),new Vector2(-.24f+i*.27f,-.42f+i*.08f) },.065f);
                        return;
                    case MapElement.Mythic:
                        AddStroke(vertices,new[] { new Vector2(-.4f,-.24f),new Vector2(-.2f,.32f),new Vector2(.28f,.18f),new Vector2(.38f,-.30f),new Vector2(-.4f,-.24f) },.045f);
                        AddDisc(vertices,new Vector2(-.2f,.32f),.075f,8); AddDisc(vertices,new Vector2(.28f,.18f),.065f,8); AddDisc(vertices,new Vector2(.38f,-.30f),.06f,8); return;
                    case MapElement.Metal:
                        AddStroke(vertices,Polygon(.42f,6,.5236f),.06f); AddLine(vertices,new Vector2(-.26f,.08f),new Vector2(.26f,.08f),.05f); AddLine(vertices,new Vector2(-.26f,-.1f),new Vector2(.26f,-.1f),.05f); return;
                    case MapElement.Crystal:
                        for(int i=-1;i<=1;i++) AddStroke(vertices,new[] { new Vector2(i*.24f-.1f,-.36f),new Vector2(i*.24f,.42f-Mathf.Abs(i)*.14f),new Vector2(i*.24f+.1f,-.36f) },.05f);
                        return;
                    case MapElement.Wood:
                        AddStroke(vertices,Polygon(.42f,12,0),.055f); AddStroke(vertices,Polygon(.24f,10,0),.045f); AddDisc(vertices,Vector2.zero,.06f,8); return;
                    case MapElement.Glass:
                        AddStroke(vertices,new[] { new Vector2(0,.44f),new Vector2(.3f,0),new Vector2(0,-.44f),new Vector2(-.3f,0),new Vector2(0,.44f) },.05f);
                        AddLine(vertices,new Vector2(-.3f,0),new Vector2(.3f,0),.035f); AddLine(vertices,new Vector2(0,.44f),new Vector2(0,-.44f),.035f); return;
                    case MapElement.Hybrid:
                        AddStroke(vertices,Polygon(.26f,12,0,new Vector2(-.14f,0)),.05f); AddStroke(vertices,Polygon(.26f,12,0,new Vector2(.14f,0)),.05f); return;
                    case MapElement.Tech:
                        AddStroke(vertices,Polygon(.2f,4,.7854f),.05f);
                        foreach(var end in new[] { new Vector2(.4f,.3f),new Vector2(.4f,-.3f),new Vector2(-.42f,0) }) { AddLine(vertices,end*.45f,end,.04f); AddDisc(vertices,end,.06f,8); }
                        return;
                }
            }
            Vector2[] points = _element == MapElement.Water ? Droplet : _element == MapElement.Fire ? Flame : Leaf;
            if (_symbol == MapNodeSymbol.Star) points = Star;
            if (_symbol == MapNodeSymbol.Crown) points = Crown;
            Vector2 fanCenter = _symbol == MapNodeSymbol.Crown ? new Vector2(0f, -0.20f)
                : _symbol == MapNodeSymbol.Element && _element == MapElement.Fire ? new Vector2(0f, -0.10f) : Vector2.zero;
            AddFan(vertices, points, fanCenter);
        }

        public static Color ElementColor(MapElement element)
        {
            switch (element)
            {
                case MapElement.Water: return new Color(.36f,.81f,1f);
                case MapElement.Fire: return new Color(1f,.49f,.25f);
                case MapElement.Air: return new Color(.55f,.95f,.83f);
                case MapElement.Electric: return new Color(1f,.84f,.20f);
                case MapElement.Ice: return new Color(.70f,.91f,1f);
                case MapElement.Light: return new Color(1f,.95f,.65f);
                case MapElement.Dark: return new Color(.78f,.63f,.98f);
                case MapElement.Poison: return new Color(.76f,.94f,.36f);
                case MapElement.Psychic: return new Color(1f,.59f,.87f);
                case MapElement.Land: return new Color(.76f,.53f,.27f);
                case MapElement.Dragonic: return new Color(.24f,.67f,.49f);
                case MapElement.Mythic: return new Color(.92f,.69f,.78f);
                case MapElement.Metal: return new Color(.66f,.71f,.78f);
                case MapElement.Crystal: return new Color(.40f,.50f,.98f);
                case MapElement.Wood: return new Color(.64f,.36f,.24f);
                case MapElement.Glass: return new Color(.22f,.76f,.70f);
                case MapElement.Hybrid: return new Color(.90f,.28f,.42f);
                case MapElement.Tech: return new Color(.78f,.30f,1f);
                default: return new Color(.49f,.90f,.51f);
            }
        }

        private bool AddEventSymbol(VertexHelper vertices)
        {
            switch (_symbol)
            {
                case MapNodeSymbol.Story:
                    AddStroke(vertices, new[] { new Vector2(0,-.35f),new Vector2(-.4f,-.25f),new Vector2(-.4f,.4f),
                        new Vector2(0,.3f),new Vector2(.4f,.4f),new Vector2(.4f,-.25f),new Vector2(0,-.35f) },.065f);
                    AddLine(vertices,new Vector2(0,-.35f),new Vector2(0,.3f),.06f);return true;
                case MapNodeSymbol.Dialogue:
                    AddRectangle(vertices,-.43f,-.18f,.86f,.58f);
                    AddFan(vertices,new[]{new Vector2(-.3f,-.15f),new Vector2(-.3f,-.43f),new Vector2(.02f,-.15f)},new Vector2(-.2f,-.23f));return true;
                case MapNodeSymbol.Battle:
                    AddLine(vertices,new Vector2(-.35f,-.4f),new Vector2(.35f,.4f),.10f);
                    AddLine(vertices,new Vector2(.35f,-.4f),new Vector2(-.35f,.4f),.10f);
                    AddLine(vertices,new Vector2(-.4f,-.15f),new Vector2(-.15f,-.4f),.09f);
                    AddLine(vertices,new Vector2(.4f,-.15f),new Vector2(.15f,-.4f),.09f);return true;
                case MapNodeSymbol.Treasure:
                    AddRectangle(vertices,-.4f,-.4f,.8f,.46f);
                    AddStroke(vertices,new[]{new Vector2(-.4f,.12f),new Vector2(-.4f,.3f),new Vector2(-.25f,.43f),
                        new Vector2(.25f,.43f),new Vector2(.4f,.3f),new Vector2(.4f,.12f),new Vector2(-.4f,.12f)},.06f);
                    AddRectangle(vertices,-.065f,-.08f,.13f,.28f);return true;
                case MapNodeSymbol.Camp:
                    AddStroke(vertices,new[]{new Vector2(-.43f,-.38f),new Vector2(0,.4f),new Vector2(.43f,-.38f),
                        new Vector2(-.43f,-.38f)},.07f);
                    AddLine(vertices,new Vector2(0,.4f),new Vector2(0,-.38f),.06f);return true;
                case MapNodeSymbol.Portal:
                    AddStroke(vertices,new[]{new Vector2(-.35f,-.43f),new Vector2(-.35f,.18f),new Vector2(-.24f,.36f),
                        new Vector2(0,.44f),new Vector2(.24f,.36f),new Vector2(.35f,.18f),new Vector2(.35f,-.43f)},.07f);
                    AddLine(vertices,new Vector2(-.17f,-.08f),new Vector2(.15f,-.08f),.06f);
                    AddStroke(vertices,new[]{new Vector2(0,.08f),new Vector2(.16f,-.08f),new Vector2(0,-.24f)},.06f);return true;
                default:return false;
            }
        }

        private void AddFan(VertexHelper vertices, Vector2[] points, Vector2 fanCenter)
        {
            Rect rect = GetPixelAdjustedRect();
            Vector2 center = rect.center;
            int first = vertices.currentVertCount;
            vertices.AddVert(center + Vector2.Scale(fanCenter, rect.size), color, Vector2.zero);
            for (int i = 0; i < points.Length; i++)
                vertices.AddVert(center + Vector2.Scale(points[i], rect.size), color, Vector2.zero);
            for (int i = 0; i < points.Length; i++)
                vertices.AddTriangle(first, first + i + 1, first + (i + 1) % points.Length + 1);
        }

        private void AddWind(VertexHelper vertices)
        {
            AddStroke(vertices, new[] { new Vector2(-.43f,.22f), new Vector2(.17f,.22f), new Vector2(.28f,.28f),
                new Vector2(.30f,.37f), new Vector2(.24f,.43f), new Vector2(.14f,.43f) }, .065f);
            AddStroke(vertices, new[] { new Vector2(-.36f,0f), new Vector2(.35f,0f), new Vector2(.43f,.07f),
                new Vector2(.40f,.16f) }, .065f);
            AddStroke(vertices, new[] { new Vector2(-.43f,-.22f), new Vector2(.09f,-.22f), new Vector2(.22f,-.29f),
                new Vector2(.23f,-.38f), new Vector2(.14f,-.43f) }, .065f);
        }

        private void AddSnowflake(VertexHelper vertices)
        {
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI / 3f;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 side = new Vector2(-direction.y, direction.x);
                AddLine(vertices, Vector2.zero, direction * .45f, .055f);
                AddLine(vertices, direction * .27f, direction * .36f + side * .12f, .045f);
                AddLine(vertices, direction * .27f, direction * .36f - side * .12f, .045f);
            }
        }

        private void AddSun(VertexHelper vertices)
        {
            AddDisc(vertices, Vector2.zero, .20f, 20);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                AddLine(vertices, direction * .29f, direction * .45f, .055f);
            }
        }

        private void AddCrescent(VertexHelper vertices)
        {
            Vector2 Outer(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * .45f;
            Vector2 Inner(float angle) => new Vector2(.17f + Mathf.Cos(angle) * .36f, Mathf.Sin(angle) * .36f);
            for (int i = 0; i < 24; i++)
            {
                float a = (55f + 250f * i / 24f) * Mathf.PI / 180f;
                float b = (55f + 250f * (i + 1) / 24f) * Mathf.PI / 180f;
                AddQuad(vertices, Outer(a), Outer(b), Inner(b), Inner(a));
            }
        }

        private void AddEye(VertexHelper vertices)
        {
            AddStroke(vertices, new[] { new Vector2(-.46f,0f), new Vector2(-.26f,.23f), new Vector2(0f,.31f),
                new Vector2(.26f,.23f), new Vector2(.46f,0f), new Vector2(.26f,-.23f), new Vector2(0f,-.31f),
                new Vector2(-.26f,-.23f), new Vector2(-.46f,0f) }, .055f);
            AddDisc(vertices, Vector2.zero, .13f, 16);
        }

        private void AddFlask(VertexHelper vertices)
        {
            AddRectangle(vertices, -.1f, .14f, .2f, .24f);
            AddRectangle(vertices, -.17f, .35f, .34f, .11f);
            AddFan(vertices, new[] { new Vector2(-.11f,.16f), new Vector2(.11f,.16f), new Vector2(.37f,-.26f),
                new Vector2(.30f,-.46f), new Vector2(-.30f,-.46f), new Vector2(-.37f,-.26f) }, new Vector2(0f,-.1f));
        }

        // Closed regular outline (first point repeated) for the procedural element glyphs.
        private static Vector2[] Polygon(float radius, int sides, float phase, Vector2 center = default)
        {
            var points = new Vector2[sides + 1];
            for (int i = 0; i <= sides; i++) { float a = phase + i * Mathf.PI * 2f / sides; points[i] = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius; }
            return points;
        }

        private void AddDisc(VertexHelper vertices, Vector2 center, float radius, int segments)
        {
            var points = new Vector2[segments];
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                points[i] = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }
            AddFan(vertices, points, center);
        }

        private void AddStroke(VertexHelper vertices, Vector2[] points, float width)
        {
            for (int i = 1; i < points.Length; i++) AddLine(vertices, points[i - 1], points[i], width);
        }

        private void AddLine(VertexHelper vertices, Vector2 from, Vector2 to, float width)
        {
            Vector2 difference = to - from;
            Vector2 normal = new Vector2(-difference.y, difference.x) * (width * .5f / Mathf.Max(.001f, Vector2.Distance(from, to)));
            AddQuad(vertices, from - normal, from + normal, to + normal, to - normal);
        }

        private void AddQuad(VertexHelper vertices, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            Rect rect = GetPixelAdjustedRect();
            int first = vertices.currentVertCount;
            foreach (Vector2 point in new[] { a, b, c, d })
                vertices.AddVert(rect.center + Vector2.Scale(point, rect.size), color, Vector2.zero);
            vertices.AddTriangle(first, first + 1, first + 2);
            vertices.AddTriangle(first + 2, first + 3, first);
        }

        private void AddRectangle(VertexHelper vertices, float x, float y, float width, float height)
        {
            Rect rect = GetPixelAdjustedRect();
            Vector2 center = rect.center;
            int first = vertices.currentVertCount;
            vertices.AddVert(center + Vector2.Scale(new Vector2(x, y), rect.size), color, Vector2.zero);
            vertices.AddVert(center + Vector2.Scale(new Vector2(x, y + height), rect.size), color, Vector2.zero);
            vertices.AddVert(center + Vector2.Scale(new Vector2(x + width, y + height), rect.size), color, Vector2.zero);
            vertices.AddVert(center + Vector2.Scale(new Vector2(x + width, y), rect.size), color, Vector2.zero);
            vertices.AddTriangle(first, first + 1, first + 2);
            vertices.AddTriangle(first + 2, first + 3, first);
        }
    }
}
