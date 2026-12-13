using Lithium.Core;
using UnityEngine.Rendering.Universal;

namespace Lithium.Optimizations
{
    internal sealed class RenderScale : Optimization
    {
        private readonly LithiumConfig config;
        private readonly UniversalRenderPipelineAsset pipeline;
        private readonly ValueOverride<float> scale;

        public RenderScale(LithiumConfig config, UniversalRenderPipelineAsset pipeline)
        {
            this.config = config;
            this.pipeline = pipeline;
            scale = new ValueOverride<float>(() => pipeline.renderScale, v => pipeline.renderScale = v);
        }

        public override string Id => OptimizationIds.RenderScale;
        public override string Name => "Lower render resolution";
        public override string Description => "Draws the world at a lower resolution. Helps most in VR and on slower graphics cards. Distant detail gets softer.";
        public override string Evidence => "12% less GPU time at 80% and 29% less at 60%, with a simulated headset. Under 3% on desktop at 1080p";

        protected override string ActiveNote => $"The game normally uses 95%. Now {pipeline.renderScale * 100f:0}%.";

        protected override string FindBlocker()
        {
            if (scale.InConflict)
                return "Another mod keeps changing the resolution, so Lithium stepped aside.";
            if (!IsActive && config.RenderScale.Value >= pipeline.renderScale)
                return $"No effect: the game already uses {pipeline.renderScale * 100f:0}%.";
            return null;
        }

        protected override void Apply() => scale.Hold(config.RenderScale.Value);

        protected override void Maintain()
        {
            scale.Maintain();
            if (!scale.InConflict && pipeline.renderScale != config.RenderScale.Value)
                scale.Hold(config.RenderScale.Value);
        }

        protected override void Revert() => scale.Release();

        protected override void Reset() => scale.ForgetConflict();
    }
}
