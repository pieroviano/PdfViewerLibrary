// Ported from pdf.js src/core/pattern.js (RadialAxialShading) (pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77),
// Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Functions;

namespace PdfViewerLibrary.Engine.Shading
{
    /// <summary>Axial (type 2) and radial (type 3) shadings; the function is sampled into colour stops.</summary>
    public sealed class RadialAxialShading : BaseShading
    {
        private readonly int _shadingType;
        private readonly double[] _coordsArr;

        public RadialAxialShading(Dict dict, ColorSpace cs, PdfFunction fn)
        {
            object type = dict.Get("ShadingType");
            _shadingType = PdfNumber.IsNumber(type) ? PdfNumber.ToInt(type) : 0;
            int coordsLen = 0;
            if (_shadingType == ShadingType.Axial)
            {
                coordsLen = 4;
            }
            else if (_shadingType == ShadingType.Radial)
            {
                coordsLen = 6;
            }
            object coords = dict.GetArray("Coords");
            if (!DocumentUtils.IsNumberArray(coords, coordsLen))
            {
                throw new FormatError("RadialAxialShading: Invalid /Coords array.");
            }
            _coordsArr = ShadingUtil.ToDoubles(coords);
            Bbox = DocumentUtils.LookupNormalRect(dict.GetArray("BBox"), null);

            object domainArr = dict.GetArray("Domain");
            double[] domain = DocumentUtils.IsNumberArray(domainArr, 2) ? ShadingUtil.ToDoubles(domainArr) : new[] { 0.0, 1.0 };
            double t0 = domain[0], t1 = domain[1];

            object extendArr = dict.GetArray("Extend");
            bool extendStart = false, extendEnd = false;
            if (ShadingUtil.IsBooleanArray(extendArr, 2))
            {
                var ext = (List<object>)extendArr;
                extendStart = (bool)ext[0];
                extendEnd = (bool)ext[1];
            }

            // Use lcm(1,2,3,4,5,6,7,8,10) = 840 (including 9 increases this to 2520)
            // to catch evenly spaced stops. oeis.org/A003418
            const int NumberOfSamples = 840;
            double step = (t1 - t0) / NumberOfSamples;

            ColorStops = new List<ColorStop>();

            // Protect against bad domains.
            if (t0 >= t1 || step <= 0)
            {
                // Acrobat doesn't seem to handle these cases so we'll ignore for now.
                PdfLog.Information("Bad shading domain.");
                return;
            }

            int numComps = cs.NumComps;
            var ratio = new double[1];

            // Batch colors to reduce ICC Wasm calls and bound temporary memory.
            int batchSize = ShadingUtil.GetColorConversionBatchSize(NumberOfSamples, numComps);
            var comps = new double[batchSize * numComps];
            var rgb = new byte[NumberOfSamples * 3];
            for (int start = 0; start < NumberOfSamples; start += batchSize)
            {
                int count = Math.Min(batchSize, NumberOfSamples - start);
                for (int i = 0, offset = 0; i < count; i++, offset += numComps)
                {
                    ratio[0] = ShadingUtil.F32(t0 + (start + i) * step);
                    fn.Invoke(ratio, 0, comps, offset);
                    for (int k = 0; k < numComps; k++)
                    {
                        comps[offset + k] = ShadingUtil.F32(comps[offset + k]);
                    }
                }
                cs.GetRgbItems(comps, count, rgb, start * 3, 0);
            }

            int iBase = 0;
            int rBase = rgb[0], gBase = rgb[1], bBase = rgb[2];
            ColorStops.Add(new ColorStop(0, ShadingUtil.MakeHexColor(rBase, gBase, bBase)));

            int iPrev = 1;
            int rPrev = rgb[3], gPrev = rgb[4], bPrev = rgb[5];

            // Slopes are rise / run.
            // A max slope is from the least value the base component could have been
            // to the greatest value the current component could have been.
            // A min slope is from the greatest value the base component could have been
            // to the least value the current component could have been.
            // Each component could have been rounded up to .5 from its original value
            // so the conservative deltas are +-1 (+-.5 for base and -+.5 for current).

            // The run is iPrev - iBase = 1, so omitted.
            double maxSlopeR = rPrev - rBase + 1;
            double maxSlopeG = gPrev - gBase + 1;
            double maxSlopeB = bPrev - bBase + 1;
            double minSlopeR = rPrev - rBase - 1;
            double minSlopeG = gPrev - gBase - 1;
            double minSlopeB = bPrev - bBase - 1;

            for (int i = 2; i < NumberOfSamples; i++)
            {
                int rgbOffset = i * 3;
                int r = rgb[rgbOffset], g = rgb[rgbOffset + 1], b = rgb[rgbOffset + 2];

                // Keep going if the maximum minimum slope <= the minimum maximum slope.
                // Otherwise add a rgbPrev color stop and make it the new base.
                int run = i - iBase;
                maxSlopeR = Math.Min(maxSlopeR, (r - rBase + 1) / (double)run);
                maxSlopeG = Math.Min(maxSlopeG, (g - gBase + 1) / (double)run);
                maxSlopeB = Math.Min(maxSlopeB, (b - bBase + 1) / (double)run);
                minSlopeR = Math.Max(minSlopeR, (r - rBase - 1) / (double)run);
                minSlopeG = Math.Max(minSlopeG, (g - gBase - 1) / (double)run);
                minSlopeB = Math.Max(minSlopeB, (b - bBase - 1) / (double)run);

                bool slopesExist = minSlopeR <= maxSlopeR && minSlopeG <= maxSlopeG && minSlopeB <= maxSlopeB;

                if (!slopesExist)
                {
                    string cssColor = ShadingUtil.MakeHexColor(rPrev, gPrev, bPrev);
                    ColorStops.Add(new ColorStop(iPrev / (double)NumberOfSamples, cssColor));

                    // The run is i - iPrev = 1, so omitted.
                    maxSlopeR = r - rPrev + 1;
                    maxSlopeG = g - gPrev + 1;
                    maxSlopeB = b - bPrev + 1;
                    minSlopeR = r - rPrev - 1;
                    minSlopeG = g - gPrev - 1;
                    minSlopeB = b - bPrev - 1;

                    iBase = iPrev;
                    rBase = rPrev;
                    gBase = gPrev;
                    bBase = bPrev;
                }

                iPrev = i;
                rPrev = r;
                gPrev = g;
                bPrev = b;
            }
            ColorStops.Add(new ColorStop(1, ShadingUtil.MakeHexColor(rPrev, gPrev, bPrev)));

            string background = dict.Has("Background") ? cs.GetRgbHex(BackgroundComponents(dict), 0) : "transparent";

            if (!extendStart)
            {
                // Insert a color stop at the front and offset the first real color stop
                // so it doesn't conflict with the one we insert.
                ColorStops.Insert(0, new ColorStop(0, background));
                ColorStops[1].Offset += SmallNumber;
            }
            if (!extendEnd)
            {
                // Same idea as above in extendStart but for the end.
                ColorStops[ColorStops.Count - 1].Offset -= SmallNumber;
                ColorStops.Add(new ColorStop(1, background));
            }
        }

        internal static double[] BackgroundComponents(Dict dict)
        {
            double[] bg = ShadingUtil.ToDoubles(dict.Get("Background"));
            if (bg == null) throw new FormatError("Invalid /Background.");
            return bg;
        }

        public double[] Bbox { get; private set; }

        /// <summary>The sampled colour stops (offset, colour), including the background stops when not extended.</summary>
        public List<ColorStop> ColorStops { get; private set; }

        public override ShadingIR GetIR()
        {
            double[] c = _coordsArr;
            var ir = new RadialAxialShadingIR { Bbox = Bbox, ColorStops = ColorStops };
            if (_shadingType == ShadingType.Axial)
            {
                ir.P0 = new[] { c[0], c[1] };
                ir.P1 = new[] { c[2], c[3] };
                ir.Type = "axial";
            }
            else if (_shadingType == ShadingType.Radial)
            {
                ir.P0 = new[] { c[0], c[1] };
                ir.P1 = new[] { c[3], c[4] };
                ir.R0 = c[2];
                ir.R1 = c[5];
                ir.Type = "radial";
            }
            else
            {
                throw new InvalidOperationException("getPattern type unknown: " + _shadingType);
            }
            return ir;
        }
    }
}
