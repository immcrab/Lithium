using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Lithium.Game;
using Unity.Profiling;
using Valve.VR;

namespace Lithium.Metrics
{
    // Unity's GPU counter includes headset wait in VR, so ask SteamVR there.
    internal sealed class GpuTimer : IDisposable
    {
        private ProfilerRecorder recorder;
        private bool steamVrUnavailable;

        public void Start()
        {
            if (!recorder.Valid)
                recorder = ProfilerRecorder.StartNew(ProfilerCategory.Render, "GPU Frame Time");
        }

        public void Dispose()
        {
            if (recorder.Valid)
                recorder.Dispose();
            recorder = default;
        }

        public float? Read()
        {
            if (!GameBridge.IsVr)
                return recorder.Valid && recorder.LastValue > 0 ? recorder.LastValue / 1e6f : (float?)null;

            if (steamVrUnavailable)
                return null;

            try
            {
                return ReadSteamVr();
            }
            catch (Exception e)
            {
                steamVrUnavailable = true;
                Plugin.Log.LogWarning($"SteamVR frame timing is unavailable: {e.Message}");
                return null;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static float? ReadSteamVr()
        {
            CVRCompositor compositor = OpenVR.Compositor;
            if (compositor == null)
                return null;

            var timing = new Compositor_FrameTiming { m_nSize = (uint)Marshal.SizeOf(typeof(Compositor_FrameTiming)) };
            if (!compositor.GetFrameTiming(ref timing, 0))
                return null;

            float ms = timing.m_flPreSubmitGpuMs + timing.m_flPostSubmitGpuMs;
            return ms > 0f ? ms : (float?)null;
        }
    }
}
