using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public enum MapNodeSymbol { Element, Lock, Star, Crown }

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
            if (_symbol == MapNodeSymbol.Lock)
            {
                AddRectangle(vertices, -0.34f, -0.45f, 0.68f, 0.54f);
                AddRectangle(vertices, -0.28f, 0.02f, 0.16f, 0.35f);
                AddRectangle(vertices, 0.12f, 0.02f, 0.16f, 0.35f);
                AddRectangle(vertices, -0.20f, 0.30f, 0.40f, 0.16f);
                return;
            }
            Vector2[] points = _element == MapElement.Water ? Droplet : _element == MapElement.Fire ? Flame : Leaf;
            if (_symbol == MapNodeSymbol.Star) points = Star;
            if (_symbol == MapNodeSymbol.Crown) points = Crown;
            Rect rect = GetPixelAdjustedRect();
            Vector2 center = rect.center;
            Vector2 fanCenter = _symbol == MapNodeSymbol.Crown ? new Vector2(0f, -0.20f)
                : _symbol == MapNodeSymbol.Element && _element == MapElement.Fire ? new Vector2(0f, -0.10f) : Vector2.zero;
            vertices.AddVert(center + Vector2.Scale(fanCenter, rect.size), color, Vector2.zero);
            for (int i = 0; i < points.Length; i++)
                vertices.AddVert(center + Vector2.Scale(points[i], rect.size), color, Vector2.zero);
            for (int i = 0; i < points.Length; i++)
                vertices.AddTriangle(0, i + 1, (i + 1) % points.Length + 1);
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
