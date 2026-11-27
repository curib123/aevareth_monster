using System;
using System.Collections.Generic;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Shared, texture-free contact surfaces for the explicitly authored skill emitters.</summary>
    public static class SkillImpactSurfaces
    {
        public enum Layer { Vapor, Wave, Glint, Fragment, Guard, Pierce, Rake, Fracture, Gather }

        // Values are the surface profiles exposed by the two Shader Graph assets.
        private enum Mark { Wave, Guard, Glint, Leaf, Droplet, Flame, Slipstream, Fork, Facet, Star, Quill, Spore, Orbit, Stone, Scale, Weave, Pierce, Rake, Fracture, Gather }
        private enum Vapor { Dust, Mist, Cinder, Veil }
        private const string Folder = CinematicVfxFoundationAuthoring.Root + "Materials/Contacts";
        public const string MarkGraph = CinematicVfxFoundationAuthoring.Root + "Shaders/ElementalContact.shadergraph";
        public const string VaporGraph = CinematicVfxFoundationAuthoring.Root + "Shaders/ContactVapor.shadergraph";

        // Unity packs UV.xy, normalized age and a stable random value into the first four-component UV.
        private static readonly List<ParticleSystemVertexStream> Streams = new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
            ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.StableRandomX
        };

        public static void Bind(ParticleSystem system, MapElement element, Layer layer)
        {
            var sheet = system.textureSheetAnimation;
            sheet.enabled = false;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Get(element, layer);
            renderer.SetActiveVertexStreams(Streams);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public static Material Get(MapElement element, Layer layer)
        {
            bool vapor = layer == Layer.Vapor;
            var mark = layer switch
            {
                Layer.Fragment => FragmentFor(element),
                Layer.Guard => Mark.Guard,
                Layer.Glint => Mark.Glint,
                Layer.Pierce => Mark.Pierce,
                Layer.Rake => Mark.Rake,
                Layer.Fracture => Mark.Fracture,
                Layer.Gather => Mark.Gather,
                _ => Mark.Wave
            };
            var cloud = VaporFor(element);
            string name = vapor ? cloud.ToString() : mark.ToString();
            string path = Folder + "/" + name + ".mat";
            string graph = vapor ? VaporGraph : MarkGraph;
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
            {
                if (AssetDatabase.GetAssetPath(material.shader) != graph || !material.HasProperty("_ImpactMotif"))
                    throw new InvalidOperationException("Saved contact material has a missing or incompatible graph: " + path);
                return material;
            }

            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Create impact materials through the scoped batch skill authoring tool.");
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(graph);
            if (shader == null || ShaderUtil.ShaderHasError(shader) || shader.FindPropertyIndex("_ImpactMotif") < 0)
                throw new InvalidOperationException("Impact Shader Graph failed to import: " + graph);
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder(CinematicVfxFoundationAuthoring.Root + "Materials", "Contacts");
            material = new Material(shader) { name = name };
            material.SetFloat("_ImpactMotif", vapor ? (float)cloud : (float)mark);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Mark FragmentFor(MapElement element) => element switch
        {
            MapElement.Grass or MapElement.Wood => Mark.Leaf,
            MapElement.Water => Mark.Droplet,
            MapElement.Fire => Mark.Flame,
            MapElement.Air => Mark.Slipstream,
            MapElement.Electric or MapElement.Tech => Mark.Fork,
            MapElement.Ice or MapElement.Crystal or MapElement.Glass => Mark.Facet,
            MapElement.Light => Mark.Star,
            MapElement.Dark => Mark.Quill,
            MapElement.Poison => Mark.Spore,
            MapElement.Psychic => Mark.Orbit,
            MapElement.Land or MapElement.Metal => Mark.Stone,
            MapElement.Dragonic => Mark.Scale,
            MapElement.Mythic or MapElement.Hybrid => Mark.Weave,
            _ => throw new ArgumentOutOfRangeException(nameof(element), element, null)
        };

        private static Vapor VaporFor(MapElement element) => element switch
        {
            MapElement.Grass or MapElement.Land or MapElement.Wood or MapElement.Metal => Vapor.Dust,
            MapElement.Fire or MapElement.Dragonic => Vapor.Cinder,
            MapElement.Dark or MapElement.Psychic or MapElement.Poison or MapElement.Mythic => Vapor.Veil,
            _ => Vapor.Mist
        };
    }
}
