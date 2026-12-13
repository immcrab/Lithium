using Lithium.Metrics;
using Lithium.Optimizations;
using Lithium.UI;
using UnityEngine;

namespace Lithium
{
    internal sealed class LithiumRuntime : MonoBehaviour
    {
        private const float SyncSeconds = 1f;

        private LithiumConfig config;
        private OptimizationManager optimizations;
        private LithiumWindow window;
        private float nextSync;

        public void Initialize(LithiumConfig config, OptimizationManager optimizations)
        {
            this.config = config;
            this.optimizations = optimizations;

            var profiler = new FrameProfiler();
            var gpu = new GpuTimer();
            window = gameObject.AddComponent<LithiumWindow>();
            window.Initialize(config, optimizations, profiler, gpu, new SystemMetrics(), new ComparisonRunner(optimizations, profiler, gpu));
            window.enabled = false;

            config.Changed += optimizations.Sync;
            optimizations.Sync();
        }

        private void Update()
        {
            if (config.MenuKey.Value.IsDown())
                window.enabled = !window.enabled;

            if (Time.unscaledTime < nextSync)
                return;

            nextSync = Time.unscaledTime + SyncSeconds;
            optimizations.Sync();
        }

        private void OnDestroy()
        {
            config.Changed -= optimizations.Sync;
            optimizations.RevertAll();
        }
    }
}
