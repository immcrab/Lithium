using Lithium.Core;
using UnityEngine.Rendering.Universal;

namespace Lithium.Optimizations
{
    // The game ships with opaque/depth copies off. Some mods turn them on for every camera
    // and never turn them off again.
    internal sealed class ScreenCopies : Optimization
    {
        private readonly UniversalRenderPipelineAsset pipeline;
        private readonly bool usedByGame;
        private readonly ValueOverride<bool> colour;
        private readonly ValueOverride<bool> depth;

        // has to run before other mods touch the pipeline
        public ScreenCopies(UniversalRenderPipelineAsset pipeline)
        {
            this.pipeline = pipeline;
            usedByGame = pipeline.supportsCameraOpaqueTexture || pipeline.supportsCameraDepthTexture;
            colour = new ValueOverride<bool>(() => pipeline.supportsCameraOpaqueTexture, v => pipeline.supportsCameraOpaqueTexture = v);
            depth = new ValueOverride<bool>(() => pipeline.supportsCameraDepthTexture, v => pipeline.supportsCameraDepthTexture = v);
        }

        public override string Id => OptimizationIds.ScreenCopies;
        public override string Name => "Undo screen copies added by mods";
        public override string Description => "Some mods make every camera copy the screen each frame, which the game itself does not do. This restores the game's setting. Effects from those mods, such as see-through water, may look wrong.";
        public override string Evidence => "19% less GPU time with a simulated headset and 7% on desktop, with such a mod installed";

        protected override string FindBlocker()
        {
            if (usedByGame)
                return "The game uses these itself, so they are left alone.";
            if (colour.InConflict || depth.InConflict)
                return "Another mod keeps turning these back on, so Lithium stepped aside.";
            if (!IsActive && !pipeline.supportsCameraOpaqueTexture && !pipeline.supportsCameraDepthTexture)
                return "Not needed: no mod has turned these on.";
            return null;
        }

        protected override void Apply()
        {
            colour.Hold(false);
            depth.Hold(false);
        }

        protected override void Maintain()
        {
            colour.Maintain();
            depth.Maintain();
        }

        protected override void Revert()
        {
            colour.Release();
            depth.Release();
        }

        protected override void Reset()
        {
            colour.ForgetConflict();
            depth.ForgetConflict();
        }
    }
}
