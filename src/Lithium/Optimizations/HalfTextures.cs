using Lithium.Core;
using UnityEngine;

namespace Lithium.Optimizations
{
    internal sealed class HalfTextures : Optimization
    {
        private readonly ValueOverride<int> limit = new ValueOverride<int>(
            () => QualitySettings.globalTextureMipmapLimit, v => QualitySettings.globalTextureMipmapLimit = v);

        public override string Id => OptimizationIds.HalfTextures;
        public override string Name => "Half-size textures";
        public override string Description => "Uses smaller textures to save graphics memory. Only helps when your graphics card is running out of memory. Surfaces look blurrier up close.";
        public override string Evidence => "about 150 MB less graphics memory. No change in frame rate on an 8 GB card";

        protected override string FindBlocker()
        {
            if (limit.InConflict)
                return "Another mod keeps changing texture quality, so Lithium stepped aside.";
            if (!IsActive && QualitySettings.globalTextureMipmapLimit >= 1)
                return "Textures are already reduced.";
            return null;
        }

        protected override void Apply() => limit.Hold(1);
        protected override void Maintain() => limit.Maintain();
        protected override void Revert() => limit.Release();
        protected override void Reset() => limit.ForgetConflict();
    }
}
