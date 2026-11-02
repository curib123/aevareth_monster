using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using Aevareth.Editor;
using UnityEditor;
using UnityEngine.UI;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillCinematicProfileTests
    {
        // A camera envelope that begins before the phase or survives reset would break these contracts.
        [Test] public void CameraAndImpactAreNeutralAtEndpointsAndNeverHitBeforeContact()
        {
            foreach (var skill in BattleSkills.All)
            {
                var profile = SkillCinematicProfiles.For(skill);
                foreach (float time in new[] { -1f, 0f, 1f, 2f, float.NaN, float.PositiveInfinity })
                {
                    var frame = profile.Sample(time, false, true, false, false);
                    Assert.That(frame.Zoom, Is.EqualTo(1f), skill.Id);
                    Assert.That(frame.Pan, Is.EqualTo(Vector2.zero), skill.Id);
                    Assert.That(frame.Tilt, Is.Zero, skill.Id);
                    Assert.That(frame.CutInAlpha, Is.Zero, skill.Id);
                }
                Assert.That(profile.Sample(.52999f, false, true, false, false).Impact, Is.Zero, skill.Id);
                Assert.That(profile.Sample(.53f, false, true, false, false).Impact, Is.GreaterThan(0), skill.Id);
                Assert.That(profile.Sample(.53f, false, true, false, false).CutInAlpha, Is.Zero, skill.Id);
            }
        }

        [Test] public void AccessibilityKeepsACalmReadableCutInWithoutCameraOrActorMotion()
        {
            foreach (var skill in BattleSkills.All)
            {
                var profile = SkillCinematicProfiles.For(skill);
                var quiet = profile.Sample(.2f, true, true, true, true);
                Assert.That(quiet.Zoom, Is.EqualTo(1));
                Assert.That(quiet.Pan, Is.EqualTo(Vector2.zero));
                Assert.That(quiet.Tilt, Is.Zero);
                Assert.That(quiet.Windup, Is.Zero);
                Assert.That(quiet.CutInOffset, Is.Zero);
                Assert.That(quiet.CutInAlpha, Is.InRange(.1f, .46f));
                Assert.That(profile.Sample(.55f, true, true, true, true).Impact, Is.Zero);
            }
        }

        [Test] public void AuthoredImpactAddsABoundedStageZoomOnlyAtContactAndThenRecovers()
        {
            foreach (var skill in BattleSkills.All)
            {
                var profile = SkillCinematicProfiles.For(skill);
                float impact = profile.Impact;
                var before = profile.Sample(.529f, false, false, false, false);
                var contact = profile.Sample(.53f, false, false, false, false);
                var recovered = profile.Sample(.8f, false, false, false, false);
                profile.Impact = 0f;
                Assert.That(profile.Sample(.529f, false, false, false, false).Zoom,
                    Is.EqualTo(before.Zoom).Within(.000001f), skill.Id);
                if (impact > 0f && profile.Zoom > 0f)
                    Assert.That(contact.Zoom, Is.GreaterThan(profile.Sample(.53f, false, false, false, false).Zoom), skill.Id);
                Assert.That(profile.Sample(.8f, false, false, false, false).Zoom,
                    Is.EqualTo(recovered.Zoom).Within(.000001f), skill.Id);
                Assert.That(contact.Zoom, Is.LessThanOrEqualTo(1.06501f), skill.Id);
                Assert.That(profile.Sample(.53f, false, true, true, false).Zoom, Is.EqualTo(1f), skill.Id);
            }
        }

        [Test] public void InvalidSerializedTuningCannotPoisonTransformsAndReauthoringPreservesArtistEdits()
        {
            var root = new GameObject("Editable cinematic", typeof(RectTransform), typeof(BattleSkillPresentation));
            try
            {
                var presentation = root.GetComponent<BattleSkillPresentation>();
                var skill = BattleSkills.All[0];
                SkillCinematicAuthoring.ConfigurePrefab(presentation, skill);
                var profile = presentation.CinematicProfile;
                profile.Zoom = .0123f; profile.Title = "Artist revision";
                SkillCinematicAuthoring.ConfigurePrefab(presentation, skill);
                Assert.That(presentation.CinematicProfile, Is.SameAs(profile));
                Assert.That(profile.Zoom, Is.EqualTo(.0123f));
                Assert.That(profile.Title, Is.EqualTo("Artist revision"));
                Assert.That(root.GetComponentsInChildren<SkillCinematicCutIn>(true).Length, Is.EqualTo(1));
                profile.Zoom = float.NaN; profile.Pan = new Vector2(float.PositiveInfinity, float.NaN);
                profile.Tilt = float.NegativeInfinity; profile.ImpactRecovery = float.NaN;
                profile.AnticipationEase = float.NaN; profile.RecoveryStart = float.NaN;
                profile.CutInOpacity = float.PositiveInfinity; profile.CutInTravel = float.NaN;
                foreach (float time in new[] { .1f, .3f, .53f, .7f, .99f })
                {
                    var frame = profile.Sample(time, false, true, false, false);
                    foreach (float value in new[] { frame.Zoom, frame.Pan.x, frame.Pan.y, frame.Tilt, frame.Impact, frame.CutInAlpha, frame.CutInOffset })
                        Assert.That(float.IsNaN(value) || float.IsInfinity(value), Is.False);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test] public void ReauthoringRetainsArtistTypographyArtworkAndRootLayout()
        {
            var root = new GameObject("Artist cinematic", typeof(RectTransform), typeof(BattleSkillPresentation));
            var texture = new Texture2D(8, 8);
            var alternateArt = Sprite.Create(texture, new Rect(0, 0, 8, 8), Vector2.one * .5f);
            try
            {
                var presentation = root.GetComponent<BattleSkillPresentation>();
                SkillCinematicAuthoring.ConfigurePrefab(presentation, BattleSkills.All[0]);
                var cutIn = presentation.CinematicCutIn;
                var title = cutIn.transform.Find("Skill name").GetComponent<Text>();
                var art = cutIn.transform.Find("Skill artwork").GetComponent<Image>();
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                title.font = font; title.fontSize = 27; title.fontStyle = FontStyle.Italic;
                title.resizeTextForBestFit = false; title.resizeTextMinSize = 19; title.resizeTextMaxSize = 29;
                title.alignment = TextAnchor.MiddleLeft; title.text = "Hand lettered label";
                title.rectTransform.anchoredPosition = new Vector2(17, 23); title.rectTransform.sizeDelta = new Vector2(211, 87);
                art.sprite = alternateArt; art.preserveAspect = false;
                art.rectTransform.anchoredPosition = new Vector2(87, 43); art.rectTransform.sizeDelta = new Vector2(77, 63);
                var rect = cutIn.rectTransform;
                rect.anchorMin = new Vector2(.1f, .2f); rect.anchorMax = new Vector2(.9f, .85f);
                rect.pivot = new Vector2(.3f, .4f); rect.offsetMin = new Vector2(7, 13); rect.offsetMax = new Vector2(-11, -17);
                rect.localScale = new Vector3(.94f, .97f, 1); rect.localRotation = Quaternion.Euler(0, 0, .3f);
                string layout = JsonUtility.ToJson(new LayoutSnapshot(rect));
                SkillCinematicAuthoring.ConfigurePrefab(presentation, BattleSkills.All[0]);
                Assert.That(JsonUtility.ToJson(new LayoutSnapshot(rect)), Is.EqualTo(layout));
                Assert.That(title.font, Is.SameAs(font)); Assert.That(title.fontSize, Is.EqualTo(27));
                Assert.That(title.fontStyle, Is.EqualTo(FontStyle.Italic)); Assert.That(title.resizeTextForBestFit, Is.False);
                Assert.That(title.resizeTextMinSize, Is.EqualTo(19)); Assert.That(title.resizeTextMaxSize, Is.EqualTo(29));
                Assert.That(title.alignment, Is.EqualTo(TextAnchor.MiddleLeft)); Assert.That(title.text, Is.EqualTo("Hand lettered label"));
                Assert.That(title.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(17, 23)));
                Assert.That(title.rectTransform.sizeDelta, Is.EqualTo(new Vector2(211, 87)));
                Assert.That(art.sprite, Is.SameAs(alternateArt)); Assert.That(art.preserveAspect, Is.False);
                Assert.That(art.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(87, 43)));
                Assert.That(art.rectTransform.sizeDelta, Is.EqualTo(new Vector2(77, 63)));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); UnityEngine.Object.DestroyImmediate(alternateArt); UnityEngine.Object.DestroyImmediate(texture); }
        }
        [Serializable] private struct LayoutSnapshot
        {
            public Vector2 Min, Max, Pivot, OffsetMin, OffsetMax;
            public Vector3 Scale;
            public Quaternion Rotation;
            public LayoutSnapshot(RectTransform rect) { Min = rect.anchorMin; Max = rect.anchorMax; Pivot = rect.pivot; OffsetMin = rect.offsetMin; OffsetMax = rect.offsetMax; Scale = rect.localScale; Rotation = rect.localRotation; }
        }

        [Test] public void ReducedFlashCapsLegacySigilAndGraphicWithoutRequiringReducedMotion()
        {
            string key = AevarethUiPreferences.ReducedFlashKey;
            bool hadPreference = PlayerPrefs.HasKey(key); int preference = PlayerPrefs.GetInt(key);
            var root = new GameObject("Legacy quiet presentation", typeof(RectTransform), typeof(BattleSkillPresentation), typeof(BattleSkillGraphic));
            var sigilObject = new GameObject("Legacy sigil", typeof(RectTransform), typeof(Image));
            try
            {
                sigilObject.transform.SetParent(root.transform, false);
                var presentation = root.GetComponent<BattleSkillPresentation>(); var graphic = root.GetComponent<BattleSkillGraphic>(); var sigil = sigilObject.GetComponent<Image>();
                presentation.Configure(BattleSkills.All[0], graphic, sigil, null, null, null, null, 1f);
                PlayerPrefs.SetInt(key, 0);
                presentation.Sample(Vector2.zero, Vector2.one * 100, presentation.LocalTime(.15f), false, false);
                float normalSigil = sigil.color.a;
                PlayerPrefs.SetInt(key, 1);
                presentation.Sample(Vector2.zero, Vector2.one * 100, presentation.LocalTime(.15f), false, false);
                Assert.That(sigil.color.a, Is.LessThan(normalSigil));
                Assert.That(sigil.color.a, Is.LessThanOrEqualTo(.24f));
                Assert.That(graphic.canvasRenderer.GetAlpha(), Is.LessThanOrEqualTo(.3f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                if (hadPreference) PlayerPrefs.SetInt(key, preference); else PlayerPrefs.DeleteKey(key);
            }
        }

        [Test] public void SamplingCanSeekBackwardWithoutStateOrGameplayRandomness()
        {
            var profile = SkillCinematicProfiles.For(BattleSkills.All[0]);
            var random = UnityEngine.Random.state;
            var before = profile.Sample(.21f, false, false, false, false);
            profile.Sample(.9f, true, true, false, false);
            var after = profile.Sample(.21f, false, false, false, false);
            Assert.That(after.Pan, Is.EqualTo(before.Pan));
            Assert.That(after.Zoom, Is.EqualTo(before.Zoom));
            Assert.That(after.CutInAlpha, Is.EqualTo(before.CutInAlpha));
            Assert.That(JsonUtility.ToJson(UnityEngine.Random.state), Is.EqualTo(JsonUtility.ToJson(random)));
        }

        [Test] public void AuthoredCameraFollowsReleaseAndMirrorsWithoutMovingForReducedMotion()
        {
            int following = 0;
            foreach (var skill in BattleSkills.All)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(ElementalSkillAssetBuilder.PrefabRoot + "/" + skill.Id + ".prefab");
                var profile = prefab.CinematicProfile;
                var early = profile.Sample(.29f, false, false, false, false);
                var later = profile.Sample(.51f, false, false, false, false);
                var enemy = profile.Sample(.51f, true, false, false, false);
                Assert.That(enemy.Pan.x, Is.EqualTo(-later.Pan.x).Within(.0001f), skill.Id);
                Assert.That(enemy.Pan.y, Is.EqualTo(later.Pan.y).Within(.0001f), skill.Id);
                if (Mathf.Abs(early.Pan.x) > .1f)
                {
                    Assert.That(Mathf.Abs(later.Pan.x), Is.LessThan(Mathf.Abs(early.Pan.x)), skill.Id);
                    following++;
                }
                var quiet = profile.Sample(.29f, false, false, true, true);
                Assert.That(quiet.Pan, Is.EqualTo(Vector2.zero));
                Assert.That(quiet.CutInFlow, Is.Zero);
            }
            Assert.That(following, Is.GreaterThan(100), "Existing authored profiles should visibly follow the release.");
        }

        [Test] public void CutInSideStreaksMoveAndRemainStillWithReducedMotion()
        {
            var root = new GameObject("Cinematic streaks", typeof(RectTransform), typeof(Canvas), typeof(BattleSkillPresentation));
            var mesh = new Mesh();
            try
            {
                ((RectTransform)root.transform).sizeDelta = new Vector2(1080, 1920);
                var presentation = root.GetComponent<BattleSkillPresentation>();
                SkillCinematicAuthoring.ConfigurePrefab(presentation, BattleSkills.All[0]);
                var cutIn = presentation.CinematicCutIn;
                presentation.CinematicProfile.CutInTravel = 0f; // Observe the streaks rather than the ribbon slide.
                var populate = typeof(SkillCinematicCutIn).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(VertexHelper) }, null);
                Vector3[] Capture(float time, bool reduced)
                {
                    cutIn.Sample(time, reduced, false);
                    using (var vertices = new VertexHelper()) { populate.Invoke(cutIn, new object[] { vertices }); vertices.FillMesh(mesh); }
                    return mesh.vertices;
                }
                var first = Capture(.14f, false); var second = Capture(.25f, false);
                Assert.That(first.Length, Is.EqualTo(second.Length));
                Assert.That(first.Where((point, i) => Vector3.Distance(point, second[i]) > .1f).Any(), Is.True,
                    "The side accents should move during the cast.");
                var quietFirst = Capture(.14f, true); var quietSecond = Capture(.25f, true);
                Assert.That(quietFirst, Is.EqualTo(quietSecond), "Reduced motion keeps the authored cut-in still.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); UnityEngine.Object.DestroyImmediate(mesh); }
        }

        [Test] public void AuthoredPrefabsCarryProfilesAndKeepTheMonsterReferenceTransient()
        {
            foreach (var skill in BattleSkills.All)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(ElementalSkillAssetBuilder.PrefabRoot + "/" + skill.Id + ".prefab");
                Assert.That(prefab.CinematicProfile, Is.Not.Null, skill.Id);
                Assert.That(prefab.CinematicProfile.DesignKey, Does.StartWith(skill.Id + "/"));
                Assert.That(prefab.CinematicCutIn.CasterPortrait.sprite, Is.Null, "A shared skill must not depend on one monster.");
                Assert.That(prefab.CinematicCutIn.raycastTarget, Is.False);
            }
        }

        [Test] public void StandaloneCutInKeepsBothDirectionsInsideStageAndReleasesCasterOnDisable()
        {
            var root = new GameObject("Independent cinematic", typeof(RectTransform), typeof(Canvas), typeof(BattleSkillPresentation));
            var receiver = new GameObject("Arbitrary caster", typeof(RectTransform), typeof(Image));
            var texture = new Texture2D(8, 8);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 8, 8), Vector2.one * .5f);
            var mesh = new Mesh();
            try
            {
                ((RectTransform)root.transform).sizeDelta = new Vector2(1080, 1920);
                Image caster = receiver.GetComponent<Image>(); caster.sprite = sprite;
                var presentation = root.GetComponent<BattleSkillPresentation>();
                SkillCinematicAuthoring.ConfigurePrefab(presentation, BattleSkills.All[0]);
                var cutIn = presentation.CinematicCutIn;
                var populate = typeof(SkillCinematicCutIn).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(VertexHelper) }, null);
                foreach (bool enemy in new[] { false, true })
                {
                    cutIn.BeginCast(caster, enemy);
                    cutIn.Sample(.2f, false, false);
                    Assert.That(cutIn.CasterPortrait.sprite, Is.SameAs(sprite));
                    using (var vertices = new VertexHelper())
                    {
                        populate.Invoke(cutIn, new object[] { vertices });
                        Assert.That(vertices.currentVertCount, Is.InRange(1, SkillCinematicCutIn.MaximumVertices));
                        vertices.FillMesh(mesh);
                    }
                    foreach (Vector3 local in mesh.vertices)
                    {
                        Vector2 logical = (Vector2)local - cutIn.rectTransform.rect.min;
                        Assert.That(SkillCinematicCutIn.LogicalBounds.Contains(logical), Is.True, logical.ToString());
                    }
                    cutIn.gameObject.SetActive(false);
                    Assert.That(cutIn.Opacity, Is.Zero);
                    Assert.That(cutIn.CasterPortrait.sprite, Is.Null);
                    Assert.That(cutIn.CasterPortrait.color.a, Is.Zero);
                    cutIn.gameObject.SetActive(true);
                    Assert.That(cutIn.Opacity, Is.Zero);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root); UnityEngine.Object.DestroyImmediate(receiver);
                UnityEngine.Object.DestroyImmediate(sprite); UnityEngine.Object.DestroyImmediate(texture); UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        [Test] public void EverySkillHasAnEditableDistinctProfileInsideStageBudgets()
        {
            var profiles = BattleSkills.All.Select(SkillCinematicProfiles.For).ToArray();
            Assert.That(profiles.Select(p => p.DesignKey).Distinct().Count(), Is.EqualTo(120));
            foreach (var profile in profiles)
                for (int sample = 0; sample <= 100; sample++)
                {
                    var frame = profile.Sample(sample / 100f, false, true, false, false);
                    Assert.That(frame.Zoom, Is.InRange(1f, 1.07f));
                    Assert.That(frame.Pan.magnitude, Is.LessThanOrEqualTo(24));
                    Assert.That(Mathf.Abs(frame.Tilt), Is.LessThanOrEqualTo(1.1f));
                    Assert.That(frame.CutInAlpha, Is.InRange(0, .74f));
                }
        }
    }
}
