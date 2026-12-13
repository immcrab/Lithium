using System;
using System.Collections.Generic;
using System.Linq;

namespace Lithium.Core
{
    public enum Verdict
    {
        Unavailable,
        NoClearDifference,
        Lower,
        Higher
    }

    // Each Add is one off/on round. Needs a real change in most rounds before it counts.
    public sealed class PairedComparison
    {
        // changing nothing still moved the median by up to 0.9%
        private const double NoisePercent = 3.0;
        private const double RequiredAgreement = 0.8;
        private const int MinimumRounds = 3;

        private readonly List<double> off = new List<double>();
        private readonly List<double> on = new List<double>();

        public void Add(double? offValue, double? onValue)
        {
            if (!(offValue > 0) || !(onValue > 0))
                return;

            off.Add(offValue.Value);
            on.Add(onValue.Value);
        }

        public int Rounds => off.Count;
        public double Before => Median(off);
        public double After => Median(on);
        public double ChangePercent => Median(off.Zip(on, (a, b) => (b - a) / a * 100.0));

        public Verdict Verdict
        {
            get
            {
                if (Rounds < MinimumRounds)
                    return Verdict.Unavailable;

                double change = ChangePercent;
                if (Math.Abs(change) < NoisePercent)
                    return Verdict.NoClearDifference;

                int agreeing = off.Zip(on, (a, b) => Math.Sign(b - a) == Math.Sign(change)).Count(same => same);
                if (agreeing < Rounds * RequiredAgreement)
                    return Verdict.NoClearDifference;

                return change < 0 ? Verdict.Lower : Verdict.Higher;
            }
        }

        private static double Median(IEnumerable<double> values)
        {
            double[] sorted = values.OrderBy(v => v).ToArray();
            if (sorted.Length == 0)
                return double.NaN;

            int middle = sorted.Length / 2;
            return sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
        }
    }
}
