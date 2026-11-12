using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed class WorldSceneBackdropPlayTests
    {
        private GameObject _loading;

        [TearDown]
        public void TearDown()
        {
            AevarethUiPreferences.ReducedMotion = false;
            if (_loading != null) Object.Destroy(_loading);
        }

        private WorldSceneBackdrop Open()
        {
            var prefab = Resources.Load<GameObject>("Aevareth/UI/GildedLoading");
            Assert.That(prefab, Is.Not.Null);
            _loading = Object.Instantiate(prefab);
            var backdrop = _loading.GetComponentInChildren<WorldSceneBackdrop>(true);
            Assert.That(backdrop, Is.Not.Null, "The loading screen carries the dynamic backdrop.");
            return backdrop;
        }

        [UnityTest]
        public IEnumerator ScenesChangeShowEveryWorldOnceBeforeAnyRepeatAndPlaceTheirOwnCharacters()
        {
            var backdrop = Open();
            backdrop.SecondsPerScene = .5f; backdrop.FadeSeconds = .1f;
            var catalog = backdrop.Catalog;
            var seen = new List<string> { backdrop.CurrentSceneId };
            float deadline = Time.realtimeSinceStartup + 40f;
            while (seen.Count < catalog.Entries.Length + 2 && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                var entry = catalog.Entries[catalog.IndexOf(backdrop.CurrentSceneId)];
                if (entry.HideCharacters)
                {
                    Assert.That(backdrop.CurrentNpc, Is.Null, entry.WorldId); Assert.That(backdrop.CurrentMonster, Is.Null, entry.WorldId);
                }
                else
                {
                    Assert.That(entry.Npcs, Does.Contain(backdrop.CurrentNpc), entry.WorldId + " shows its own NPC.");
                    Assert.That(entry.Monsters.SelectMany(shot => shot.Stages), Does.Contain(backdrop.CurrentMonster),
                        entry.WorldId + " shows one of its own monster stages.");
                }
                if (backdrop.CurrentSceneId != seen[seen.Count - 1]) seen.Add(backdrop.CurrentSceneId);
            }
            Assert.That(seen.Count, Is.GreaterThanOrEqualTo(catalog.Entries.Length + 2), "The scene keeps changing.");
            Assert.That(seen.Take(catalog.Entries.Length).Distinct().Count(), Is.EqualTo(catalog.Entries.Length),
                "Every scene appears once before any repeats.");
            for (int i = 1; i < seen.Count; i++) Assert.That(seen[i], Is.Not.EqualTo(seen[i - 1]));
        }

        [UnityTest]
        public IEnumerator BackgroundAlwaysCoversTheWholeScreenThroughoutItsDrift()
        {
            var backdrop = Open();
            backdrop.SecondsPerScene = .6f; backdrop.FadeSeconds = .2f;
            var canvasRect = (RectTransform)_loading.GetComponentInChildren<Canvas>(true).rootCanvas.transform;
            var canvasCorners = new Vector3[4]; var corners = new Vector3[4];
            int checkedFrames = 0;
            float until = Time.realtimeSinceStartup + 9f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                canvasRect.GetWorldCorners(canvasCorners);
                foreach (var background in backdrop.GetComponentsInChildren<Image>(true).Where(image => image.name == "Background" && image.enabled && image.canvasRenderer.GetInheritedAlpha() > 0f))
                {
                    background.rectTransform.GetWorldCorners(corners);
                    string where = backdrop.CurrentSceneId + " frame " + checkedFrames;
                    Assert.That(corners[0].x, Is.LessThanOrEqualTo(canvasCorners[0].x + .01f), "West edge covered: " + where);
                    Assert.That(corners[0].y, Is.LessThanOrEqualTo(canvasCorners[0].y + .01f), "South edge covered: " + where);
                    Assert.That(corners[2].x, Is.GreaterThanOrEqualTo(canvasCorners[2].x - .01f), "East edge covered: " + where);
                    Assert.That(corners[2].y, Is.GreaterThanOrEqualTo(canvasCorners[2].y - .01f), "North edge covered: " + where);
                    checkedFrames++;
                }
            }
            Assert.That(checkedFrames, Is.GreaterThan(30));
        }

        [UnityTest]
        public IEnumerator ReducedMotionKeepsTheSceneStillWhileItStillChanges()
        {
            AevarethUiPreferences.ReducedMotion = true;
            var backdrop = Open();
            backdrop.SecondsPerScene = .6f; backdrop.FadeSeconds = 1f;
            yield return new WaitForSecondsRealtime(.4f);
            foreach (var zoom in backdrop.GetComponentsInChildren<RectTransform>(true).Where(rect => rect.name == "Zoom"))
            {
                Assert.That(zoom.localScale.x, Is.EqualTo(1f).Within(.0001f), "No slow push-in under reduced motion.");
                Assert.That(zoom.anchoredPosition, Is.EqualTo(Vector2.zero), "No pan under reduced motion.");
            }
            string first = backdrop.CurrentSceneId;
            yield return new WaitForSecondsRealtime(1.6f);
            Assert.That(backdrop.CurrentSceneId, Is.Not.EqualTo(first), "The scene still changes, with a short fade.");
        }
    }
}
