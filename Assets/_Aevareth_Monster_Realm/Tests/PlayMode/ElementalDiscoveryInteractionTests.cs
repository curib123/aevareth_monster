#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed class ElementalDiscoveryInteractionTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private string _folder, _path;
        private Scene _scene;
        private GameObject _ownerObject, _eventsObject;
        private WorldMapScreen _owner;
        private WorldSession _session;
        private MapDefinition _map;
        private MonsterDefinition _hero, _legendary;
        private PlatformerAdventureView _view;
        private Rigidbody2D _body;
        private AudioListener _listener;
        private bool _oldMotion, _oldFlash, _oldMute;

        [SetUp]
        public void SetUp()
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True, "Use a scoped closed batch Editor session.");
            _oldMotion = AevarethUiPreferences.ReducedMotion;
            _oldFlash = AevarethUiPreferences.ReducedFlash;
            _oldMute = AevarethUiPreferences.Muted;
            AevarethUiPreferences.ReducedMotion = false;
            AevarethUiPreferences.ReducedFlash = false;
            AevarethUiPreferences.Muted = true;
            var listenerObject = new GameObject("Discovery validation listener"); listenerObject.SetActive(false);
            _listener = listenerObject.AddComponent<AudioListener>(); _listener.enabled = false;
            listenerObject.SetActive(true);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator AllTenWorldsRequireDeliberateTapsAnimateDiscoveriesAndKeepRewardsAndLegendaryResultsAfterReload()
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True, "Use a scoped closed batch Editor session.");
            _folder = Path.Combine(JourneySavePaths.DirectoryPath, "ElementalDiscoveries", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            _eventsObject = new GameObject("Discovery test pointer events", typeof(EventSystem));
            var events = _eventsObject.GetComponent<EventSystem>();
            foreach (string worldId in RealmAdventureContent.WorldIds)
            {
                var source = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + worldId + ".asset");
                string scenePath = Root + "Scenes/Platformer/" + source.DisplayName + ".unity";
                yield return SceneManager.LoadSceneAsync(scenePath, new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics2D));
                _scene = SceneManager.GetSceneByPath(scenePath);
                Assert.That(_scene.IsValid() && _scene.isLoaded, Is.True, scenePath);
                OpenWorld(source);
                var points = _view.GetComponentsInChildren<PlatformerStoryPoint>(true);
                var controls = _view.GetComponentInChildren<PlatformerTouchControls>(true);
                Assert.That(controls, Is.Not.Null, worldId);
                var camera = _view.CourseCamera;
                bool capturedChest = false;
                foreach (var node in _map.Nodes.Where(node => node.Trigger == NodeTrigger.Treasure))
                {
                    var point = points.Single(item => item.Matches(worldId, node.Id));
                    var chest = Read<PlatformerTreasureChest>(point, "_chest");
                    var motion = Read<PlatformerDiscoveryMotion>(chest, "_motion");
                    var artwork = Read<SpriteRenderer>(point, "_tapArtwork");
                    string context = worldId + "/" + node.Id;
                    Activate(point, motion);
                    _body.position = artwork.transform.position + Vector3.right * 10f;
                    Assert.That(point.TryTap(), Is.False, context + " rejects taps outside interaction range.");
                    Assert.That(point.RestoreCheckpoint(), Is.True, context);
                    Physics2D.SyncTransforms();
                    point.SendMessage("OnTriggerEnter2D", _body.GetComponent<Collider2D>(), SendMessageOptions.RequireReceiver);
                    point.SendMessage("OnTriggerStay2D", _body.GetComponent<Collider2D>(), SendMessageOptions.RequireReceiver);
                    yield return null;
                    Assert.That(_session.Progress.HasCompleted(worldId, node.Id), Is.False, context + " collision and standing nearby remain inert.");

                    camera.GetComponent<PlatformerCamera>().SnapToTarget();
                    if (!capturedChest)
                    {
                        Capture(camera, worldId + "-chest-idle");
                        yield return null;
                    }
                    var hitbox = point.GetComponent<BoxCollider2D>();
                    var screen = (Vector2)camera.WorldToScreenPoint(hitbox.transform.TransformPoint(hitbox.offset));
                    var pointer = new PointerEventData(events) { pointerId = 71, position = screen, pressPosition = screen };
                    controls.OnPointerDown(pointer);
                    pointer.position += Vector2.right * Mathf.Max(100f, Screen.height * .12f);
                    controls.OnDrag(pointer);
                    controls.OnPointerUp(pointer);
                    Assert.That(_session.Progress.HasCompleted(worldId, node.Id), Is.False, context + " a movement drag is not a tap.");
                    var button = _view.GetComponentsInChildren<UnityEngine.UI.Button>(true)
                        .Single(item => item.name == "Pause Button" && item.isActiveAndEnabled);
                    Assert.That(button.gameObject.activeInHierarchy, Is.True, context + " uses a real visible UI receiver.");
                    pointer.position = screen; pointer.pressPosition = screen;
                    pointer.pointerCurrentRaycast = new RaycastResult { gameObject = button.gameObject };
                    controls.OnPointerDown(pointer); controls.OnPointerUp(pointer);
                    Assert.That(_session.Progress.HasCompleted(worldId, node.Id), Is.False, context + " a control button must not click through to treasure.");

                    pointer.pointerCurrentRaycast = default;
                    AssertTapReady(controls, point, camera, pointer, context, false);
                    controls.OnPointerDown(pointer);
                    Assert.That(((IDictionary)Read<object>(controls, "_gestures")).Contains(pointer.pointerId), Is.True,
                        context + " the deliberate press must register before the next update.");
                    yield return null;
                    AssertTapReady(controls, point, camera, pointer, context, true);
                    controls.OnPointerUp(pointer);
                    Assert.That(_session.Progress.HasCompleted(worldId, node.Id), Is.True, context + " a deliberate in-range release commits the existing reward transaction.");
                    Assert.That(point.TryTap(), Is.False, context + " repeated input cannot reopen an active reaction.");
                    int coins = _session.Progress.Coins;
                    var inventory = _session.Progress.Inventory.ToDictionary(item => item.Key, item => item.Value);
                    var animator = Read<Animator>(chest, "_animator");
                    bool capturedOpening = false;
                    float openingDeadline = Time.realtimeSinceStartup + 4f;
                    while (motion.IsPlaying && Time.realtimeSinceStartup < openingDeadline)
                    {
                        if (!capturedChest && !capturedOpening && animator.GetCurrentAnimatorStateInfo(0).IsName("Opening"))
                        {
                            Capture(camera, worldId + "-chest-opening"); capturedOpening = true;
                        }
                        yield return null;
                    }
                    Assert.That(motion.IsPlaying, Is.False, context + " opening reaction must complete.");
                    float openedDeadline = Time.realtimeSinceStartup + 2f;
                    while (!animator.GetCurrentAnimatorStateInfo(0).IsName("Opened") && Time.realtimeSinceStartup < openedDeadline) yield return null;
                    Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Opened"), Is.True, context);
                    if (!capturedChest) Capture(camera, worldId + "-chest-opened");
                    capturedChest = true;
                    ReloadOwner();
                    yield return null;
                    Assert.That(_session.Progress.HasCompleted(worldId, node.Id), Is.True, context);
                    Assert.That(animator.GetCurrentAnimatorStateInfo(0).IsName("Opened"), Is.True, context + " reload restores the open appearance.");
                    point.TryTap();
                    yield return null;
                    Assert.That(_session.Progress.Coins, Is.EqualTo(coins), context + " cannot pay twice after reopening a save.");
                    CollectionAssert.AreEquivalent(inventory, _session.Progress.Inventory, context);
                }

                var secret = _map.Nodes.Single(node => WorldSession.HiddenLegendary(node) != null);
                var refuge = points.Single(item => item.Matches(worldId, secret.Id));
                var reveal = Read<PlatformerLegendaryReveal>(refuge, "_legendaryReveal");
                var discovery = Read<PlatformerDiscoveryMotion>(reveal, "_motion");
                var hiding = Read<SpriteRenderer>(refuge, "_tapArtwork");
                Activate(refuge, discovery);
                Assert.That(refuge.RestoreCheckpoint(), Is.True, worldId);
                camera.GetComponent<PlatformerCamera>().SnapToTarget();
                yield return AssertIdleDiscovery(discovery, worldId, camera);
                _body.position = hiding.transform.position + Vector3.left * 10f;
                Assert.That(refuge.TryTap(), Is.False, worldId + " rejects remote Legendary activation.");
                Assert.That(refuge.RestoreCheckpoint(), Is.True, worldId);
                Physics2D.SyncTransforms();
                refuge.SendMessage("OnTriggerStay2D", _body.GetComponent<Collider2D>(), SendMessageOptions.RequireReceiver);
                yield return null;
                Assert.That(_session.Encounter, Is.Null, worldId + " the hidden monster never emerges from proximity.");
                Vector3 restPosition = hiding.transform.localPosition, restScale = hiding.transform.localScale;
                Quaternion restRotation = hiding.transform.localRotation;
                Assert.That(refuge.TryTap(), Is.True, worldId);
                Assert.That(_owner.IsPlatformerDiscoveryPlaying, Is.True, worldId + " the encounter UI waits for the discovery choreography.");
                Assert.That(_session.Encounter?.Enemy.Id, Is.EqualTo(_legendary.Id), worldId + " commits the existing Legendary encounter before presentation.");
                Assert.That(refuge.TryTap(), Is.False, worldId + " one gesture cannot create a second encounter.");
                var eyes = Read<SpriteRenderer[]>(discovery, "_eyes");
                float brightest = 0f;
                bool moved = false, revealedParticles = false, capturedEyes = false, capturedReveal = false;
                float deadline = Time.realtimeSinceStartup + 4f;
                while (discovery.IsPlaying && Time.realtimeSinceStartup < deadline)
                {
                    brightest = Mathf.Max(brightest, eyes.Max(eye => eye.color.a));
                    moved |= Vector3.Distance(restPosition, hiding.transform.localPosition) > .001f ||
                        Quaternion.Angle(restRotation, hiding.transform.localRotation) > .1f;
                    revealedParticles |= Read<ParticleSystem>(discovery, "_revealParticles").isPlaying;
                    if (!capturedEyes && eyes.Max(eye => eye.color.a) > .7f)
                    { Capture(camera, worldId + "-legendary-tremble-eyes"); capturedEyes = true; }
                    if (!capturedReveal && Read<ParticleSystem>(discovery, "_revealParticles").particleCount > 0)
                    { Capture(camera, worldId + "-legendary-reveal"); capturedReveal = true; }
                    Assert.That(_owner.IsPlatformerDiscoveryPlaying, Is.True, worldId);
                    yield return null;
                }
                Assert.That(discovery.IsPlaying, Is.False, worldId + " reveal must finish.");
                Assert.That(brightest, Is.GreaterThan(.4f), worldId + " stronger shaking reveals the concealed glowing eyes.");
                Assert.That(moved, Is.True, worldId + " the hiding object physically trembles.");
                Assert.That(revealedParticles, Is.True, worldId + " the elemental burst occurs before the battle presentation.");
                Assert.That(_owner.IsPlatformerDiscoveryPlaying, Is.False, worldId + " completion releases the interaction lock.");
                Assert.That(hiding.transform.localScale, Is.EqualTo(restScale), worldId + " animation does not accumulate scale offsets.");
                var battle = _session.CreateBattle(_hero.Id, new[] { _hero, _legendary }, 7);
                Assert.That(battle, Is.Not.Null, worldId + " uses the existing battle authority.");
                Assert.That(_session.TryBattleAttack(battle), Is.True, _session.LastError);
                Assert.That(battle.Victory, Is.True, worldId);
                int afterVictoryCoins = _session.Progress.Coins;
                int afterVictoryExperience = _session.Progress.GetMonsterExperience(_hero.Id);
                ReloadOwner();
                Assert.That(_session.HasNodeEvent(_map, secret), Is.False, worldId + " reloading the same visit preserves the defeat.");
                refuge.enabled = false; refuge.enabled = true;
                Assert.That(refuge.TryTap(), Is.False, worldId + " the refuge rejects a second encounter on the same visit.");
                Assert.That(_session.TryLeaveWorld(_map), Is.True, _session.LastError);
                Assert.That(_session.TryEnterWorld(_map), Is.True, _session.LastError);
                ReloadOwner();
                Assert.That(_session.HasNodeEvent(_map, secret), Is.True, worldId + " a new visit restores the defeated Legendary.");
                Assert.That(_session.Progress.HasStoryFlag(WorldSession.LegendaryDiscoveredFlag(_legendary.Id)), Is.True, worldId);
                Assert.That(refuge.TryTap(), Is.True, worldId + " the same authored hiding object can reveal the Legendary again.");
                yield return FinishMotion(discovery, worldId);
                var retry = _session.CreateBattle(_hero.Id, new[] { _hero, _legendary }, 7);
                Assert.That(retry, Is.Not.Null, worldId);
                Assert.That(_session.TryBattleAttack(retry), Is.True, _session.LastError);
                Assert.That(retry.Victory, Is.True, worldId);
                Assert.That(_session.Progress.Coins, Is.EqualTo(afterVictoryCoins), worldId);
                Assert.That(_session.Progress.GetMonsterExperience(_hero.Id), Is.EqualTo(afterVictoryExperience), worldId);
                TestContext.WriteLine(worldId + ": the hidden Legendary reveals, stays defeated on reload, and returns on a new visit without another reward.");
                CloseWorld();
                yield return SceneManager.UnloadSceneAsync(_scene);
                _scene = default;
            }
        }

        [UnityTest]
        public IEnumerator DisablingOnlyTheLegendaryVisualCancelsTheLockAndAllowsARetryWithoutLosingTheSavedDiscovery()
        {
            _folder = Path.Combine(JourneySavePaths.DirectoryPath, "ElementalDiscoveries", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            var source = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
            string scenePath = Root + "Scenes/Platformer/" + source.DisplayName + ".unity";
            yield return SceneManager.LoadSceneAsync(scenePath, new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics2D));
            _scene = SceneManager.GetSceneByPath(scenePath);
            OpenWorld(source);
            var secret = _map.Nodes.Single(node => WorldSession.HiddenLegendary(node) != null);
            var point = _view.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(_map.Id, secret.Id));
            var reveal = Read<PlatformerLegendaryReveal>(point, "_legendaryReveal");
            var motion = Read<PlatformerDiscoveryMotion>(reveal, "_motion");
            var artwork = Read<Transform>(motion, "_artwork");
            Activate(point, motion);
            Assert.That(point.RestoreCheckpoint(), Is.True);
            motion.CancelReaction();
            Vector3 position = artwork.localPosition, scale = artwork.localScale;
            Quaternion rotation = artwork.localRotation;
            Assert.That(point.TryTap(), Is.True);
            yield return new WaitForSecondsRealtime(.15f);
            Assert.That(_owner.IsPlatformerDiscoveryPlaying, Is.True);
            motion.gameObject.SetActive(false);
            Assert.That(_owner.IsPlatformerDiscoveryPlaying, Is.False, "A disabled visual cannot leave movement or menus locked.");
            Assert.That(motion.IsPlaying, Is.False);
            Assert.That(artwork.localPosition, Is.EqualTo(position));
            Assert.That(artwork.localScale, Is.EqualTo(scale));
            Assert.That(artwork.localRotation, Is.EqualTo(rotation));
            Assert.That(Read<SpriteRenderer[]>(motion, "_eyes").All(eye => eye.color.a == 0f), Is.True);
            Assert.That(Read<ParticleSystem>(motion, "_idleParticles").IsAlive(true), Is.False);
            Assert.That(Read<ParticleSystem>(motion, "_revealParticles").IsAlive(true), Is.False);
            Assert.That(Read<AudioSource>(motion, "_audio").isPlaying, Is.False);
            ReloadOwner();
            Assert.That(_session.Progress.HasStoryFlag(WorldSession.LegendaryDiscoveredFlag(_legendary.Id)), Is.True);
            Assert.That(_session.HasNodeEvent(_map, secret), Is.True, "An interrupted reveal does not count as defeating or capturing the monster.");
            motion.gameObject.SetActive(true);
            yield return null;
            Assert.That(point.TryTap(), Is.True, "A deliberate retry works without leaving and re-entering the collider.");
            yield return FinishMotion(motion, _map.Id);
            Assert.That(_owner.HasCommittedPlatformerLegendaryEncounter(_map.Id, secret.Id), Is.True);
        }

        [UnityTest]
        public IEnumerator AuthoredDiscoveryRespectsReducedMotionFlashAndLiveWorldSoundPreferences()
        {
            _folder = Path.Combine(JourneySavePaths.DirectoryPath, "ElementalDiscoveries", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            var source = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
            string scenePath = Root + "Scenes/Platformer/" + source.DisplayName + ".unity";
            yield return SceneManager.LoadSceneAsync(scenePath, new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics2D));
            _scene = SceneManager.GetSceneByPath(scenePath);
            OpenWorld(source);
            var secret = _map.Nodes.Single(node => WorldSession.HiddenLegendary(node) != null);
            var point = _view.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(_map.Id, secret.Id));
            var motion = Read<PlatformerDiscoveryMotion>(Read<PlatformerLegendaryReveal>(point, "_legendaryReveal"), "_motion");
            Activate(point, motion);
            motion.CancelReaction();
            var artwork = Read<Transform>(motion, "_artwork");
            Vector3 position = artwork.localPosition;
            Quaternion rotation = artwork.localRotation;
            var audio = Read<AudioSource>(motion, "_audio");
            var eyes = Read<SpriteRenderer[]>(motion, "_eyes");
            var order = new System.Collections.Generic.List<string>();
            float oldWorld = AevarethUiPreferences.WorldSfxVolume, oldUi = AevarethUiPreferences.UiVolume;
            try
            {
                AevarethUiPreferences.ReducedMotion = true;
                AevarethUiPreferences.ReducedFlash = true;
                AevarethUiPreferences.WorldSfxVolume = 0f;
                AevarethUiPreferences.UiVolume = 1f;
                AevarethUiPreferences.Muted = false;
                Assert.That(motion.PlayReaction(() => order.Add("reveal"), () => order.Add("complete")), Is.True);
                Assert.That(motion.PlayReaction(null, null), Is.False, "Repeated taps cannot stack animation callbacks or effects.");
                Assert.That(audio.volume, Is.Zero, "World SFX volume silences discovery audio independently of UI volume.");
                AevarethUiPreferences.WorldSfxVolume = .5f;
                Assert.That(audio.volume, Is.EqualTo(Read<float>(motion, "_volume") * .5f).Within(.001f));
                AevarethUiPreferences.Muted = true;
                Assert.That(audio.mute, Is.True, "Changing mute during the reveal applies immediately.");
                float deadline = Time.realtimeSinceStartup + 4f;
                while (motion.IsPlaying && Time.realtimeSinceStartup < deadline)
                {
                    Assert.That(artwork.localPosition, Is.EqualTo(position), "Reduced motion keeps the authored contact anchored.");
                    Assert.That(artwork.localRotation, Is.EqualTo(rotation));
                    Assert.That(eyes.All(eye => eye.color.a <= .501f), Is.True, "Reduced flash bounds eye brightness.");
                    Assert.That(Read<ParticleSystem>(motion, "_revealParticles").isPlaying, Is.False, "Reduced flash suppresses the elemental burst.");
                    yield return null;
                }
                Assert.That(motion.IsPlaying, Is.False);
                CollectionAssert.AreEqual(new[] { "reveal", "complete" }, order,
                    "Presentation completes each phase once and in order even with accessibility settings enabled.");
            }
            finally
            {
                AevarethUiPreferences.WorldSfxVolume = oldWorld;
                AevarethUiPreferences.UiVolume = oldUi;
            }
        }

        [UnityTest, Timeout(45000)]
        public IEnumerator VerdantResidentsAndInsectsMoveAndThePracticeSignRequiresAnInRangeTap()
        {
            _folder = Path.Combine(JourneySavePaths.DirectoryPath, "ElementalDiscoveries", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            var source = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
            string scenePath = Root + "Scenes/Platformer/Verdant Reach.unity";
            yield return SceneManager.LoadSceneAsync(scenePath, new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics2D));
            _scene = SceneManager.GetSceneByPath(scenePath);
            OpenWorld(source, true);

            var patrol = _view.GetComponentInChildren<PlatformerResidentPatrol>(true);
            var resident = Read<Transform>(patrol, "_visual");
            var sensor = Read<PlatformerStoryPoint>(patrol, "_point").transform;
            resident.gameObject.SetActive(true);
            _body.position = (Vector2)resident.position + Vector2.right * 4f;
            _body.transform.position = _body.position;
            Vector3 residentStart = resident.position, sensorStart = sensor.position;
            var fleet = _view.GetComponentInChildren<PlatformerAmbientFlights>(true);
            var openFlight = Read<PlatformerAmbientFlights.Flight[]>(fleet, "_flights").Single(f => string.IsNullOrEmpty(f.BeginsAfterStep));
            float timeout = Time.realtimeSinceStartup + 14f;
            Sprite firstFrame = null;
            bool animated = false;
            float displacement = 0f;
            while (Time.realtimeSinceStartup < timeout && (!animated || displacement < .05f))
            {
                yield return null;
                displacement = Mathf.Max(displacement, Mathf.Abs(resident.position.x - residentStart.x));
                Assert.That((resident.position - residentStart - (sensor.position - sensorStart)).sqrMagnitude, Is.LessThan(.001f));
                if (!openFlight.Body.enabled) continue;
                if (firstFrame == null) firstFrame = openFlight.Body.sprite;
                else animated |= openFlight.Body.sprite != firstFrame;
            }
            Assert.That(displacement, Is.GreaterThanOrEqualTo(.05f), "The resident walks with its interaction target.");
            Assert.That(animated, Is.True, "The first wildlife pass uses different authored wing frames.");
            AevarethUiPreferences.ReducedMotion = true;
            yield return null;
            yield return null;
            Assert.That(openFlight.Body.enabled, Is.False);

            var reserve = _map.Nodes.Single(n => n.PracticeReserve);
            Assert.That(_session.TryBeginPlatformerTravel(_map, reserve.Id) && _session.ArriveAtNode(), Is.True, _session.LastError);
            Assert.That(_session.VisitNode(_map, reserve.Id, 4), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(_session.ResolveEncounter(true, false), Is.True, _session.LastError);
            ReloadOwner();
            var presentation = _view.GetComponent<PlatformerStoryPresentation>();
            presentation.enabled = true;
            var point = _view.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(p => p.Matches(_map.Id, reserve.Id));
            point.enabled = true;
            yield return null;
            Assert.That(point.RequiresTap, Is.True);
            Assert.That(_owner.TryEnterPlatformerLocation(reserve.Id), Is.True);
            Assert.That(_session.Encounter, Is.Null, "Standing on the completed reserve leaves walking uninterrupted.");
            _body.position = point.GuidePosition + Vector2.right * 10f;
            Assert.That(point.TryTap(), Is.False);
            Assert.That(point.RestoreCheckpoint() && point.TryTap(), Is.True);
            Assert.That(_session.Encounter?.Node, Is.SameAs(reserve));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator RegionalFlightPathsUseTheirSavedLandmarks(
            [Values("stormforge-reach", "venomfen-marsh", "astral-reverie")] string world)
        {
            _folder = Path.Combine(JourneySavePaths.DirectoryPath, "ElementalDiscoveries", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            var source = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + world + ".asset");
            string path = Root + "Scenes/Platformer/" + source.DisplayName + ".unity";
            yield return SceneManager.LoadSceneAsync(path, new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics2D));
            _scene = SceneManager.GetSceneByPath(path);
            OpenWorld(source, restoredBeat: FallingStarStory.Find(world).Beats[5].Id);
            var fleet = _view.GetComponentInChildren<PlatformerAmbientFlights>(true);
            var flight = Read<PlatformerAmbientFlights.Flight[]>(fleet, "_flights")[0];
            if (world == "stormforge-reach")
            {
                Assert.That(flight.Frames.All(frame => frame.name.StartsWith("Spark Moth")), Is.True);
                // Re-enabling a scene gives its independent appearance schedule a fresh bounded phase.
                var phases = new System.Collections.Generic.HashSet<float>();
                for (int i = 0; i < 6; i++)
                {
                    fleet.enabled = false;
                    fleet.enabled = true;
                    phases.Add(Read<float>(flight, "Phase"));
                    Assert.That(Read<float>(flight, "Duration"), Is.InRange(.85f * flight.Seconds, 1.15f * flight.Seconds));
                }
                Assert.That(phases.Count, Is.GreaterThan(1));
                yield break;
            }

            Assert.That(flight.Anchor, Is.Not.Null);
            var camera = _view.CourseCamera;
            camera.GetComponent<PlatformerCamera>().enabled = false;
            camera.transform.position = new Vector3(flight.Anchor.position.x, flight.Anchor.position.y, camera.transform.position.z);
            fleet.Bind(_owner);
            float duration = Read<float>(flight, "Duration");
            Set(flight, "Time", duration * .45f);
            fleet.SendMessage("LateUpdate");
            Assert.That(flight.Body.enabled, Is.True);
            Vector2 start = flight.Body.transform.position;
            Set(flight, "Time", duration * .57f);
            fleet.SendMessage("LateUpdate");
            if (world == "venomfen-marsh")
            {
                Assert.That(flight.Motion, Is.EqualTo(PlatformerAmbientFlights.Path.Land));
                Assert.That(Vector2.Distance(start, flight.Anchor.position), Is.LessThan(.001f));
                Assert.That((Vector2)flight.Body.transform.position, Is.EqualTo(start));
            }
            else
            {
                Assert.That(flight.Motion, Is.EqualTo(PlatformerAmbientFlights.Path.Orbit));
                Assert.That(flight.Frames.All(frame => frame.name.StartsWith("Crystal Mote")), Is.True);
                Assert.That(Vector2.Distance(start, flight.Body.transform.position), Is.GreaterThan(.15f));
            }
            camera.transform.position += Vector3.right * 50f;
            fleet.SendMessage("LateUpdate");
            Assert.That(flight.Body.enabled, Is.False, "A distant landmark must not draw its inhabitants over the camera.");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator EveryResidentPatrolStaysOnItsPlatformAndPausesForThePlayer(
            [ValueSource(typeof(RealmAdventureContent), nameof(RealmAdventureContent.WorldIds))] string world)
        {
            _folder = Path.Combine(JourneySavePaths.DirectoryPath, "ElementalDiscoveries", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + world + ".asset");
            string path = Root + "Scenes/Platformer/" + map.DisplayName + ".unity";
            yield return SceneManager.LoadSceneAsync(path, new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics2D));
            _scene = SceneManager.GetSceneByPath(path);
            OpenWorld(map, restoredBeat: FallingStarStory.Find(world).Beats[5].Id);
            yield return null;
            var patrols = _view.GetComponentsInChildren<PlatformerResidentPatrol>(true);
            Assert.That(patrols, Is.Not.Empty, world);
            var update = typeof(PlatformerResidentPatrol).GetMethod("Update", Private);
            int samples = Mathf.Clamp(Mathf.CeilToInt(12f / Mathf.Max(.0001f, Time.deltaTime)), 128, 120000);
            foreach (var patrol in patrols)
            {
                var resident = Read<Transform>(patrol, "_visual");
                var point = Read<PlatformerStoryPoint>(patrol, "_point");
                var support = Read<BoxCollider2D>(patrol, "_support");
                for (var parent = resident; parent != _view.transform; parent = parent.parent) parent.gameObject.SetActive(true);
                Set(patrol, "_wait", 0f);
                Vector3 start = resident.position, offset = point.transform.position - start;
                _body.position = (Vector2)start + Vector2.right * 5f;
                _body.transform.position = _body.position;
                Physics2D.SyncTransforms();
                var tick = (Action)Delegate.CreateDelegate(typeof(Action), patrol, update);
                float min = start.x, max = start.x;
                bool stayedSupported = true, keptSensor = true;
                for (int i = 0; i < samples; i++)
                {
                    tick();
                    var position = resident.position;
                    min = Mathf.Min(min, position.x);
                    max = Mathf.Max(max, position.x);
                    stayedSupported &= position.x > support.bounds.min.x + .29f && position.x < support.bounds.max.x - .29f &&
                        Mathf.Abs(position.y - start.y) < .002f;
                    keptSensor &= (point.transform.position - position - offset).sqrMagnitude < .0001f;
                }
                Assert.That(stayedSupported && keptSensor, Is.True, world + "/" + point.name);
                if (max - min <= .025f)
                {
                    var hits = Read<RaycastHit2D[]>(patrol, "_hits");
                    Assert.Fail(world + "/" + point.name + " never walked. Active=" + resident.gameObject.activeInHierarchy +
                        " initial=" + Read<Vector3>(patrol, "_visualStart") + " current=" + start + " player=" + _body.position +
                        " support=" + support.name + "/" + support.enabled + " at " + support.bounds +
                        " detected=" + string.Join(", ", hits.Where(hit => hit.collider).Select(hit => hit.collider.name)) +
                        " modal=" + _owner.IsModalOpen + " quiet=" + AevarethUiPreferences.ReducedMotion);
                }
                Assert.That(resident.GetComponentsInChildren<Collider2D>(true).All(c => c.isTrigger), Is.True,
                    point.name + " must allow the player to pass");
                _body.position = resident.position;
                _body.transform.position = _body.position;
                var waiting = resident.position;
                Set(patrol, "_wait", 0f);
                for (int i = 0; i < 8; i++) tick();
                Assert.That(resident.position, Is.EqualTo(waiting), point.name + " must hold still during approach");
            }
            Debug.Log(world + " checked " + patrols.Length + " resident patrols, " + samples + " movement samples each");
        }

        private void OpenWorld(MapDefinition source, bool includeReserve = false, string restoredBeat = null)
        {
            _map = Object.Instantiate(source);
            _map.RequiredWorldId = _map.RequiredWorldNodeId = null;
            // The authored course and canonical reward/monster definitions are real. This fixture
            // isolates their discovery interactions from the separately tested campaign story gates.
            _map.Nodes = new[] { new MapNodeDefinition { Id = "arrival", Trigger = NodeTrigger.None } }
                .Concat(_map.Nodes.Where(node => node.Trigger == NodeTrigger.Treasure || WorldSession.HiddenLegendary(node) != null ||
                    includeReserve && node.PracticeReserve)).ToArray();
            foreach (var node in _map.Nodes)
            {
                node.PrerequisiteNodeIds = Array.Empty<string>();
                node.AdventureRequiredFlags = Array.Empty<string>();
                node.RequiredStoryFlag = null;
            }
            _hero = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset"));
            _hero.MaxHp = 1000; _hero.Attack = 10000; _hero.CritPercent = 0;
            var secret = _map.Nodes.Single(node => WorldSession.HiddenLegendary(node) != null);
            _legendary = Object.Instantiate(WorldSession.HiddenLegendary(secret));
            _legendary.MaxHp = 1; _legendary.Defence = 0; _legendary.Attack = 1;
            secret.WildPool = new[] { _legendary };
            _path = Path.Combine(_folder, source.Id + ".json");
            string flags = restoredBeat == null ? "" : ",\"storyFlags\":[\"" + AdventureFlags.Done(restoredBeat) + "\"]";
            File.WriteAllText(_path, "{\"version\":13,\"activeMonsterId\":\"leafkit\",\"skillSeed\":7" + flags + "}");
            _session = new WorldSession(_path); _session.SelectMap(_map);
            Assert.That(_session.VisitNode(_map, "arrival", 0), Is.EqualTo(NodeVisitResult.Empty));
            _ownerObject = new GameObject("Inactive discovery authority - " + source.Id); _ownerObject.SetActive(false);
            _owner = _ownerObject.AddComponent<WorldMapScreen>();
            Set(_owner, "_session", _session); Set(_owner, "_currentMap", _map);
            _view = _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
            foreach (var listener in _view.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
            _listener.enabled = true;
            foreach (var motor in _view.GetComponentsInChildren<PlatformerMotor>(true)) motor.enabled = false;
            foreach (var respawn in _view.GetComponentsInChildren<PlatformerRespawn>(true)) respawn.enabled = false;
            foreach (var presentation in _view.GetComponentsInChildren<PlatformerStoryPresentation>(true)) presentation.enabled = false;
            foreach (var point in _view.GetComponentsInChildren<PlatformerStoryPoint>(true)) point.enabled = false;
            _body = _view.GetComponentInChildren<PlatformerAvatar>(true).GetComponent<Rigidbody2D>();
            _body.simulated = false;
            _view.Bind(_owner); _view.gameObject.SetActive(true);
        }

        private void Activate(PlatformerStoryPoint point, PlatformerDiscoveryMotion motion)
        {
            for (var item = motion.transform; item != _view.transform; item = item.parent) item.gameObject.SetActive(true);
            for (var item = point.transform; item != _view.transform; item = item.parent) item.gameObject.SetActive(true);
            point.enabled = true;
            point.BindOwner(_owner);
        }

        private void ReloadOwner()
        {
            _session = new WorldSession(_path); _session.SelectMap(_map);
            Set(_owner, "_session", _session);
            _view.Bind(_owner);
        }

        private static IEnumerator FinishMotion(PlatformerDiscoveryMotion motion, string context)
        {
            float deadline = Time.realtimeSinceStartup + 4f;
            while (motion.IsPlaying && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(motion.IsPlaying, Is.False, context + " reaction completes without a stuck animation.");
        }

        private void AssertTapReady(PlatformerTouchControls controls, PlatformerStoryPoint point, Camera camera,
            PointerEventData pointer, string context, bool held)
        {
            var boundCamera = Read<Camera>(controls, "_camera");
            var motor = Read<PlatformerMotor>(controls, "_motor");
            var target = (PlatformerStoryPoint)typeof(PlatformerTouchControls).GetMethod("FindTapTarget", Private)
                .Invoke(controls, new object[] { pointer.position });
            bool contains = (bool)typeof(PlatformerStoryPoint).GetMethod("ContainsTap", Private)
                .Invoke(point, new object[] { camera, pointer.position });
            float distance = Vector2.Distance(_body.position, point.GuidePosition);
            string state = context + "; phase=" + (held ? "before-release" : "before-press") +
                "; focused=" + Read<bool>(controls, "_focused") + "; process=" + _owner.CanProcessPlatformerStory +
                "; modal=" + _owner.IsModalOpen + "; contains=" + contains + "; found=" + (target != null ? target.name : "<none>") +
                "; expected=" + point.name + "; pointEnabled=" + point.isActiveAndEnabled +
                "; boxEnabled=" + point.GetComponent<BoxCollider2D>().enabled + "; distance=" + distance +
                "; body=" + _body.position + "; guide=" + point.GuidePosition + "; pointer=" + pointer.position +
                "; camera=" + camera.transform.position + "; aspect=" + camera.aspect + "; lens=" + camera.orthographicSize +
                "; frameDelta=" + Time.unscaledDeltaTime + "; screen=" + Screen.width + "x" + Screen.height;
            Assert.That(controls.isActiveAndEnabled, Is.True, state);
            Assert.That(Read<bool>(controls, "_focused"), Is.True, state);
            Assert.That(Read<WorldMapScreen>(controls, "_owner"), Is.SameAs(_owner), state);
            Assert.That(Read<WorldMapScreen>(point, "_owner"), Is.SameAs(_owner), state);
            Assert.That(boundCamera, Is.SameAs(camera), state);
            Assert.That(Read<Rigidbody2D>(motor, "_body") ?? motor.GetComponent<Rigidbody2D>(), Is.SameAs(_body), state);
            Assert.That(Read<Rigidbody2D>(point, "_player"), Is.SameAs(_body), state);
            Assert.That(Read<PlatformerStoryPoint[]>(controls, "_tapTargets"), Does.Contain(point), state);
            Assert.That(_owner.CanProcessPlatformerStory, Is.True, state);
            Assert.That(distance, Is.LessThanOrEqualTo(Read<float>(point, "_interactionDistance")), state);
            Assert.That(contains, Is.True, state);
            Assert.That(target, Is.SameAs(point), state);
            if (!held) return;
            var gestures = (IDictionary)Read<object>(controls, "_gestures");
            Assert.That(gestures.Contains(pointer.pointerId), Is.True, state + "; missing press gesture");
            object gesture = gestures[pointer.pointerId];
            Assert.That(gesture.GetType().GetField("Target").GetValue(gesture), Is.SameAs(point), state);
            Assert.That((bool)gesture.GetType().GetField("Swiped").GetValue(gesture), Is.False, state);
            float elapsed = Time.unscaledTime - (float)gesture.GetType().GetField("Started").GetValue(gesture);
            Assert.That(elapsed, Is.LessThan(Read<float>(controls, "_holdSeconds")), state + "; press duration=" + elapsed);
        }

        private static IEnumerator AssertIdleDiscovery(PlatformerDiscoveryMotion motion, string context, Camera camera)
        {
            float oldCycle = Read<float>(motion, "_idleCycle");
            Set(motion, "_idleCycle", 3f);
            motion.CancelReaction();
            var artwork = Read<Transform>(motion, "_artwork");
            var eyes = Read<SpriteRenderer[]>(motion, "_eyes");
            Vector3 position = artwork.localPosition;
            float maximum = 0f, minimum = 1f;
            bool moved = false, captured = false;
            try
            {
                float deadline = Time.realtimeSinceStartup + 3.15f;
                while (Time.realtimeSinceStartup < deadline)
                {
                    maximum = Mathf.Max(maximum, eyes.Max(eye => eye.color.a));
                    minimum = Mathf.Min(minimum, eyes.Min(eye => eye.color.a));
                    moved |= Vector3.Distance(position, artwork.localPosition) > .001f;
                    if (!captured && eyes.All(eye => eye.color.a < .03f))
                    { Capture(camera, context + "-legendary-idle-concealed"); captured = true; }
                    Assert.That(motion.IsPlaying, Is.False, context + " ambient trembling does not start an encounter reaction.");
                    yield return null;
                }
                Assert.That(moved, Is.True, context + " idle has natural motion.");
                Assert.That(maximum, Is.GreaterThan(.55f), context + " occasional stronger trembling exposes the eyes.");
                Assert.That(minimum, Is.LessThan(.05f), context + " the idle eyes blink and disappear back inside.");
            }
            finally { Set(motion, "_idleCycle", oldCycle); motion.CancelReaction(); }
        }

        private static void Capture(Camera camera, string name)
        {
            string directory = Environment.GetEnvironmentVariable("AEVARETH_DISCOVERY_CAPTURE_DIR");
            if (string.IsNullOrWhiteSpace(directory)) return;
            Directory.CreateDirectory(directory);
            var target = new RenderTexture(540, 960, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            float previousAspect = camera.aspect;
            float previousOrthographicSize = camera.orthographicSize;
            Vector3 previousCameraPosition = camera.transform.position;
            Quaternion previousCameraRotation = camera.transform.rotation;
            Matrix4x4 previousProjection = camera.projectionMatrix;
            Texture2D capture = null;
            try
            {
                target.Create(); camera.targetTexture = target; camera.aspect = 9f / 16f;
                camera.GetComponent<PlatformerCamera>()?.SnapToTarget();
                Canvas.ForceUpdateCanvases();
                if (GraphicsSettings.currentRenderPipeline == null) camera.Render();
                else RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                capture = new Texture2D(540, 960, TextureFormat.RGBA32, false);
                capture.ReadPixels(new Rect(0, 0, 540, 960), 0, 0); capture.Apply();
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), capture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous; camera.targetTexture = previousTarget; camera.aspect = previousAspect;
                camera.orthographicSize = previousOrthographicSize;
                camera.transform.SetPositionAndRotation(previousCameraPosition, previousCameraRotation);
                if (camera.projectionMatrix != previousProjection) camera.projectionMatrix = previousProjection;
                if (capture != null) Object.Destroy(capture);
                target.Release(); Object.Destroy(target);
            }
        }

        private void CloseWorld()
        {
            if (_listener != null) _listener.enabled = false;
            if (_view != null) _view.gameObject.SetActive(false);
            if (_ownerObject != null) Object.Destroy(_ownerObject);
            if (_map != null) Object.Destroy(_map);
            if (_hero != null) Object.Destroy(_hero);
            if (_legendary != null) Object.Destroy(_legendary);
            _view = null; _ownerObject = null; _map = null; _hero = _legendary = null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            CloseWorld();
            if (_scene.IsValid() && _scene.isLoaded) yield return SceneManager.UnloadSceneAsync(_scene);
            if (_eventsObject != null) Object.Destroy(_eventsObject);
            if (_listener != null) Object.Destroy(_listener.gameObject);
            AevarethUiPreferences.ReducedMotion = _oldMotion;
            AevarethUiPreferences.ReducedFlash = _oldFlash;
            AevarethUiPreferences.Muted = _oldMute;
            if (!string.IsNullOrEmpty(_folder) && Directory.Exists(_folder))
            {
                string parent = Path.GetFullPath(Path.Combine(JourneySavePaths.DirectoryPath, "ElementalDiscoveries")) + Path.DirectorySeparatorChar;
                Assert.That(Path.GetFullPath(_folder).StartsWith(parent, StringComparison.OrdinalIgnoreCase), Is.True);
                Directory.Delete(_folder, true);
            }
        }

        private static T Read<T>(object target, string field) => (T)target.GetType().GetField(field, Private).GetValue(target);
        private static void Set(object target, string field, object value) => target.GetType().GetField(field, Private).SetValue(target, value);
    }
}
#endif
