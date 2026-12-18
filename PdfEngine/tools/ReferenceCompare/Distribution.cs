// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PdfEngine.ReferenceCompare
{
    /// <summary>Collects values of a metric and reports quantiles, used to tune thresholds.</summary>
    public sealed class Distribution
    {
        readonly List<double> _values = new List<double>();

        public Distribution(string name) { Name = name; }

        public string Name { get; private set; }
        public int Count { get { return _values.Count; } }

        public void Add(double v) { if (!double.IsNaN(v)) _values.Add(v); }

        public double Min { get { return Quantile(0); } }
        public double Max { get { return Quantile(1); } }

        /// <summary>Quantile with linear interpolation (q in 0..1); NaN when empty.</summary>
        public double Quantile(double q)
        {
            if (_values.Count == 0) return double.NaN;
            var s = _values.ToArray();
            Array.Sort(s);
            double pos = q * (s.Length - 1);
            int lo = (int)Math.Floor(pos), hi = (int)Math.Ceiling(pos);
            return s[lo] + (s[hi] - s[lo]) * (pos - lo);
        }

        public override string ToString()
        {
            Func<double, string> f = v => v.ToString("0.#####", CultureInfo.InvariantCulture);
            if (Count == 0) return Name + ": no values";
            return string.Format("{0}: n={1} min={2} p10={3} p50={4} p90={5} p99={6} max={7}", Name, Count,
                f(Min), f(Quantile(0.1)), f(Quantile(0.5)), f(Quantile(0.9)), f(Quantile(0.99)), f(Max));
        }
    }
}
