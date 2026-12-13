using System.Collections.Generic;
using Lithium.Game;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lithium.Optimizations
{
    internal sealed class OptimizationManager
    {
        private readonly LithiumConfig config;
        private readonly List<Optimization> all = new List<Optimization>();

        public OptimizationManager(LithiumConfig config)
        {
            this.config = config;
            if (Compatibility.Level == Support.Unsupported)
                return;

            var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            all.Add(new HiddenCameras());
            all.Add(new SpectatorCamera());
            all.Add(new ScreenCopies(pipeline));
            all.Add(new RenderScale(config, pipeline));
            all.Add(new HalfTextures());
            all.Add(new IdleCap(config));
            all.Add(new ZonePreRead());
        }

        public IReadOnlyList<Optimization> All => all;

        // used for the "off" half of a comparison
        public bool Suspended { get; set; }

        public int ActiveCount
        {
            get
            {
                int count = 0;
                foreach (var opt in all)
                {
                    if (opt.IsActive)
                        count++;
                }

                return count;
            }
        }

        public void Sync()
        {
            foreach (var opt in all)
                opt.Sync(!Suspended && config.IsEnabled(opt.Id));
        }

        public void RevertAll()
        {
            foreach (var opt in all)
                opt.Sync(false);
        }
    }
}
