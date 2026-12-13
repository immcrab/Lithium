using Lithium.Core;
using Lithium.Game;
using UnityEngine;

namespace Lithium.Optimizations
{
    // Never in VR or in a room. Doesn't touch physics timing.
    internal sealed class IdleCap : Optimization
    {
        private readonly LithiumConfig config;
        private readonly ValueOverride<int> frameRate = new ValueOverride<int>(
            () => Application.targetFrameRate, v => Application.targetFrameRate = v);

        public IdleCap(LithiumConfig config)
        {
            this.config = config;
        }

        public override string Id => OptimizationIds.IdleCap;
        public override string Name => "Rest in the background";
        public override string Description => "Lowers the frame rate while you are in another window, to free up your PC. Never runs in VR or while you are in a room.";
        public override string Evidence => "CPU use in the background fell from about 100% to 28% of one core";

        protected override string ActiveNote => frameRate.IsHeld ? "Resting now." : "Ready.";

        protected override string FindBlocker()
        {
            if (GameBridge.IsVr)
                return "Only applies without a headset.";
            return GameBridge.IsReady ? null : "Waiting for the game to load.";
        }

        protected override void Apply()
        {
            Application.focusChanged += OnFocusChanged;
            Update(Application.isFocused);
        }

        protected override void Maintain() => Update(Application.isFocused);

        protected override void Revert()
        {
            Application.focusChanged -= OnFocusChanged;
            frameRate.Release();
        }

        private void OnFocusChanged(bool focused) => Update(focused);

        private void Update(bool focused)
        {
            if (!focused && !GameBridge.IsVr && !GameBridge.IsInRoom)
                frameRate.Hold(config.IdleFps.Value);
            else
                frameRate.Release();
        }
    }
}
