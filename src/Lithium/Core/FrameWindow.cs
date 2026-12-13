using System;

namespace Lithium.Core
{
    public sealed class FrameWindow
    {
        private readonly float[] samples;
        private readonly float[] sorted;
        private int next;

        public FrameWindow(int capacity)
        {
            samples = new float[capacity];
            sorted = new float[capacity];
        }

        public int Count { get; private set; }

        public void Add(float milliseconds)
        {
            samples[next] = milliseconds;
            next = (next + 1) % samples.Length;
            if (Count < samples.Length)
                Count++;
        }

        public void Clear()
        {
            next = 0;
            Count = 0;
        }

        public float Average()
        {
            if (Count == 0)
                return 0f;

            double sum = 0;
            for (int i = 0; i < Count; i++)
                sum += samples[i];
            return (float)(sum / Count);
        }

        // 1% low
        public float SlowestOnePercent()
        {
            if (Count == 0)
                return 0f;

            Array.Copy(samples, sorted, Count);
            Array.Sort(sorted, 0, Count);
            int take = Math.Max(1, Count / 100);
            double sum = 0;
            for (int i = Count - take; i < Count; i++)
                sum += sorted[i];
            return (float)(sum / take);
        }
    }
}
