using Lithium.Core;
using Lithium.Game;
using UnityEngine;

namespace Lithium.Optimizations
{
    internal sealed class SpectatorCamera : Optimization
    {
        private Camera camera;

        public override string Id => OptimizationIds.SpectatorCamera;
        public override string Name => "No spectator view in VR";
        public override string Description => "In VR, the game draws an extra third-person view for the monitor. This turns it off, so the monitor mirrors the headset instead. Keep this off if you record that view.";
        public override string Evidence => "7% less GPU time and 30% less CPU time preparing graphics, with a simulated headset";

        protected override string FindBlocker()
        {
            if (!GameBridge.IsVr)
                return "Only applies in VR.";
            if (!GameBridge.IsReady)
                return "Waiting for the game to load.";
            if (IsActive)
                return null;

            Camera found = GameBridge.SpectatorCamera;
            if (found == null)
                return "The spectator camera was not found.";
            return found.enabled ? null : "Something else already turned it off.";
        }

        protected override void Apply()
        {
            camera = GameBridge.SpectatorCamera;
            camera.enabled = false;
        }

        protected override void Revert()
        {
            if (camera != null)
                camera.enabled = true;
            camera = null;
        }
    }
}
