using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Permanent grounded locations traced on the two portrait exploration paintings.</summary>
    public static class LanternFieldGeometry
    {
        public static void Configure(MapDefinition map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            bool forest = map.Element == MapElement.Grass;
            Dictionary<string, Vector2> positions = forest ? ForestPositions() : CoastPositions();
            foreach (MapNodeDefinition node in map.Nodes)
            {
                if (!positions.TryGetValue(node.Id, out Vector2 position))
                    throw new InvalidOperationException("Missing exploration landing: " + node.Id);
                node.FieldPosition = position;
            }
            Sprite art = map.ExplorationArt;
            map.FieldSize = new Vector2(3200f, art != null ? 3200f * art.rect.height / art.rect.width : 3200f * 16f / 9f);
            var traces = new Dictionary<string, Vector2[]>(StringComparer.Ordinal);
            if (forest) ForestTraces(traces); else CoastTraces(traces);
            var routes = new List<MapRouteDefinition>();
            var included = new HashSet<string>(StringComparer.Ordinal);
            foreach (MapNodeDefinition from in map.Nodes)
                foreach (string id in from.NeighborNodeIds)
                {
                    MapNodeDefinition to = map.Nodes.Single(node => node.Id == id);
                    string key = Key(from.Id, to.Id);
                    if (!included.Add(key)) continue;
                    bool forward = traces.TryGetValue(from.Id + "/" + to.Id, out Vector2[] via);
                    if (!forward && traces.TryGetValue(to.Id + "/" + from.Id, out via)) via = Enumerable.Reverse(via).ToArray();
                    if (via == null) throw new InvalidOperationException("Missing painted exploration path: " + key);
                    routes.Add(new MapRouteDefinition { FromNodeId = from.Id, ToNodeId = to.Id,
                        Waypoints = new[] { from.FieldPosition }.Concat(via).Concat(new[] { to.FieldPosition }).ToArray() });
                }
            map.FieldRoutes = routes.ToArray();
        }

        private static Dictionary<string, Vector2> ForestPositions() => new Dictionary<string, Vector2>
        {
            ["arrival"] = P(477,1478), ["keeper"] = P(460,1385), ["path-brook"] = P(477,1255),
            ["wild-meadow"] = P(477,1112), ["path-bridge"] = P(474,982), ["wild-canopy"] = P(474,885),
            ["lorekeeper"] = P(492,707), ["wild-ruins"] = P(475,521), ["path-rise"] = P(178,468),
            ["sentinel"] = P(201,350), ["shrine"] = P(222,270), ["guardian"] = P(183,190),
            ["traveler"] = P(750,1100), ["crossroads"] = P(758,1023), ["treasure-hollow"] = P(742,888),
            ["sparring"] = P(270,956), ["villager"] = P(721,617), ["rival"] = P(445,333),
            ["heart-tree"] = P(499,190), ["root-warden"] = P(329,301), ["hidden-root"] = P(158,130),
            ["world-passage"] = P(852,227)
        };

        private static Dictionary<string, Vector2> CoastPositions() => new Dictionary<string, Vector2>
        {
            ["arrival"] = P(478,1298), ["keeper"] = P(478,1257), ["path-brook"] = P(475,1137),
            ["wild-meadow"] = P(475,1068), ["path-bridge"] = P(478,982), ["wild-canopy"] = P(480,737),
            ["lorekeeper"] = P(477,574), ["wild-ruins"] = P(748,531), ["path-rise"] = P(779,438),
            ["sentinel"] = P(740,350), ["shrine"] = P(828,239), ["guardian"] = P(831,168),
            ["traveler"] = P(320,1212), ["crossroads"] = P(248,978), ["treasure-cove"] = P(111,899),
            ["sparring"] = P(715,992), ["villager"] = P(853,537), ["rival"] = P(538,367),
            ["beacon"] = P(696,1248), ["echo-pearl"] = P(855,1030), ["beacon-vault"] = P(797,1292),
            ["world-passage"] = P(115,170)
        };

        private static void ForestTraces(Dictionary<string, Vector2[]> paths)
        {
            T(paths,"arrival","keeper", 472,1444, 463,1413);
            T(paths,"keeper","path-brook", 477,1345, 475,1301);
            T(paths,"path-brook","wild-meadow", 474,1209, 476,1154);
            T(paths,"wild-meadow","path-bridge", 465,1073, 475,1024);
            T(paths,"path-bridge","wild-canopy", 476,948, 472,921);
            T(paths,"wild-canopy","lorekeeper", 475,837, 458,780, 450,738);
            T(paths,"lorekeeper","wild-ruins", 493,655, 477,601, 465,560);
            T(paths,"wild-ruins","path-rise", 430,536, 359,541, 279,543, 236,536, 207,518, 191,490);
            T(paths,"path-rise","sentinel", 157,438, 156,409, 171,382);
            T(paths,"sentinel","shrine", 199,326, 214,306);
            T(paths,"shrine","guardian", 221,250, 206,227, 194,205);
            T(paths,"keeper","traveler", 477,1345, 475,1255, 477,1112, 580,1107, 636,1075, 722,1060);
            T(paths,"traveler","crossroads", 793,1088, 802,1059, 779,1032);
            T(paths,"crossroads","path-brook", 720,1062, 630,1081, 580,1107, 477,1112, 474,1209);
            T(paths,"crossroads","treasure-hollow", 765,1000, 757,964, 740,936);
            T(paths,"wild-meadow","sparring", 465,1073, 475,1015, 474,957, 394,957, 350,956);
            T(paths,"sparring","path-bridge", 350,956, 394,957, 450,954);
            T(paths,"lorekeeper","villager", 548,674, 614,656, 681,636);
            T(paths,"villager","wild-ruins", 724,587, 700,557, 664,539, 595,539, 529,533);
            T(paths,"sentinel","rival", 225,298, 273,283, 329,301, 380,327);
            T(paths,"rival","shrine", 380,327, 329,301, 273,283);
            T(paths,"wild-ruins","heart-tree", 475,462, 469,405, 481,354, 484,308, 477,265, 480,222);
            T(paths,"heart-tree","root-warden", 480,222, 477,265, 481,312, 445,333, 380,327);
            T(paths,"root-warden","hidden-root", 273,283, 222,270, 206,227, 183,190, 166,157);
            T(paths,"guardian","world-passage", 206,227, 222,270, 273,283, 329,301, 380,327, 445,333,
                481,354, 552,344, 611,332, 662,350, 710,377, 755,357, 780,319, 809,282, 832,248);
        }

        private static void CoastTraces(Dictionary<string, Vector2[]> paths)
        {
            T(paths,"arrival","keeper", 478,1285, 478,1270);
            T(paths,"keeper","path-brook", 478,1225, 472,1182);
            T(paths,"path-brook","wild-meadow", 477,1107, 476,1085);
            T(paths,"wild-meadow","path-bridge", 471,1033, 467,1005);
            T(paths,"path-bridge","wild-canopy", 468,936, 490,887, 524,853, 505,816, 478,789, 475,762);
            T(paths,"wild-canopy","lorekeeper", 475,696, 466,655, 477,610);
            T(paths,"lorekeeper","wild-ruins", 521,543, 585,536, 632,536, 690,533);
            T(paths,"wild-ruins","path-rise", 813,498, 798,473);
            T(paths,"path-rise","sentinel", 759,405, 747,376);
            T(paths,"sentinel","shrine", 768,317, 810,282, 840,257);
            T(paths,"shrine","guardian", 845,215, 834,192);
            T(paths,"keeper","traveler", 430,1257, 417,1240, 417,1200, 407,1182, 363,1177, 317,1181, 320,1196);
            T(paths,"traveler","crossroads", 320,1180, 350,1140, 353,1100, 339,1055, 300,1015);
            T(paths,"crossroads","path-brook", 303,990, 359,1009, 412,1026, 475,1068, 477,1107);
            T(paths,"crossroads","treasure-cove", 190,965, 148,942, 128,920);
            T(paths,"wild-meadow","sparring", 526,1044, 596,1042, 652,1017);
            T(paths,"sparring","path-bridge", 652,1017, 596,1042, 526,1044, 477,1031);
            T(paths,"lorekeeper","villager", 521,543, 585,536, 632,536, 690,533, 748,531, 813,498, 854,513);
            T(paths,"villager","wild-ruins", 824,549, 790,538);
            T(paths,"sentinel","rival", 691,349, 647,356, 601,364, 562,365);
            T(paths,"rival","shrine", 562,365, 601,364, 647,356, 691,349, 740,350, 768,317, 810,282, 840,257);
            T(paths,"keeper","beacon", 548,1249, 602,1243, 650,1234);
            T(paths,"beacon","echo-pearl", 650,1234, 609,1198, 575,1144, 543,1103, 526,1044, 596,1042,
                652,1017, 715,992, 765,970, 825,972, 880,990, 880,1010);
            T(paths,"echo-pearl","wild-ruins", 880,1010, 889,960, 915,930, 916,876, 899,821,
                851,766, 818,700, 831,614, 853,537, 824,549, 790,538);
            T(paths,"beacon","beacon-vault", 736,1253, 774,1273);
            T(paths,"crossroads","world-passage", 198,953, 148,942, 121,890, 146,835, 171,777, 195,735, 185,687,
                118,656, 80,607, 91,555, 142,514, 210,487, 214,450, 164,406, 121,362, 106,310,
                106,266, 75,238, 67,207, 88,187);
        }

        private static Vector2 P(float x, float y) => new Vector2(x / 941f, 1f - y / 1672f);
        private static string Key(string a, string b) => string.CompareOrdinal(a,b) < 0 ? a + "/" + b : b + "/" + a;
        private static void T(Dictionary<string, Vector2[]> traces, string from, string to, params int[] coordinates)
        {
            var points = new Vector2[coordinates.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = P(coordinates[i * 2], coordinates[i * 2 + 1]);
            traces.Add(from + "/" + to, points);
        }
    }
}
