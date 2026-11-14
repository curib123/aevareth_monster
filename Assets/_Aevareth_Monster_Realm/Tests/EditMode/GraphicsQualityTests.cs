using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class GraphicsQualityTests
    {
        private static GraphicsDeviceInfo Info(int ram, string gpu, bool vulkan = true) => new GraphicsDeviceInfo
        {
            GpuName = gpu, SystemMemoryMb = ram, ProcessorCount = 8, ProcessorMhz = 2800, ScreenPixels = 2_000_000,
            Vulkan = vulkan, ComputeShaders = true, MaxTextureSize = 16384, GraphicsMemoryMb = 4000,
        };

        private static bool Run(GraphicsGovernor g, float frame, float seconds, bool locked = false)
        {
            bool changed = false;
            for (float t = 0; t < seconds; t += frame) changed |= g.Sample(frame, locked);
            return changed;
        }

        [Test]
        public void PresetsFollowTheSpecification()
        {
            var s = GraphicsPreset.For(GraphicsTier.Smooth);
            var m = GraphicsPreset.For(GraphicsTier.Medium);
            var h = GraphicsPreset.For(GraphicsTier.High);
            Assert.That(s.RenderScale, Is.InRange(.7f, .8f)); Assert.AreEqual(30, s.TargetFps); Assert.AreEqual(0f, s.Distortion);
            Assert.That(m.RenderScale, Is.InRange(.85f, .9f)); Assert.AreEqual(60, m.TargetFps);
            Assert.AreEqual(1f, h.RenderScale); Assert.AreEqual(1f, h.ParticleDensity);
            Assert.Less(s.ParticleDensity, m.ParticleDensity); Assert.Less(m.ParticleDensity, h.ParticleDensity);
        }

        [Test]
        public void CapabilityIsConservativeWhenWeakOrUnknown()
        {
            Assert.AreEqual(GraphicsTier.Smooth, GraphicsCapability.Ceiling(default));
            Assert.AreEqual(GraphicsTier.Smooth, GraphicsCapability.Ceiling(Info(2500, "Mali-T830", false)));
            Assert.AreEqual(GraphicsTier.High, GraphicsCapability.Ceiling(Info(12000, "Adreno (TM) 740")));
            Assert.AreNotEqual(GraphicsTier.High, GraphicsCapability.Ceiling(Info(3000, "Adreno (TM) 610")));
        }

        [Test]
        public void ShortSpikesNeverChangeQuality()
        {
            var g = new GraphicsGovernor(GraphicsTier.High, GraphicsTier.High);
            Run(g, 1f / 60f, 2f);
            Assert.IsFalse(g.Sample(.2f, false));
            Assert.IsFalse(g.Sample(.5f, false));
            Assert.IsFalse(Run(g, 1f / 60f, 10f));
            Assert.AreEqual(GraphicsTier.High, g.Tier);
        }

        [Test]
        public void SustainedSlowdownStepsDownOneTierAndHonoursCooldown()
        {
            var g = new GraphicsGovernor(GraphicsTier.High, GraphicsTier.High);
            Assert.IsTrue(Run(g, 1f / 30f, 7f));
            Assert.AreEqual(GraphicsTier.Medium, g.Tier);
            Assert.IsFalse(Run(g, 1f / 30f, 5f), "cooldown prevents an immediate second drop");
        }

        [Test]
        public void CriticalSequencesDeferChanges()
        {
            var g = new GraphicsGovernor(GraphicsTier.High, GraphicsTier.High);
            Assert.IsFalse(Run(g, 1f / 20f, 30f, locked: true));
            Assert.AreEqual(GraphicsTier.High, g.Tier);
        }

        [Test]
        public void FailedStepUpLowersTheCeilingForTheSession()
        {
            var g = new GraphicsGovernor(GraphicsTier.Medium, GraphicsTier.High);
            Assert.IsTrue(Run(g, 1f / 120f, 19f));
            Assert.AreEqual(GraphicsTier.High, g.Tier);
            Assert.IsTrue(Run(g, 1f / 30f, 13f));
            Assert.AreEqual(GraphicsTier.Medium, g.Tier);
            Assert.AreEqual(GraphicsTier.Medium, g.Ceiling);
            Assert.IsFalse(Run(g, 1f / 120f, 200f));
            Assert.AreEqual(GraphicsTier.Medium, g.Tier);
        }

        [Test]
        public void PreferencesDefaultToAutoAndPersist()
        {
            PlayerPrefs.DeleteKey(AevarethUiPreferences.GraphicsModeKey);
            PlayerPrefs.DeleteKey(AevarethUiPreferences.FpsLimitKey);
            Assert.AreEqual(GraphicsQualityMode.Auto, AevarethUiPreferences.GraphicsMode);
            Assert.AreEqual(0, AevarethUiPreferences.FpsLimit);
            AevarethUiPreferences.GraphicsMode = GraphicsQualityMode.Medium;
            AevarethUiPreferences.FpsLimit = 60;
            Assert.AreEqual(GraphicsQualityMode.Medium, AevarethUiPreferences.GraphicsMode);
            Assert.AreEqual(60, AevarethUiPreferences.FpsLimit);
            PlayerPrefs.SetInt(AevarethUiPreferences.GraphicsModeKey, 99);
            Assert.AreEqual(GraphicsQualityMode.Auto, AevarethUiPreferences.GraphicsMode);
            PlayerPrefs.DeleteKey(AevarethUiPreferences.GraphicsModeKey);
            PlayerPrefs.DeleteKey(AevarethUiPreferences.FpsLimitKey);
        }
    }
}
