namespace Lithium.Core
{
    public static class Bottleneck
    {
        private const float ComfortableWaitShare = 0.25f;
        private const float GpuLimitedShare = 0.85f;

        public static string Describe(float frame, float waiting, float? gpu, float physics, float scripts, float rendering)
        {
            if (frame <= 0f)
                return "Measuring...";

            if (gpu > frame * GpuLimitedShare)
                return "The graphics card is the limit. A lower render resolution should help.";

            if (waiting / frame >= ComfortableWaitShare)
                return $"Nothing is holding the game back. It waits {waiting:0.0} ms of every {frame:0.0} ms frame.";

            string stage = "preparing graphics";
            float longest = rendering;
            if (scripts > longest)
            {
                stage = "game and mod scripts";
                longest = scripts;
            }

            if (physics > longest)
            {
                stage = "physics";
                longest = physics;
            }

            return $"The processor is the limit. Most of its time goes to {stage} ({longest:0.0} ms).";
        }
    }
}
