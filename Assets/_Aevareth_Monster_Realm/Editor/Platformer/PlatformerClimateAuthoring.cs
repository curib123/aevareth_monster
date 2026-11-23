using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    /// <summary>
    /// Authors one climate prefab per element from the shared shape atlas and places it under each existing
    /// platformer course camera. Additive: existing ambient particles, maps and artwork are not touched.
    /// </summary>
    public static class PlatformerClimateAuthoring
    {
        public const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string PrefabFolder = Root + "Prefabs/Climate";
        public const string MaterialPath = Root + "Art/VFX/verdant-atmosphere.mat";
        public const string RootName = "Climate";
        public const int SortingOrder = 3;
        // Emission area in camera-local units for the 5.5 ortho, portrait lens (with margin).
        private const float Width = 8f, Height = 12.5f;

        public enum Edge { Area, Top, Bottom, Left }

        public sealed class Layer
        {
            public string Name; public int Frame; public Edge Edge; public float Rate;
            public Vector2 Life, Size, Vx, Vy; public Color A, B;
            public float Grow = 1f, Spin, Sway, Stretch; public bool Pulse;
            // Large soft layers (clouds, haze, flashes, rays) stay translucent; small particles get more presence.
            public bool Broad => Size.y >= .45f;
            public float Count => Rate * (Broad ? 1.8f : 2.4f);
            public float SizeScale => Broad ? 1.2f : 2.6f;
            public float AlphaScale => Broad ? 3.6f : 2.4f;
            public int MaxParticles => Mathf.CeilToInt(Count * Life.y * 1.15f) + 1;
        }

        public sealed class Variant { public string Name; public float Weight; public Layer[] Layers; }

        /// <summary>Scene name to element profile. Verdant keeps its own always-on leaves and fireflies in addition.</summary>
        public static readonly (string Scene, string Element)[] Worlds =
        {
            ("Verdant Reach", "Land"), ("Zephyr Heights", "Air"), ("Stormforge Reach", "Electric"),
            ("Emberfall Peaks", "Fire"), ("Frostveil Expanse", "Ice"), ("Tideglass Coast", "Water"),
            ("Umbral Hollow", "Dark"), ("Dawnspire Sanctuary", "Light"), ("Venomfen Marsh", "Poison"),
            ("Astral Reverie", "Psychic"),
            ("Terra Crown Badlands", "Terra"), ("Dragonspire Aerie", "Dragonic"), ("Mythveil Gardens", "Mythic"),
            ("Steelcrest Citadel", "Metal"), ("Sapphire Spires", "Crystal"), ("Cedarheart Grove", "Wood"), ("Clearpane Terraces", "Glass"),
            ("Neonvault Sanctum", "Tech"), ("Twinfold Confluence", "Hybrid"), ("Emberfrost Rift", "Hybrid"), ("Stormroot Wilds", "Hybrid"), ("Prismtide Lagoon", "Hybrid"),
        };

        // Atlas frames (row-major from the top-left of elemental-shapes.png).
        private const int Dots = 0, Diamond = 1, Soft = 2, Disc = 3, Ring = 6, Curl = 8, Leaf = 9, Star = 10, Teardrop = 13, Cloud = 14;

        public static readonly Dictionary<string, Variant[]> Profiles = new Dictionary<string, Variant[]>
        {
            ["Land"] = new[]
            {
                V("Pollen Drift", 5, L("Pollen", Soft, Edge.Area, 3f, (5f, 7f), (.05f, .09f), (-.1f, .1f), (.04f, .16f), C(0xf2e58a, .55f), C(0xfff3b8, .7f), sway: .25f),
                    L("Sun Dust", Cloud, Edge.Area, .22f, (8f, 10f), (.9f, 1.4f), (.05f, .15f), (0f, .06f), C(0xfff0b0, .07f), C(0xf3e49a, .1f))),
                V("Falling Leaves", 3, L("Leaves", Leaf, Edge.Top, 1.3f, (7f, 9f), (.16f, .26f), (-.55f, -.15f), (-.62f, -.38f), C(0xc9853a, .6f), C(0x9cb145, .6f), spin: 55f, sway: .3f),
                    L("Pollen", Soft, Edge.Area, 1.2f, (5f, 7f), (.05f, .08f), (-.1f, .1f), (.04f, .12f), C(0xf2e58a, .5f), C(0xfff3b8, .6f))),
                V("Fireflies", 2, L("Fireflies", Soft, Edge.Area, 1.5f, (5f, 7f), (.09f, .15f), (-.12f, .12f), (-.04f, .12f), C(0xdcff7a, .6f), C(0xffe98a, .7f), sway: .35f),
                    L("Glow", Cloud, Edge.Area, .2f, (8f, 10f), (.8f, 1.2f), (0f, .06f), (0f, .05f), C(0xd9ff8a, .05f), C(0xffe98a, .07f))),
            },
            ["Air"] = new[]
            {
                V("Drifting Clouds", 5, L("Clouds", Cloud, Edge.Left, .22f, (13f, 16f), (1.5f, 2.4f), (.5f, .8f), (-.03f, .03f), C(0xffffff, .09f), C(0xdff1ff, .13f)),
                    L("Motes", Soft, Edge.Area, 1.6f, (5f, 7f), (.04f, .08f), (.1f, .4f), (-.05f, .1f), C(0xffffff, .4f), C(0xd6efff, .5f))),
                V("Wind Streaks", 3, L("Streaks", Soft, Edge.Left, 2.2f, (1.3f, 1.7f), (.045f, .07f), (6f, 8f), (-.4f, .1f), C(0xffffff, .28f), C(0xdff4ff, .36f), stretch: 4.5f),
                    L("Clouds", Cloud, Edge.Left, .12f, (13f, 15f), (1.6f, 2.2f), (.7f, 1f), (0f, .03f), C(0xffffff, .07f), C(0xe6f4ff, .1f))),
                V("Feathers", 2, L("Feathers", Leaf, Edge.Top, .9f, (7f, 9f), (.13f, .2f), (.4f, 1f), (-.4f, -.15f), C(0xffffff, .65f), C(0xe3f2ff, .6f), spin: 40f, sway: .35f),
                    L("Streaks", Soft, Edge.Left, .8f, (1.3f, 1.7f), (.04f, .06f), (5.5f, 7f), (-.3f, .1f), C(0xffffff, .22f), C(0xdff4ff, .28f), stretch: 4f)),
            },
            ["Electric"] = new[]
            {
                V("Charged Motes", 5, L("Motes", Soft, Edge.Area, 3f, (3f, 5f), (.05f, .09f), (-.2f, .2f), (-.2f, .2f), C(0x9ee8ff, .6f), C(0xfff08a, .7f), sway: .3f),
                    L("Haze", Cloud, Edge.Area, .2f, (8f, 10f), (1f, 1.6f), (0f, .05f), (0f, .05f), C(0x9ed8ff, .05f), C(0xfff08a, .06f))),
                V("Tiny Sparks", 3, L("Sparks", Star, Edge.Area, 2.4f, (.7f, 1.2f), (.08f, .15f), (-.35f, .35f), (-.35f, .35f), C(0xfff08a, .75f), C(0x9ee8ff, .8f), pulse: true),
                    L("Motes", Soft, Edge.Area, 1.2f, (3f, 5f), (.05f, .08f), (-.15f, .15f), (-.15f, .15f), C(0x9ee8ff, .5f), C(0xfff08a, .55f))),
                V("Distant Flashes", 1.2f, L("Flash", Soft, Edge.Area, .11f, (1.4f, 1.8f), (7f, 10f), (0f, 0f), (0f, 0f), C(0xbfe6ff, .1f), C(0xfff5b8, .13f), pulse: true),
                    L("Motes", Soft, Edge.Area, 1.4f, (3f, 5f), (.05f, .08f), (-.15f, .15f), (-.15f, .15f), C(0x9ee8ff, .5f), C(0xfff08a, .55f))),
            },
            ["Fire"] = new[]
            {
                V("Embers", 5, L("Embers", Soft, Edge.Bottom, 3f, (3f, 5f), (.05f, .1f), (-.2f, .25f), (.5f, 1.1f), C(0xff8a2a, .75f), C(0xffc04a, .8f), sway: .3f),
                    L("Haze", Cloud, Edge.Bottom, .2f, (8f, 10f), (1.1f, 1.7f), (0f, .05f), (.1f, .25f), C(0xff8a3a, .05f), C(0xffb25a, .07f))),
                V("Ash", 3, L("Ash", Cloud, Edge.Top, 2.3f, (6f, 8f), (.07f, .13f), (-.2f, .2f), (-.35f, -.12f), C(0xb0aaa6, .4f), C(0x7d7773, .45f), spin: 30f, sway: .25f),
                    L("Embers", Soft, Edge.Bottom, 1f, (3f, 5f), (.05f, .08f), (-.15f, .2f), (.5f, 1f), C(0xff8a2a, .65f), C(0xffc04a, .7f))),
                V("Warm Cinders", 2, L("Cinders", Disc, Edge.Bottom, 1.8f, (4f, 6f), (.04f, .08f), (-.25f, .3f), (.25f, .6f), C(0xff6a2a, .7f), C(0xffa03a, .75f), sway: .35f),
                    L("Haze", Cloud, Edge.Area, .22f, (8f, 10f), (1.1f, 1.7f), (0f, .05f), (0f, .06f), C(0xff9a4a, .05f), C(0xffc07a, .07f))),
            },
            ["Ice"] = new[]
            {
                V("Snowfall", 5, L("Snow", Soft, Edge.Top, 3f, (6f, 8f), (.06f, .12f), (-.2f, .1f), (-.6f, -.35f), C(0xffffff, .75f), C(0xe3f4ff, .8f), sway: .3f),
                    L("Mist", Cloud, Edge.Area, .2f, (8f, 10f), (1f, 1.5f), (.03f, .1f), (0f, .04f), C(0xe3f4ff, .07f), C(0xffffff, .09f))),
                V("Frost Crystals", 2.5f, L("Crystals", Diamond, Edge.Top, 1.4f, (5f, 7f), (.07f, .12f), (-.12f, .12f), (-.35f, -.18f), C(0xc8efff, .7f), C(0xe8f8ff, .75f), spin: 35f, sway: .15f),
                    L("Glints", Star, Edge.Area, .8f, (1.5f, 2.2f), (.08f, .15f), (-.04f, .04f), (-.04f, .04f), C(0xffffff, .65f), C(0xc8efff, .7f), pulse: true)),
                V("Light Flurries", 3, L("Flurry", Soft, Edge.Top, 3.5f, (4f, 6f), (.05f, .09f), (-.9f, -.5f), (-.5f, -.28f), C(0xffffff, .65f), C(0xe3f4ff, .7f), sway: .2f),
                    L("Mist", Cloud, Edge.Left, .15f, (9f, 11f), (1f, 1.5f), (.2f, .4f), (0f, .03f), C(0xe3f4ff, .06f), C(0xffffff, .08f))),
            },
            ["Water"] = new[]
            {
                V("Light Rain", 4, L("Rain", Soft, Edge.Top, 7f, (1.2f, 1.5f), (.04f, .06f), (-.9f, -.5f), (-10.5f, -8.5f), C(0xcfeaff, .34f), C(0xa8d4f2, .4f), stretch: 3f),
                    L("Mist", Cloud, Edge.Area, .2f, (8f, 10f), (1f, 1.6f), (.03f, .1f), (0f, .04f), C(0xcfeaff, .06f), C(0xe6f6ff, .08f))),
                V("Mist", 4, L("Mist", Cloud, Edge.Area, .3f, (9f, 12f), (1.1f, 1.8f), (.04f, .14f), (-.02f, .05f), C(0xd8f0ff, .09f), C(0xeefaff, .12f)),
                    L("Droplets", Soft, Edge.Area, 1.4f, (4f, 6f), (.04f, .07f), (-.08f, .08f), (-.05f, .08f), C(0xe6f6ff, .4f), C(0xcfeaff, .45f), sway: .2f)),
                V("Droplets", 2, L("Droplets", Teardrop, Edge.Top, 1.6f, (4f, 6f), (.08f, .14f), (-.1f, .1f), (-.55f, -.3f), C(0xbfe6ff, .6f), C(0xe6f6ff, .65f), sway: .1f),
                    L("Mist", Cloud, Edge.Area, .18f, (9f, 11f), (1f, 1.6f), (.03f, .1f), (0f, .04f), C(0xcfeaff, .06f), C(0xe6f6ff, .08f))),
            },
            ["Dark"] = new[]
            {
                V("Shadow Wisps", 4, L("Wisps", Curl, Edge.Area, 1f, (5f, 7f), (.3f, .5f), (-.12f, .12f), (.06f, .2f), C(0x4a2a6a, .35f), C(0x6a4a8a, .4f), spin: 20f, sway: .35f),
                    L("Motes", Soft, Edge.Area, 1.4f, (5f, 7f), (.05f, .09f), (-.08f, .08f), (-.05f, .1f), C(0x8a64b8, .45f), C(0x6a4a9a, .5f))),
                V("Dark Motes", 3, L("Motes", Soft, Edge.Area, 2.6f, (5f, 7f), (.05f, .1f), (-.1f, .1f), (-.08f, .1f), C(0x8a64b8, .5f), C(0x5a3a8a, .55f), sway: .3f),
                    L("Fog", Cloud, Edge.Area, .2f, (9f, 11f), (1.2f, 1.8f), (.03f, .1f), (0f, .03f), C(0x3a2a5a, .09f), C(0x4a3a6a, .12f))),
                V("Thin Fog", 3, L("Fog", Cloud, Edge.Left, .3f, (10f, 13f), (1.3f,2f), (.2f, .45f), (0f, .03f), C(0x3a2a5a, .1f), C(0x5a4a7a, .13f)),
                    L("Wisps", Curl, Edge.Area, .6f, (5f, 7f), (.3f, .45f), (-.1f, .1f), (.05f, .15f), C(0x4a2a6a, .3f), C(0x6a4a8a, .35f), spin: 18f)),
            },
            ["Light"] = new[]
            {
                V("Golden Motes", 5, L("Motes", Soft, Edge.Area, 3f, (4f, 6f), (.06f, .12f), (-.1f, .1f), (.05f, .22f), C(0xffd66a, .65f), C(0xfff0b0, .75f), sway: .25f),
                    L("Shimmer", Cloud, Edge.Area, .2f, (8f, 10f), (1f, 1.6f), (0f, .05f), (0f, .05f), C(0xffe49a, .06f), C(0xfff4c8, .08f))),
                V("Soft Rays", 2, L("Rays", Soft, Edge.Top, .35f, (7f, 9f), (.45f, .8f), (.35f, .55f), (-.55f, -.35f), C(0xffe49a, .08f), C(0xfff4c8, .11f), stretch: 14f),
                    L("Motes", Soft, Edge.Area, 1.4f, (4f, 6f), (.06f, .1f), (-.08f, .08f), (.05f, .18f), C(0xffd66a, .55f), C(0xfff0b0, .6f))),
                V("Shimmer", 3, L("Glints", Star, Edge.Area, 2f, (1.5f, 2.5f), (.08f, .16f), (-.05f, .05f), (-.05f, .08f), C(0xffe49a, .7f), C(0xffffff, .8f), pulse: true),
                    L("Motes", Soft, Edge.Area, 1.2f, (4f, 6f), (.05f, .09f), (-.08f, .08f), (.05f, .15f), C(0xffd66a, .5f), C(0xfff0b0, .55f))),
            },
            ["Poison"] = new[]
            {
                V("Spores", 4, L("Spores", Soft, Edge.Area, 3f, (5f, 7f), (.05f, .1f), (-.12f, .12f), (.04f, .2f), C(0xb6e84a, .6f), C(0xd6ff6a, .65f), sway: .3f),
                    L("Haze", Cloud, Edge.Area, .2f, (8f, 10f), (1f, 1.6f), (0f, .05f), (0f, .05f), C(0x9ad84a, .06f), C(0xc6f26a, .08f))),
                V("Toxic Mist", 3, L("Mist", Cloud, Edge.Area, .3f, (9f, 12f), (1.1f, 1.8f), (.04f, .14f), (0f, .05f), C(0x8ad04a, .1f), C(0xb0e85a, .13f)),
                    L("Spores", Soft, Edge.Area, 1.2f, (5f, 7f), (.05f, .08f), (-.1f, .1f), (.04f, .14f), C(0xb6e84a, .5f), C(0xd6ff6a, .55f))),
                V("Green Bubbles", 3, L("Bubbles", Ring, Edge.Bottom, 1.3f, (4f, 6f), (.1f, .2f), (-.12f, .12f), (.45f, 1f), C(0x9ee84a, .5f), C(0xd6ff7a, .55f), sway: .25f),
                    L("Mist", Cloud, Edge.Bottom, .18f, (9f, 11f), (1f, 1.6f), (.02f, .08f), (.03f, .1f), C(0x8ad04a, .07f), C(0xb0e85a, .09f))),
            },
            ["Terra"] = new[]
            {
                V("Mineral Dust", 5, L("Dust", Soft, Edge.Area, 1.2f, (4f, 6f), (.04f, .07f), (.06f, .18f), (-.03f, .06f), C(0xe8bd7a, .3f), C(0xf5d69e, .4f))),
                V("Shale Haze", 2, L("Haze", Cloud, Edge.Left, .12f, (8f, 10f), (.8f, 1.1f), (.1f, .2f), (0f, .02f), C(0xc99463, .04f), C(0xf1d6a5, .06f))),
            },
            ["Dragonic"] = new[]
            {
                V("Aerie Mist", 5, L("Mist", Cloud, Edge.Left, .16f, (8f, 10f), (.8f, 1.2f), (.12f, .25f), (0f, .03f), C(0xb5dfcc, .05f), C(0xe5eee2, .07f))),
                V("Bronze Motes", 2, L("Motes", Soft, Edge.Bottom, 1f, (4f, 6f), (.04f, .07f), (-.08f, .1f), (.08f, .2f), C(0xdba969, .3f), C(0xf2d59b, .4f))),
            },
            ["Mythic"] = new[]
            {
                V("Pearl Drift", 5, L("Pearls", Soft, Edge.Area, 1.2f, (4f, 6f), (.04f, .08f), (-.07f, .08f), (.03f, .12f), C(0xf8d4d8, .35f), C(0xbcebe0, .4f))),
                V("Opal Petals", 2, L("Petals", Leaf, Edge.Top, .7f, (5f, 7f), (.08f, .12f), (.06f, .15f), (-.18f, -.1f), C(0xf2d6dc, .35f), C(0xd4eee8, .4f), spin: 18f)),
            },
            ["Metal"] = new[]
            {
                V("Steel Glints", 5, L("Glints", Star, Edge.Area, .9f, (1.5f, 2.2f), (.06f, .1f), (-.03f, .03f), (-.03f, .03f), C(0xdfe6ee, .5f), C(0xffffff, .6f), pulse: true)),
                V("Citadel Haze", 2, L("Haze", Cloud, Edge.Left, .12f, (8f, 10f), (.8f, 1.1f), (.1f, .2f), (0f, .02f), C(0xaab4c2, .04f), C(0xd8dee6, .06f))),
            },
            ["Crystal"] = new[]
            {
                V("Prism Sparkles", 5, L("Sparkles", Diamond, Edge.Area, 1.1f, (2f, 3f), (.05f, .09f), (-.04f, .04f), (-.02f, .05f), C(0x8fa4ff, .45f), C(0xe6f0ff, .6f), pulse: true)),
                V("Quartz Motes", 2, L("Motes", Soft, Edge.Bottom, .9f, (4f, 6f), (.04f, .07f), (-.05f, .05f), (.06f, .16f), C(0xb9c6ff, .3f), C(0xffffff, .35f))),
            },
            ["Wood"] = new[]
            {
                V("Drifting Sawdust", 5, L("Dust", Soft, Edge.Area, 1.1f, (4f, 6f), (.04f, .07f), (-.06f, .08f), (-.04f, .04f), C(0xd9a46a, .3f), C(0xf0cf98, .4f))),
                V("Amber Leaves", 2, L("Leaves", Leaf, Edge.Top, .7f, (6f, 8f), (.12f, .2f), (-.3f, -.1f), (-.45f, -.3f), C(0xb8642e, .5f), C(0xd99a4a, .5f), spin: 45f, sway: .25f)),
            },
            ["Glass"] = new[]
            {
                V("Glass Glimmers", 5, L("Glimmers", Disc, Edge.Area, .8f, (2f, 3f), (.05f, .08f), (-.02f, .02f), (0f, .04f), C(0x9ff0e4, .4f), C(0xffffff, .5f), pulse: true)),
                V("Sea Mist", 2, L("Mist", Cloud, Edge.Bottom, .15f, (9f, 11f), (1f, 1.5f), (.02f, .08f), (.02f, .06f), C(0x9ee6da, .05f), C(0xe6fbf7, .07f))),
            },
            ["Hybrid"] = new[]
            {
                V("Twin Motes", 5, L("Warm", Soft, Edge.Left, 1f, (5f, 7f), (.04f, .07f), (.08f, .18f), (-.02f, .04f), C(0xffb36b, .35f), C(0xffd79a, .4f)),
                    L("Cool", Soft, Edge.Area, 1f, (5f, 7f), (.04f, .07f), (-.18f, -.08f), (-.02f, .04f), C(0x7fb6ff, .35f), C(0xbfe0ff, .4f))),
                V("Seam Glints", 2, L("Glints", Star, Edge.Area, .6f, (1.5f, 2.2f), (.06f, .1f), (0f, 0f), (0f, .03f), C(0xffd27a, .5f), C(0xff7a95, .5f), pulse: true)),
            },
            ["Tech"] = new[]
            {
                V("Signal Nodes", 5, L("Nodes", Dots, Edge.Area, 1f, (2f, 3f), (.04f, .07f), (0f, 0f), (.02f, .06f), C(0xb77bff, .45f), C(0xe3c8ff, .55f), pulse: true)),
                V("Circuit Haze", 2, L("Haze", Cloud, Edge.Left, .12f, (8f, 10f), (.8f, 1.1f), (.1f, .2f), (0f, .02f), C(0x7a4fb8, .05f), C(0xc8a8ff, .06f))),
            },
            ["Psychic"] = new[]
            {
                V("Violet Motes", 4, L("Motes", Soft, Edge.Area, 3f, (4f, 6f), (.05f, .1f), (-.15f, .15f), (-.1f, .2f), C(0xc08aff, .65f), C(0xff9ae8, .7f), sway: .3f),
                    L("Haze", Cloud, Edge.Area, .2f, (8f, 10f), (1f, 1.6f), (0f, .05f), (0f, .05f), C(0xb08aff, .05f), C(0xff9ae8, .06f))),
                V("Energy Ripples", 3, L("Ripples", Ring, Edge.Area, .5f, (2.5f, 3.5f), (.3f, .5f), (0f, 0f), (0f, 0f), C(0xc08aff, .3f), C(0xff9ae8, .35f), grow: 5f),
                    L("Motes", Soft, Edge.Area, 1.4f, (4f, 6f), (.05f, .08f), (-.1f, .1f), (-.08f, .12f), C(0xc08aff, .55f), C(0xff9ae8, .6f))),
                V("Ethereal Wisps", 3, L("Wisps", Curl, Edge.Area, .8f, (5f, 7f), (.3f, .5f), (-.12f, .12f), (.05f, .2f), C(0xb08aff, .2f), C(0xff9ae8, .25f), spin: 20f, sway: .35f),
                    L("Glints", Star, Edge.Area, .8f, (1.5f, 2.2f), (.08f, .14f), (-.04f, .04f), (-.04f, .04f), C(0xe0b8ff, .65f), C(0xffffff, .7f), pulse: true)),
            },
        };

        private static Color Lift(Color color, float scale) { color.a = Mathf.Min(.95f, color.a * scale); return color; }
        private static Variant V(string name, float weight, params Layer[] layers) => new Variant { Name = name, Weight = weight, Layers = layers };
        private static Color C(int rgb, float alpha) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, alpha);

        private static Layer L(string name, int frame, Edge edge, float rate, (float, float) life, (float, float) size, (float, float) vx, (float, float) vy,
            Color a, Color b, float grow = 1f, float spin = 0f, float sway = 0f, float stretch = 0f, bool pulse = false) =>
            new Layer
            {
                Name = name, Frame = frame, Edge = edge, Rate = rate, Life = new Vector2(life.Item1, life.Item2), Size = new Vector2(size.Item1, size.Item2),
                Vx = new Vector2(vx.Item1, vx.Item2), Vy = new Vector2(vy.Item1, vy.Item2), A = a, B = b, Grow = grow, Spin = spin, Sway = sway,
                Stretch = stretch, Pulse = pulse,
            };

        public static string PrefabPath(string element) => PrefabFolder + "/Climate " + element + ".prefab";

        public static void ApplyFlashPreferences()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !Aevareth.Core.JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed, scoped batch Editor.");
            foreach (var profile in Profiles)
            {
                string path = PrefabPath(profile.Key);
                using (var scope = new PrefabUtility.EditPrefabContentsScope(path))
                {
                    var component = scope.prefabContentsRoot.GetComponent<PlatformerClimate>();
                    var settings = new SerializedObject(component);
                    var entries = settings.FindProperty("_variants");
                    for (int i = 0; i < entries.arraySize; i++)
                    {
                        var entry = entries.GetArrayElementAtIndex(i);
                        string name = entry.FindPropertyRelative("Name").stringValue;
                        var variant = profile.Value.Single(v => v.Name == name);
                        entry.FindPropertyRelative("Pulses").boolValue = variant.Layers.Any(layer => layer.Pulse);
                    }
                    settings.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }
        public static string ScenePath(string scene) => Root + "Scenes/Platformer/" + scene + ".unity";

        [MenuItem("Tools/Aevareth/Author Platformer Climates")]
        public static void Author() => Author(false);

        /// <summary>Re-authors the prefab contents in place (GUIDs and scene instances are kept) after tuning the profile table.</summary>
        [MenuItem("Tools/Aevareth/Rebuild Platformer Climate Prefabs")]
        public static void Rebuild() => Author(true);

        private static void Author(bool rebuild)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Preserve unsaved scenes first.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null || material.mainTexture == null) throw new InvalidOperationException("The shared atmosphere material or shape atlas is missing.");
            if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder(Root + "Prefabs", "Climate");

            foreach (var world in Worlds)
                if (rebuild || AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(world.Element)) == null) BuildPrefab(world.Element, material);
            AssetDatabase.SaveAssets();
            foreach (var world in Worlds) Place(world.Scene, world.Element);
        }

        internal static GameObject EnsureAdditionalPrefab(string element)
        {
            if (!PlatformerWorldSceneAuthoring.AdditionalBatches.Any(batch => batch.Climates.Contains(element))) throw new ArgumentException(element);
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(element));
            if (existing != null) return existing;
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null || material.mainTexture == null) throw new InvalidOperationException("The shared climate material/atlas is missing.");
            BuildPrefab(element, material);
            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(element));
        }

        private static void BuildPrefab(string element, Material material)
        {
            var preview = EditorSceneManager.NewPreviewScene();
            var root = new GameObject(RootName + " " + element);
            SceneManager.MoveGameObjectToScene(root, preview);
            try
            {
                var controller = root.AddComponent<PlatformerClimate>();
                var variants = Profiles[element];
                var serialized = new SerializedObject(controller);
                var saved = serialized.FindProperty("_variants");
                saved.arraySize = variants.Length;
                for (int v = 0; v < variants.Length; v++)
                {
                    var group = new GameObject(variants[v].Name).transform;
                    group.SetParent(root.transform, false);
                    var systems = variants[v].Layers.Select(layer => CreateSystem(group, layer, material)).ToArray();
                    var entry = saved.GetArrayElementAtIndex(v);
                    entry.FindPropertyRelative("Name").stringValue = variants[v].Name;
                    entry.FindPropertyRelative("Weight").floatValue = variants[v].Weight;
                    entry.FindPropertyRelative("Pulses").boolValue = variants[v].Layers.Any(layer => layer.Pulse);
                    var list = entry.FindPropertyRelative("Systems");
                    list.arraySize = systems.Length;
                    for (int s = 0; s < systems.Length; s++) list.GetArrayElementAtIndex(s).objectReferenceValue = systems[s];
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(element)) == null)
                    throw new InvalidOperationException("Could not save the " + element + " climate prefab.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(preview); }
        }

        private static ParticleSystem CreateSystem(Transform parent, Layer layer, Material material)
        {
            var go = new GameObject(layer.Name);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true; main.playOnAwake = false; main.prewarm = false; main.duration = 6f;
            main.maxParticles = layer.MaxParticles;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.cullingMode = ParticleSystemCullingMode.Pause;
            main.startLifetime = new ParticleSystem.MinMaxCurve(layer.Life.x, layer.Life.y);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(layer.Size.x * layer.SizeScale, layer.Size.y * layer.SizeScale);
            main.startRotation = layer.Stretch > 0f ? new ParticleSystem.MinMaxCurve(0f) : new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(Lift(layer.A, layer.AlphaScale), Lift(layer.B, layer.AlphaScale));
            var emission = system.emission;
            emission.rateOverTime = layer.Count;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            switch (layer.Edge)
            {
                case Edge.Top: shape.position = new Vector3(0f, Height * .5f, 0f); shape.scale = new Vector3(Width, .2f, 0f); break;
                case Edge.Bottom: shape.position = new Vector3(0f, -Height * .5f, 0f); shape.scale = new Vector3(Width, .2f, 0f); break;
                case Edge.Left: shape.position = new Vector3(-Width * .5f, 0f, 0f); shape.scale = new Vector3(.2f, Height, 0f); break;
                default: shape.position = Vector3.zero; shape.scale = new Vector3(Width, Height, 0f); break;
            }
            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(layer.Vx.x, layer.Vx.y);
            velocity.y = new ParticleSystem.MinMaxCurve(layer.Vy.x, layer.Vy.y);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            if (layer.Sway > 0f)
            {
                var noise = system.noise;
                noise.enabled = true; noise.strength = layer.Sway; noise.frequency = .35f;
                noise.quality = ParticleSystemNoiseQuality.Low; noise.damping = true;
            }
            if (layer.Spin > 0f)
            {
                var spin = system.rotationOverLifetime;
                spin.enabled = true;
                spin.z = new ParticleSystem.MinMaxCurve(-layer.Spin * Mathf.Deg2Rad, layer.Spin * Mathf.Deg2Rad);
            }
            if (!Mathf.Approximately(layer.Grow, 1f))
            {
                var size = system.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f / layer.Grow), new Keyframe(1f, 1f)));
            }
            var sheet = system.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = sheet.numTilesY = 4;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = 0f;
            sheet.startFrame = (layer.Frame + .5f) / 16f;
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                layer.Pulse
                    ? new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .15f), new GradientAlphaKey(.3f, .4f), new GradientAlphaKey(.75f, .55f), new GradientAlphaKey(0f, 1f) }
                    : new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .22f), new GradientAlphaKey(1f, .72f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = layer.Stretch > 0f ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (layer.Stretch > 0f) { renderer.lengthScale = layer.Stretch; renderer.velocityScale = .06f; }
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.maxParticleSize = 1f;
            renderer.sortingOrder = SortingOrder;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return system;
        }

        private static void Place(string sceneName, string element)
        {
            string path = ScenePath(sceneName);
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            try
            {
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                var view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var camera = view.GetComponentInChildren<PlatformerCamera>(true).transform;
                if (camera.GetComponentInChildren<PlatformerClimate>(true) != null) return;
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(element));
                var climate = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                Undo.RegisterCreatedObjectUndo(climate, "Place platformer climate");
                climate.transform.SetParent(camera, false);
                climate.transform.localPosition = new Vector3(0f, 0f, 10f);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + sceneName + ".");
            }
            finally
            {
                if (opened && scene.IsValid() && scene.isLoaded && SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
