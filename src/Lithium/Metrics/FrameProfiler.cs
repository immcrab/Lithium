using System;
using System.Collections.Generic;
using System.Diagnostics;
using Lithium.Core;
using UnityEngine.LowLevel;

namespace Lithium.Metrics
{
    internal enum Stage
    {
        Other,
        Physics,
        Scripts,
        Rendering,
        Waiting
    }

    // Drops timestamps between the player loop steps. Frame time alone is useless here since
    // the game sleeps until the next frame is due.
    internal sealed class FrameProfiler
    {
        public static readonly int StageCount = Enum.GetValues(typeof(Stage)).Length;
        private static readonly double MillisecondsPerTick = 1000.0 / Stopwatch.Frequency;

        private readonly PlayerLoopSystem.UpdateFunction[] markers = new PlayerLoopSystem.UpdateFunction[StageCount];
        private readonly FrameWindow[] history = new FrameWindow[StageCount];
        private readonly double[] current = new double[StageCount];
        private readonly FrameWindow frames = new FrameWindow(1000);
        private readonly FrameWindow work = new FrameWindow(1000);
        private long lastTimestamp;
        private Stage currentStage;

        public FrameProfiler()
        {
            for (int i = 0; i < StageCount; i++)
            {
                var stage = (Stage)i;
                markers[i] = () => Enter(stage);
                history[i] = new FrameWindow(1000);
            }
        }

        public bool IsInstalled { get; private set; }

        // includes waiting
        public FrameWindow Frames => frames;

        // main thread minus waiting
        public FrameWindow Work => work;

        public FrameWindow StageHistory(Stage stage) => history[(int)stage];

        public void Install()
        {
            if (IsInstalled)
                return;

            Clear();
            PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();
            var top = new List<PlayerLoopSystem> { new PlayerLoopSystem { type = typeof(FrameProfiler), updateDelegate = NextFrame } };
            for (int i = 0; i < loop.subSystemList.Length; i++)
            {
                PlayerLoopSystem system = loop.subSystemList[i];
                Stage stage = StageOf(system.type?.Name);
                // PlayerLoopPruning is in the loop twice, only the last one is the frame limiter
                if (i == loop.subSystemList.Length - 1 && system.type?.Name == "PlayerLoopPruning")
                    stage = Stage.Waiting;

                top.Add(Marker(stage));
                system.subSystemList = WithWaitMarkers(system.subSystemList, stage);
                top.Add(system);
            }

            top.Add(Marker(Stage.Other));
            loop.subSystemList = top.ToArray();
            PlayerLoop.SetPlayerLoop(loop);
            IsInstalled = true;
        }

        // only pull our own markers, other mods edit the loop too
        public void Uninstall()
        {
            if (!IsInstalled)
                return;

            IsInstalled = false;
            PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();
            loop.subSystemList = WithoutMarkers(loop.subSystemList);
            for (int i = 0; i < loop.subSystemList.Length; i++)
                loop.subSystemList[i].subSystemList = WithoutMarkers(loop.subSystemList[i].subSystemList);
            PlayerLoop.SetPlayerLoop(loop);
        }

        public void Clear()
        {
            lastTimestamp = 0;
            currentStage = Stage.Other;
            Array.Clear(current, 0, StageCount);
            frames.Clear();
            work.Clear();
            foreach (FrameWindow window in history)
                window.Clear();
        }

        private static Stage StageOf(string system)
        {
            switch (system)
            {
                case "FixedUpdate": return Stage.Physics;
                case "Update":
                case "PreLateUpdate": return Stage.Scripts;
                case "PostLateUpdate": return Stage.Rendering;
                default: return Stage.Other;
            }
        }

        // main thread is blocked in these
        private static bool IsWait(string system) =>
            system == "PlayerSendFrameStarted" || system == "WaitForLastPresentationAndUpdateTime";

        private PlayerLoopSystem Marker(Stage stage) =>
            new PlayerLoopSystem { type = typeof(FrameProfiler), updateDelegate = markers[(int)stage] };

        private PlayerLoopSystem[] WithWaitMarkers(PlayerLoopSystem[] systems, Stage stage)
        {
            if (systems == null || !Array.Exists(systems, s => IsWait(s.type?.Name)))
                return systems;

            var result = new List<PlayerLoopSystem>(systems.Length + 2);
            foreach (PlayerLoopSystem system in systems)
            {
                bool wait = IsWait(system.type?.Name);
                if (wait)
                    result.Add(Marker(Stage.Waiting));
                result.Add(system);
                if (wait)
                    result.Add(Marker(stage));
            }

            return result.ToArray();
        }

        private static PlayerLoopSystem[] WithoutMarkers(PlayerLoopSystem[] systems) =>
            systems == null ? null : Array.FindAll(systems, s => s.type != typeof(FrameProfiler));

        private void Enter(Stage stage)
        {
            long now = Stopwatch.GetTimestamp();
            if (lastTimestamp != 0)
                current[(int)currentStage] += (now - lastTimestamp) * MillisecondsPerTick;
            lastTimestamp = now;
            currentStage = stage;
        }

        private void NextFrame()
        {
            bool complete = lastTimestamp != 0;
            Enter(Stage.Other);
            if (!complete)
                return;

            double total = 0;
            for (int i = 0; i < StageCount; i++)
            {
                history[i].Add((float)current[i]);
                total += current[i];
            }

            frames.Add((float)total);
            work.Add((float)(total - current[(int)Stage.Waiting]));
            Array.Clear(current, 0, StageCount);
        }
    }
}
