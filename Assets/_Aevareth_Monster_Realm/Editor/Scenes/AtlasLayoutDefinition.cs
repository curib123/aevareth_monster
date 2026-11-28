using System;
using UnityEngine;

namespace Aevareth.Editor
{
    public sealed class AtlasLayoutDefinition : ScriptableObject
    {
        [Serializable] public struct Island
        {
            public string WorldId;
            public Vector2 Center;
            [Min(200)] public float VisibleWidth;
        }

        [Serializable] public struct Region
        {
            public string Name;
            public Vector2 LabelPosition;
            public Color MistColor;
            [Min(1)] public int FirstChapter;
        }

        [Min(1200)] public float Width = 2200;
        [Min(200)] public float TopMargin = 420;
        [Min(0)] public float Clearance = 30;
        [Min(2)] public float RouteWidth = 9;
        public Color RouteColor = new Color(.20f, .37f, .40f, .63f);
        public Color LockedIslandTint = new Color(.61f, .65f, .73f, 1);
        public Island[] Islands = Array.Empty<Island>();
        public Region[] Regions = Array.Empty<Region>();

        internal static AtlasLayoutDefinition WindingRoute(string[] order)
        {
            var centers = new[]
            {
                new Vector2(700,500), new Vector2(1570,710), new Vector2(1010,1135), new Vector2(410,1345), new Vector2(1110,1595),
                new Vector2(1795,1795), new Vector2(1225,2185), new Vector2(560,2330), new Vector2(1095,2680), new Vector2(1750,2825),
                new Vector2(1325,3300), new Vector2(630,3435), new Vector2(410,3895), new Vector2(1135,4050), new Vector2(1775,4280),
                new Vector2(1190,4675), new Vector2(555,4850), new Vector2(890,5335), new Vector2(1660,5450), new Vector2(1345,5925),
                new Vector2(575,6085), new Vector2(850,6530), new Vector2(1600,6740), new Vector2(1255,7208), new Vector2(615,7460),
            };
            var widths = new[] { 550, 488, 460, 470, 455, 500, 475, 490, 455, 492, 464, 490, 445, 510, 482, 500, 508, 480, 458, 510, 490, 456, 486, 490, 585 };
            var layout = CreateInstance<AtlasLayoutDefinition>();
            layout.Islands = new Island[centers.Length];
            for (int i = 0; i < centers.Length; i++)
                layout.Islands[i] = new Island { WorldId = order[i], Center = centers[i], VisibleWidth = widths[i] };
            layout.Regions = new[]
            {
                new Region { Name = "The First Lands", FirstChapter = 1, LabelPosition = new Vector2(1345,332), MistColor = new Color(.61f,.87f,.69f,.27f) },
                new Region { Name = "The Wild Frontier", FirstChapter = 6, LabelPosition = new Vector2(612,1910), MistColor = new Color(.51f,.82f,.85f,.27f) },
                new Region { Name = "The Shard Reaches", FirstChapter = 11, LabelPosition = new Vector2(1810,3540), MistColor = new Color(.64f,.77f,1f,.27f) },
                new Region { Name = "The Astral Marches", FirstChapter = 16, LabelPosition = new Vector2(1768,4900), MistColor = new Color(.83f,.67f,.94f,.29f) },
                new Region { Name = "The Convergence", FirstChapter = 21, LabelPosition = new Vector2(1780,6250), MistColor = new Color(1f,.81f,.53f,.29f) },
            };
            return layout;
        }
    }
}
