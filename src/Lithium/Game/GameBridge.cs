using System;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.XR;

namespace Lithium.Game
{
    // All game types go through here so an update only breaks one file.
    internal static class GameBridge
    {
        private static bool broken;

        public static bool IsVr => XRSettings.isDeviceActive;

        public static bool IsReady => Read(ReadReady, false);

        // true on failure so we never mess with anything mid-room
        public static bool IsInRoom => Read(ReadInRoom, true);

        public static Camera SpectatorCamera => Read(ReadSpectatorCamera, null);

        private static T Read<T>(Func<T> reader, T fallback)
        {
            if (broken)
                return fallback;

            try
            {
                return reader();
            }
            catch (Exception e) when (e is MissingMemberException || e is TypeLoadException)
            {
                broken = true;
                Plugin.Log.LogWarning($"This Gorilla Tag version changed something Lithium reads ({e.Message}). Features that need it are unavailable.");
                return fallback;
            }
        }

        // NoInlining so a missing member throws inside Read
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool ReadReady() => GorillaTagger.Instance != null;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool ReadInRoom() => NetworkSystem.Instance != null && NetworkSystem.Instance.InRoom;

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static Camera ReadSpectatorCamera()
        {
            GorillaTagger tagger = GorillaTagger.Instance;
            if (tagger == null || tagger.thirdPersonCamera == null)
                return null;
            return tagger.thirdPersonCamera.GetComponentInChildren<Camera>(true);
        }
    }
}
