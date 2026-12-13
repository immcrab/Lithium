using BepInEx;
using BepInEx.Logging;
using Lithium.Game;
using Lithium.Optimizations;
using UnityEngine;

namespace Lithium
{
    [BepInPlugin(Id, Name, Version)]
    [BepInProcess("Gorilla Tag.exe")]
    internal sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "dev.lithium.gorillatag";
        public const string Name = "Lithium";
        public const string Version = "1.0.0";
        public const string Tagline = "Lightweight Gorilla Tag Performance";

        public static ManualLogSource Log { get; private set; }

        private void Awake()
        {
            Log = Logger;
            Compatibility.Check();
            if (Compatibility.Level == Support.Tested)
                Log.LogInfo(Compatibility.Message);
            else
                Log.LogWarning(Compatibility.Message);

            var config = new LithiumConfig(Config);
            var optimizations = new OptimizationManager(config);

            // the game can destroy BepInEx's own object
            var host = new GameObject(Name) { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(host);
            host.AddComponent<LithiumRuntime>().Initialize(config, optimizations);
        }
    }
}
