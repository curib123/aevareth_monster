using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Authors one reusable hit indicator unit on each persistent Buff's saved status view.</summary>
    public static class SkillBuffHitIndicatorAuthoring
    {
        private const string UnitName = "Buff Hit Indicator Unit";
        private const string WaterBuffId = "water-restoring-current";

        [MenuItem("Tools/Aevareth/Skills/Author Buff Hit Indicators")]
        public static void Author()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Author Buff hit indicators in a closed batch Editor with scoped test storage.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();

            var skills = BattleSkills.All.Where(skill => skill.Kind == SkillKind.Buff &&
                skill.Status != StatusKind.None && skill.DurationHits > 0).ToArray();
            var water = skills.Any(skill => skill.Id == WaterBuffId) ? WaterBuffAuthoring.ImportActivationSprite() : null;
            foreach (var skill in skills)
                AuthorPrefab(skill, skill.Id == WaterBuffId ? water : null);
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_BUFF_HIT_INDICATORS_AUTHORED: " + skills.Length + " persistent Buffs.");
        }

        private static void AuthorPrefab(BattleSkill skill, Sprite waterArtwork)
        {
            string path = SkillPresentationPolishAuthoring.PrefabPath(skill.Id);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var owner = root.GetComponent<BattleSkillPresentation>();
                var status = root.GetComponentInChildren<SkillStatusPresentation>(true);
                if (owner == null || owner.SkillId != skill.Id || status == null ||
                    status.SourceSkillId != skill.Id || status.Status != skill.Status || status.IsShield)
                    throw new InvalidOperationException("The authored Buff status is required for " + skill.Id);

                var loop = status.Artwork?.Loops.FirstOrDefault(track => track?.Image != null &&
                    track.Frames != null && track.Frames.Length > 0 && track.Frames.All(frame => frame != null));
                if (skill.Id == WaterBuffId)
                {
                    var front = status.Aura?.FrontWaterBuff;
                    var rear = status.Aura?.RearWaterBuff;
                    if (waterArtwork == null || rear?.ActivationArtwork == null ||
                        rear.ActivationArtwork.texture != waterArtwork.texture || rear.RibbonArtwork == null ||
                        front?.RibbonArtwork != rear.RibbonArtwork)
                        throw new InvalidOperationException("Restoring Current must retain its supplied activation artwork and both spiral layers.");
                }
                else if (loop == null)
                    throw new InvalidOperationException("The existing Buff loop frames are required for " + skill.Id);

                var frames = waterArtwork != null ? new[] { waterArtwork } : loop.Frames;
                float framesPerSecond = loop?.FramesPerSecond ?? 5f;
                float bob = Mathf.Clamp(loop?.Bob ?? 2f, 0f, 3f);

                var node = status.transform.Find(UnitName);
                var unit = node != null ? node.GetComponent<Image>() : CreateUnit(status.transform);
                if (unit == null)
                    throw new InvalidOperationException("The authored Buff hit unit must be an Image for " + skill.Id);
                unit.sprite = frames[0];
                var shadow = unit.GetComponent<Shadow>();
                if (shadow == null) shadow = unit.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(.025f, .035f, .06f, .85f);
                shadow.effectDistance = new Vector2(2.5f, -2.5f);
                shadow.useGraphicAlpha = true;
                unit.gameObject.SetActive(false);
                var indicators = status.GetComponent<SkillBuffHitIndicators>();
                if (indicators == null) indicators = status.gameObject.AddComponent<SkillBuffHitIndicators>();
                var statusData = new SerializedObject(status);
                Color accent = statusData.FindProperty("_accent").colorValue;
                indicators.Configure(unit, frames, accent, framesPerSecond, bob);
                status.ConfigureBuffIndicators(indicators);
                if (PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                    throw new InvalidOperationException("Could not save the Buff hit indicator for " + skill.Id);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static Image CreateUnit(Transform parent)
        {
            var child = new GameObject(UnitName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            child.layer = LayerMask.NameToLayer("UI");
            child.transform.SetParent(parent, false);
            var image = child.GetComponent<Image>();
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(84f, 84f);
            image.preserveAspect = true;
            image.raycastTarget = false;
            child.SetActive(false);
            return image;
        }
    }
}
