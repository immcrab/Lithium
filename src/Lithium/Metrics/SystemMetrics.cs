using System;
using System.Diagnostics;
using Unity.Profiling;
using UnityEngine;

namespace Lithium.Metrics
{
    internal sealed class SystemMetrics : IDisposable
    {
        private const float MegaByte = 1048576f;

        private readonly Process process = Process.GetCurrentProcess();
        private ProfilerRecorder memory;
        private TimeSpan lastCpuTime;
        private float lastSampleTime;
        private long lastHeap;
        private long allocated;

        // % of all threads
        public float? CpuPercent { get; private set; }
        public float? MemoryMb { get; private set; }
        public float ManagedHeapMb { get; private set; }
        public float TextureMb { get; private set; }

        // rough, the real counter isn't in release builds
        public float? GarbageMbPerSecond { get; private set; }

        public void Start()
        {
            memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
            process.Refresh();
            lastCpuTime = process.TotalProcessorTime;
            lastSampleTime = Time.realtimeSinceStartup;
            lastHeap = GC.GetTotalMemory(false);
            allocated = 0;
            CpuPercent = null;
            GarbageMbPerSecond = null;
        }

        public void Dispose()
        {
            if (memory.Valid)
                memory.Dispose();
            memory = default;
        }

        // every frame, otherwise a GC in between hides it
        public void EveryFrame()
        {
            long heap = GC.GetTotalMemory(false);
            if (heap > lastHeap)
                allocated += heap - lastHeap;
            lastHeap = heap;
        }

        public void Sample()
        {
            float now = Time.realtimeSinceStartup;
            float seconds = now - lastSampleTime;
            if (seconds < 0.5f)
                return;

            process.Refresh();
            TimeSpan cpuTime = process.TotalProcessorTime;
            CpuPercent = (float)((cpuTime - lastCpuTime).TotalSeconds / seconds / SystemInfo.processorCount * 100.0);
            GarbageMbPerSecond = allocated / MegaByte / seconds;
            MemoryMb = memory.Valid && memory.LastValue > 0 ? memory.LastValue / MegaByte : (float?)null;
            ManagedHeapMb = lastHeap / MegaByte;
            TextureMb = Texture.currentTextureMemory / MegaByte;

            lastCpuTime = cpuTime;
            lastSampleTime = now;
            allocated = 0;
        }
    }
}
