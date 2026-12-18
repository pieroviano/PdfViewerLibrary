// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;
using System.Collections.Generic;

namespace PdfEngine.ReferenceCompare
{
    /// <summary>Window used for SSIM.</summary>
    public enum SsimWindow
    {
        /// <summary>8 x 8 uniform window (the rule in ACCEPTANCE.md).</summary>
        Uniform8,
        /// <summary>11 x 11 Gaussian window, sigma 1.5 (Wang et al. 2004).</summary>
        Gaussian11
    }

    /// <summary>Thresholds and switches. The defaults are the proposals of corpus/ACCEPTANCE.md.</summary>
    public sealed class ComparisonOptions
    {
        public ComparisonOptions()
        {
            PixelTolerance = 16;
            MaxOverTolerancePercent = 0.5;
            MinSsim = 0.98;
            SsimWindow = SsimWindow.Uniform8;
            PageSizeTolerancePoints = 0.5;
            NormalizeText = false;
            EnabledKnownDefects = new HashSet<string>(KnownDefects.AllIds);
        }

        /// <summary>A pixel is over tolerance when a channel differs by more than this (0..255).</summary>
        public int PixelTolerance { get; set; }

        /// <summary>Maximum percentage (0..100) of pixels over tolerance.</summary>
        public double MaxOverTolerancePercent { get; set; }

        /// <summary>Minimum SSIM of the luminance.</summary>
        public double MinSsim { get; set; }

        public SsimWindow SsimWindow { get; set; }

        public double PageSizeTolerancePoints { get; set; }

        /// <summary>Compare text with whitespace normalisation.</summary>
        public bool NormalizeText { get; set; }

        /// <summary>Known defects of the reference that are not counted as failures.</summary>
        public HashSet<string> EnabledKnownDefects { get; private set; }

        public ComparisonOptions Clone()
        {
            var o = (ComparisonOptions)MemberwiseClone();
            o.EnabledKnownDefects = new HashSet<string>(EnabledKnownDefects);
            return o;
        }
    }
}
