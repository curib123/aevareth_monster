using System;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>What the player chose. Auto is the default and lets the device and the governor decide.</summary>
    public enum GraphicsQualityMode { Auto = 0, Smooth = 1, Medium = 2, High = 3 }

    /// <summary>The concrete tier in force. Index matches SkillVfxQualityProfile order (Low, Medium, High).</summary>
    public enum GraphicsTier { Smooth = 0, Medium = 1, High = 2 }

    /// <summary>Tuning for one tier. Gameplay timing, damage and animation length never read these values.</summary>
    public readonly struct GraphicsPreset
    {
        public readonly float RenderScale;
        public readonly int TargetFps;
        public readonly float ParticleDensity;
        public readonly int ParticleDetail;      // 0 essential, 1 enhanced, 2 cinematic
        public readonly int ShaderComplexity;    // 0 low, 1 moderate, 2 full
        public readonly float Bloom;             // 0 off, 1 enhanced
        public readonly float Distortion;        // 0 disabled, 1 enabled
        public readonly float EnvironmentDensity;

        public GraphicsPreset(float scale, int fps, float density, int detail, int shader,
            float bloom, float distortion, float environment)
        {
            RenderScale = scale; TargetFps = fps; ParticleDensity = density; ParticleDetail = detail;
            ShaderComplexity = shader; Bloom = bloom; Distortion = distortion; EnvironmentDensity = environment;
        }

        public static GraphicsPreset For(GraphicsTier tier)
        {
            switch (tier)
            {
                case GraphicsTier.Smooth: return new GraphicsPreset(.75f, 30, .4f, 0, 0, .1f, 0f, .35f);
                case GraphicsTier.Medium: return new GraphicsPreset(.875f, 60, .7f, 1, 1, .5f, .5f, .65f);
                default: return new GraphicsPreset(1f, 60, 1f, 2, 2, 1f, 1f, 1f);
            }
        }
    }

    /// <summary>Inputs for first-launch capability estimation; injectable so it can be tested.</summary>
    public struct GraphicsDeviceInfo
    {
        public string GpuName;
        public int GraphicsMemoryMb;
        public int SystemMemoryMb;
        public int ProcessorCount;
        public int ProcessorMhz;
        public int ScreenPixels;
        public bool Vulkan;
        public bool ComputeShaders;
        public int MaxTextureSize;

        public static GraphicsDeviceInfo Read() => new GraphicsDeviceInfo
        {
            GpuName = SystemInfo.graphicsDeviceName ?? string.Empty,
            GraphicsMemoryMb = SystemInfo.graphicsMemorySize,
            SystemMemoryMb = SystemInfo.systemMemorySize,
            ProcessorCount = SystemInfo.processorCount,
            ProcessorMhz = SystemInfo.processorFrequency,
            ScreenPixels = Screen.width * Screen.height,
            Vulkan = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Vulkan ||
                     SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Metal,
            ComputeShaders = SystemInfo.supportsComputeShaders,
            MaxTextureSize = SystemInfo.maxTextureSize,
        };
    }

    public static class GraphicsCapability
    {
        /// <summary>Highest tier worth trying. Several signals are combined; uncertainty resolves to Smooth.</summary>
        public static GraphicsTier Ceiling(GraphicsDeviceInfo d)
        {
            int score = 0;
            if (d.SystemMemoryMb >= 7000) score += 3; else if (d.SystemMemoryMb >= 5000) score += 2; else if (d.SystemMemoryMb >= 3500) score += 1;
            if (d.ProcessorCount >= 8) score += 1;
            if (d.ProcessorMhz >= 2400) score += 1;
            if (d.Vulkan) score += 1;
            if (d.ComputeShaders) score += 1;
            if (d.MaxTextureSize >= 8192) score += 1;
            if (d.GraphicsMemoryMb >= 3000) score += 1;
            string gpu = (d.GpuName ?? string.Empty).ToLowerInvariant();
            if (gpu.Contains("adreno") && gpu.Contains("7")) score += 2;
            else if (gpu.Contains("mali-g7") || gpu.Contains("immortalis") || gpu.Contains("apple")) score += 2;
            else if (gpu.Contains("adreno") && (gpu.Contains("6") && !gpu.Contains("61") && !gpu.Contains("60"))) score += 1;
            else if (gpu.Contains("powervr") || gpu.Contains("mali-t") || gpu.Contains("mali-g5") || gpu.Contains("adreno (tm) 5")) score -= 1;
            // A very dense screen costs fill rate; a mid device at 1440p+ is held back one step.
            if (d.ScreenPixels > 3_000_000 && score < 9) score -= 1;
            if (score >= 9) return GraphicsTier.High;
            if (score >= 5) return GraphicsTier.Medium;
            return GraphicsTier.Smooth;
        }
    }

    /// <summary>
    /// Sustained-performance governor for Auto. Averages frames in windows, ignores load hitches, needs
    /// consecutive slow windows to step down, long headroom to step up, and a trial period after each step up.
    /// </summary>
    public sealed class GraphicsGovernor
    {
        public const float WindowSeconds = 3f;
        public const float HitchSeconds = .25f;
        public const float DownCooldown = 10f, UpCooldown = 45f;
        public const int DownWindows = 2, UpWindows = 6, TrialWindows = 5;

        public GraphicsTier Tier { get; private set; }
        public GraphicsTier Ceiling { get; private set; }
        private float _sum, _time, _sinceChange = 999f;
        private int _count, _slow, _fast, _trial;

        public GraphicsGovernor(GraphicsTier start, GraphicsTier ceiling) { Tier = start; Ceiling = ceiling; }

        public void ForceTier(GraphicsTier tier) { Tier = tier; Reset(); }
        public void SetCeiling(GraphicsTier ceiling) { Ceiling = ceiling; if (Tier > ceiling) ForceTier(ceiling); }

        private void Reset() { _sum = _time = 0; _count = _slow = _fast = 0; _sinceChange = 0; }

        /// <summary>Feed one unscaled frame time. Returns true when the tier changed. When locked, samples are dropped.</summary>
        public bool Sample(float dt, bool locked)
        {
            if (dt <= 0f || dt > HitchSeconds) return false; // pauses, scene loads and one-off hitches are not sustained load
            _sinceChange += dt;
            if (locked) { _sum = _time = 0; _count = 0; return false; }
            _sum += dt; _time += dt; _count++;
            if (_time < WindowSeconds) return false;
            float avg = _sum / _count;
            _sum = _time = 0; _count = 0;
            float budget = 1f / GraphicsPreset.For(Tier).TargetFps;
            // At a capped 30 FPS the average always equals the budget, so measure headroom against 60.
            if (avg > budget * 1.25f) { _slow++; _fast = 0; }
            else if (Tier != GraphicsTier.Smooth && avg < budget * .85f) { _fast++; _slow = 0; }
            else if (Tier == GraphicsTier.Smooth && avg <= budget * 1.1f) { _fast++; _slow = 0; } // holding the 30 FPS cap: try higher on trial
            else { _slow = 0; _fast = 0; }
            if (_trial > 0) _trial--;

            if (_slow >= DownWindows && Tier > GraphicsTier.Smooth && _sinceChange >= DownCooldown)
            {
                if (_trial > 0) Ceiling = (GraphicsTier)Mathf.Min((int)Ceiling, (int)Tier - 1); // the step up failed; stop trying
                Tier = (GraphicsTier)((int)Tier - 1); Reset(); _trial = 0; return true;
            }
            if (_fast >= UpWindows && Tier < Ceiling && _sinceChange >= UpCooldown)
            {
                Tier = (GraphicsTier)((int)Tier + 1); Reset(); _trial = TrialWindows; return true;
            }
            return false;
        }
    }
}
