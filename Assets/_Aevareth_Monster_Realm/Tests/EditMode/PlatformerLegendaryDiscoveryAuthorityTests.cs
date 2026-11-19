using System;
using System.IO;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerLegendaryDiscoveryAuthorityTests
    {
        private string _folder, _path;
        private MonsterDefinition _legendary;
        private MapDefinition _map;
        private WorldSession _session;
        private GameObject _ownerObject;
        private WorldMapScreen _owner;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "AevarethLegendaryReveal", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder); _path = Path.Combine(_folder, "world.json");
            _legendary = ScriptableObject.CreateInstance<MonsterDefinition>();
            _legendary.Id = "refuge-legend"; _legendary.Type = MonsterType.Legendary;
            _legendary.AcquisitionMethods = MonsterAcquisitionMethods.SecretEncounter;
            _map = ScriptableObject.CreateInstance<MapDefinition>(); _map.Id = "refuge-world";
            _map.Nodes = new[] { new MapNodeDefinition { Id = "secret", Trigger = NodeTrigger.Wild,
                WildPool = new[] { _legendary }, AllowReplay = true, Legendary = true } };
            _session = new WorldSession(_path); _session.SelectMap(_map);
            _ownerObject = new GameObject("Legendary authority owner"); _ownerObject.SetActive(false);
            _owner = _ownerObject.AddComponent<WorldMapScreen>();
            Set(_owner, "_session", _session); Set(_owner, "_currentMap", _map);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_ownerObject); Object.DestroyImmediate(_map); Object.DestroyImmediate(_legendary);
            Assert.That(Path.GetFullPath(_folder).StartsWith(Path.GetFullPath(Path.Combine(Path.GetTempPath(),
                "AevarethLegendaryReveal")) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase), Is.True);
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [Test]
        public void RevealRequiresBothCommittedDiscoveryAndItsMatchingPendingEncounter()
        {
            Assert.That(_owner.HasCommittedPlatformerLegendaryEncounter(_map.Id, "secret"), Is.False);
            Assert.That(_session.VisitNode(_map, "secret", 1), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(_owner.HasCommittedPlatformerLegendaryEncounter(_map.Id, "secret"), Is.True);
            Assert.That(_owner.HasCommittedPlatformerLegendaryEncounter("other-world", "secret"), Is.False);
            Assert.That(_owner.HasCommittedPlatformerLegendaryEncounter(_map.Id, "other-location"), Is.False);
            Assert.That(_session.ResolveEncounter(false, false), Is.True);
            Assert.That(_session.Progress.HasStoryFlag(WorldSession.LegendaryDiscoveredFlag(_legendary.Id)), Is.True);
            Assert.That(_owner.HasCommittedPlatformerLegendaryEncounter(_map.Id, "secret"), Is.False,
                "A persistent discovery flag alone must not authorize a reveal after the encounter has closed.");
        }

        [Test]
        public void FailedDiscoverySaveRejectsPlatformerInteractionAndDoesNotPlayReveal()
        {
            if (File.Exists(_path)) File.Delete(_path);
            Directory.CreateDirectory(_path);
            var player = new GameObject("Player");
            var pointObject = new GameObject("Legendary story point");
            var revealObject = new GameObject("Legendary reveal");
            try
            {
                var body = player.AddComponent<Rigidbody2D>(); body.gravityScale = 0;
                var collider = player.AddComponent<BoxCollider2D>();
                var point = pointObject.AddComponent<PlatformerStoryPoint>();
                var reveal = revealObject.AddComponent<PlatformerLegendaryReveal>();
                var audio = revealObject.AddComponent<AudioSource>(); audio.playOnAwake = false; audio.volume = .91f;
                Set(reveal, "_audio", audio);
                Set(point, "_owner", _owner); Set(point, "_player", body);
                Set(point, "_worldId", _map.Id); Set(point, "_locationId", "secret"); Set(point, "_legendaryReveal", reveal);
                Assert.That(_owner.CanProcessPlatformerStory, Is.True);
                Assert.That(_owner.TryEnterPlatformerLocation("secret", null, out bool interaction), Is.False);
                Assert.That(interaction, Is.False);
                typeof(PlatformerStoryPoint).GetMethod("TryEnter", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(point, new object[] { collider });
                Assert.That(point.TryTap(), Is.False, "A deliberate tap still must not bypass a failed authoritative save.");
                Assert.That(_session.Encounter, Is.Null);
                Assert.That(_session.Progress.HasStoryFlag(WorldSession.LegendaryDiscoveredFlag(_legendary.Id)), Is.False);
                Assert.That(_owner.HasCommittedPlatformerLegendaryEncounter(_map.Id, "secret"), Is.False);
                Assert.That(audio.volume, Is.EqualTo(.91f).Within(.001f), "No reveal sound preparation may run after a failed discovery save.");
                Assert.That(typeof(PlatformerLegendaryReveal).GetField("_reveal", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(reveal), Is.Null);
            }
            finally { Object.DestroyImmediate(pointObject); Object.DestroyImmediate(player); Object.DestroyImmediate(revealObject); }
        }

        [Test]
        public void OlderNativeLegendaryChallengeCannotAuthorizeTheSecretReveal()
        {
            _legendary.Type = MonsterType.Common; _legendary.AcquisitionMethods = MonsterAcquisitionMethods.WildEncounter;
            Assert.That(_session.VisitNode(_map, "secret", 1), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(_session.RecordEncounterSeen(), Is.True);
            Assert.That(_owner.HasCommittedPlatformerLegendaryEncounter(_map.Id, "secret"), Is.False);
        }

        [Test]
        public void TapHitboxUsesTheAuthoredOffsetAndScaleAndRejectsTransparentSpriteAtlasSpace()
        {
            var pointObject = new GameObject("Authored discovery hitbox"); pointObject.SetActive(false);
            var cameraObject = new GameObject("Discovery tap camera");
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            var pixels = new Color32[64 * 64];
            for (int y = 24; y < 40; y++)
                for (int x = 24; x < 40; x++) pixels[y * 64 + x] = new Color32(255, 255, 255, 255);
            texture.SetPixels32(pixels); texture.Apply();
            var sprite = Sprite.Create(texture, new Rect(0, 0, 64, 64), new Vector2(.5f, .5f), 8f, 0, SpriteMeshType.FullRect);
            try
            {
                var point = pointObject.AddComponent<PlatformerStoryPoint>();
                var box = point.GetComponent<BoxCollider2D>();
                box.isTrigger = true; box.offset = new Vector2(1f, .5f); box.size = new Vector2(.5f, .5f);
                pointObject.transform.localScale = new Vector3(2f, 1.5f, 1f);
                var renderer = pointObject.AddComponent<SpriteRenderer>(); renderer.sprite = sprite;
                Set(point, "_tapArtwork", renderer);
                Set(point, "_chest", pointObject.AddComponent<PlatformerTreasureChest>());
                var camera = cameraObject.AddComponent<Camera>(); camera.orthographic = true; camera.orthographicSize = 8f;
                camera.transform.position = new Vector3(0f, 0f, -10f);
                pointObject.SetActive(true);
                var contains = typeof(PlatformerStoryPoint).GetMethod("ContainsTap", BindingFlags.Instance | BindingFlags.NonPublic);
                bool Tap(Vector3 worldPosition) => (bool)contains.Invoke(point, new object[] { camera, (Vector2)camera.WorldToScreenPoint(worldPosition) });
                Vector3 target = box.transform.TransformPoint(box.offset);
                Assert.That(Tap(target), Is.True, "The real offset/scaled hitbox must receive the tap.");
                Vector3 emptyAtlasSpace = pointObject.transform.TransformPoint(new Vector3(-1.2f, 1.5f, 0f));
                Assert.That(renderer.bounds.Contains(emptyAtlasSpace), Is.True, "The negative sample lies within the transparent sprite canvas.");
                Assert.That(Tap(emptyAtlasSpace), Is.False, "A large transparent animation canvas must not steal movement gestures.");
                box.enabled = false;
                Assert.That(Tap(target), Is.False, "A closed interaction remains inert even if its artwork is visible.");
            }
            finally
            {
                Object.DestroyImmediate(pointObject); Object.DestroyImmediate(cameraObject);
                Object.DestroyImmediate(sprite); Object.DestroyImmediate(texture);
            }
        }

        private static void Set(object target, string field, object value) => target.GetType()
            .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
