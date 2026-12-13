using System.Collections.Generic;

namespace Lithium.Core
{
    public enum Preset
    {
        Balanced,
        Performance,
        LowEnd,
        Custom
    }

    public static class OptimizationIds
    {
        public const string HiddenCameras = "HiddenCameras";
        public const string SpectatorCamera = "SpectatorCamera";
        public const string ScreenCopies = "ScreenCopies";
        public const string RenderScale = "RenderScale";
        public const string HalfTextures = "HalfTextures";
        public const string IdleCap = "IdleCap";
        public const string ZonePreRead = "ZonePreRead";

        public static readonly string[] All =
        {
            HiddenCameras, SpectatorCamera, ScreenCopies, RenderScale, HalfTextures, IdleCap, ZonePreRead
        };
    }

    public sealed class PresetDefinition
    {
        public readonly string Summary;
        public readonly HashSet<string> Enabled;
        public readonly float RenderScale;

        private PresetDefinition(string summary, float renderScale, params string[] enabled)
        {
            Summary = summary;
            RenderScale = renderScale;
            Enabled = new HashSet<string>(enabled);
        }

        // null for Custom
        public static PresetDefinition For(Preset preset)
        {
            switch (preset)
            {
                case Preset.Balanced: return Balanced;
                case Preset.Performance: return Performance;
                case Preset.LowEnd: return LowEnd;
                default: return null;
            }
        }

        private static readonly PresetDefinition Balanced = new PresetDefinition(
            "Removes wasted work. The picture stays the same.",
            0.85f,
            OptimizationIds.HiddenCameras, OptimizationIds.IdleCap, OptimizationIds.ZonePreRead);

        private static readonly PresetDefinition Performance = new PresetDefinition(
            "Adds a slightly lower resolution and turns off the VR spectator view.",
            0.85f,
            OptimizationIds.HiddenCameras, OptimizationIds.IdleCap, OptimizationIds.ZonePreRead,
            OptimizationIds.SpectatorCamera, OptimizationIds.ScreenCopies, OptimizationIds.RenderScale);

        // No ZonePreRead, only tested on NVMe and it could fight the game for a slow disk.
        private static readonly PresetDefinition LowEnd = new PresetDefinition(
            "Lowest resolution and half-size textures, for weak or low-memory GPUs.",
            0.7f,
            OptimizationIds.HiddenCameras, OptimizationIds.IdleCap,
            OptimizationIds.SpectatorCamera, OptimizationIds.ScreenCopies, OptimizationIds.RenderScale,
            OptimizationIds.HalfTextures);
    }
}
