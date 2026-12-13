using System;
using System.Collections;
using System.Collections.Generic;
using Lithium.Core;
using Lithium.Optimizations;
using UnityEngine;

namespace Lithium.Metrics
{
    // Alternates off/on so GPU warmup doesn't look like a win.
    internal sealed class ComparisonRunner
    {
        private const int Rounds = 6;
        private const int SettleFrames = 25;
        private const float SecondsPerSide = 1.5f;

        private readonly OptimizationManager optimizations;
        private readonly FrameProfiler profiler;
        private readonly GpuTimer gpu;

        public ComparisonRunner(OptimizationManager optimizations, FrameProfiler profiler, GpuTimer gpu)
        {
            this.optimizations = optimizations;
            this.profiler = profiler;
            this.gpu = gpu;
        }

        public bool IsRunning { get; private set; }
        public float Progress { get; private set; }
        public bool HasResult { get; private set; }
        public DateTime FinishedAt { get; private set; }
        public List<string> Compared { get; } = new List<string>();

        public PairedComparison Cpu { get; private set; }
        public PairedComparison Gpu { get; private set; }
        public PairedComparison Fps { get; private set; }

        public IEnumerator Run()
        {
            IsRunning = true;
            HasResult = false;
            Progress = 0f;
            Compared.Clear();
            foreach (var opt in optimizations.All)
            {
                if (opt.IsActive)
                    Compared.Add(opt.Name);
            }

            var cpu = new PairedComparison();
            var gpuTime = new PairedComparison();
            var fps = new PairedComparison();
            for (int round = 0; round < Rounds; round++)
            {
                bool offFirst = round % 2 == 0;
                var off = new Side();
                var on = new Side();
                yield return Measure(offFirst ? off : on, offFirst);
                Progress = (round + 0.5f) / Rounds;
                yield return Measure(offFirst ? on : off, !offFirst);
                Progress = (round + 1f) / Rounds;

                cpu.Add(off.Cpu, on.Cpu);
                gpuTime.Add(off.Gpu, on.Gpu);
                fps.Add(off.Fps, on.Fps);
            }

            Cpu = cpu;
            Gpu = gpuTime;
            Fps = fps;
            FinishedAt = DateTime.Now;
            HasResult = true;
            Stop();
            Plugin.Log.LogInfo($"Comparison ({string.Join(", ", Compared)}): CPU {Describe(cpu, "ms")}; GPU {Describe(gpuTime, "ms")}; FPS {Describe(fps, "")}");
        }

        // also called if the window closes mid-run
        public void Stop()
        {
            IsRunning = false;
            optimizations.Suspended = false;
            optimizations.Sync();
        }

        private static string Describe(PairedComparison result, string unit) =>
            result.Verdict == Verdict.Unavailable
                ? "unavailable"
                : $"{result.Before:0.00}{unit} to {result.After:0.00}{unit} ({result.ChangePercent:+0.0;-0.0}%, {result.Verdict})";

        private IEnumerator Measure(Side side, bool suspended)
        {
            optimizations.Suspended = suspended;
            optimizations.Sync();
            for (int i = 0; i < SettleFrames; i++)
                yield return null;

            profiler.Clear();
            double gpuSum = 0;
            int gpuCount = 0;
            float end = Time.realtimeSinceStartup + SecondsPerSide;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                float? ms = gpu.Read();
                if (ms.HasValue)
                {
                    gpuSum += ms.Value;
                    gpuCount++;
                }
            }

            side.Cpu = profiler.Work.Average();
            side.Gpu = gpuCount > 0 ? gpuSum / gpuCount : (double?)null;
            float frame = profiler.Frames.Average();
            side.Fps = frame > 0f ? 1000.0 / frame : (double?)null;
        }

        private sealed class Side
        {
            public double? Cpu;
            public double? Gpu;
            public double? Fps;
        }
    }
}
