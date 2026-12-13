using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Lithium.Core;
using Lithium.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using ThreadPriority = System.Threading.ThreadPriority;

namespace Lithium.Optimizations
{
    // Reads the zone files once so they're in the Windows file cache before you walk in.
    internal sealed class ZonePreRead : Optimization
    {
        private const int MinimumMemoryMb = 8000;

        // zones that load while you walk around
        private static readonly string[] Zones =
        {
            "Beach", "Cave", "Canyon2", "Mountain", "Skyjungle", "City", "Basement", "Rotating", "Metropolis", "Bayou"
        };

        private CancellationTokenSource reading;
        private volatile bool finished;
        private long bytesRead;

        public override string Id => OptimizationIds.ZonePreRead;
        public override string Name => "Read maps ahead of time";
        public override string Description => "Reads map files in the background after startup, so a zone opens faster the first time you enter it.";
        public override string Evidence => "six of eight zones opened 8% to 18% faster the first time on an NVMe drive. City and Hoverboard did not change. Not tested on a hard disk";

        protected override string ActiveNote =>
            $"{(finished ? "Done" : "Reading")}: {Interlocked.Read(ref bytesRead) / 1048576} MB.";

        protected override string FindBlocker()
        {
            if (SystemInfo.systemMemorySize < MinimumMemoryMb)
                return "Needs at least 8 GB of memory.";
            return GameBridge.IsReady ? null : "Waiting for the game to load.";
        }

        protected override void Apply()
        {
            if (finished)
                return;

            reading = new CancellationTokenSource();
            CancellationToken cancel = reading.Token;
            List<string> files = FindFiles();
            new Thread(() => ReadAll(files, cancel))
            {
                Name = "Lithium zone reader",
                IsBackground = true,
                Priority = ThreadPriority.Lowest
            }.Start();
        }

        protected override void Revert() => reading?.Cancel();

        private static List<string> FindFiles()
        {
            var files = new List<string>();
            for (int i = 1; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                string name = Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i));
                if (Array.IndexOf(Zones, name) < 0)
                    continue;

                foreach (string file in new[] { $"level{i}", $"level{i}.resS", $"sharedassets{i}.assets", $"sharedassets{i}.assets.resS", $"sharedassets{i}.resource" })
                {
                    string path = Path.Combine(Application.dataPath, file);
                    if (File.Exists(path))
                        files.Add(path);
                }
            }

            return files;
        }

        private void ReadAll(List<string> files, CancellationToken cancel)
        {
            Interlocked.Exchange(ref bytesRead, 0);
            var buffer = new byte[1 << 20];
            try
            {
                foreach (string file in files)
                {
                    using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 4096, FileOptions.SequentialScan))
                    {
                        int read;
                        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            if (cancel.IsCancellationRequested)
                                return;
                            Interlocked.Add(ref bytesRead, read);
                        }
                    }
                }

                finished = true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Plugin.Log.LogWarning($"Stopped reading maps ahead: {e.Message}");
            }
        }
    }
}
