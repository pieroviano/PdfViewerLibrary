// Ported from pdf.js src/core/pattern.js (Pattern, BaseShading, DummyShading, getTilingPatternIR, parseShadingFunction)
// (pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
//
// Left out: the async API (parsing is synchronous). pdf.js's untyped IR arrays are typed classes, see ShadingIR.
using System;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Functions;

namespace PdfViewerLibrary.Engine.Shading
{
    /// <summary>Entry points of pdf.js <c>pattern.js</c>.</summary>
    public static class Pattern
    {
        // Input count follows the shading type; output count matches the color space (ISO 32000-1:2008, 8.7.4.5).
        private static PdfFunction ParseShadingFunction(object fnObj, PdfFunctionFactory pdfFunctionFactory, int numInputs,
            int numOutputs)
        {
            PdfFunction fn = pdfFunctionFactory.Create(fnObj, true);
            if (fn.NumInputs != numInputs || fn.NumOutputs != numOutputs)
            {
                throw new FormatError("Invalid shading function: expected " + numInputs + "-in " + numOutputs + "-out, got " +
                    fn.NumInputs + "-in " + fn.NumOutputs + "-out.");
            }
            return fn;
        }

        /// <summary>
        /// Parses a shading dictionary (types 1-3) or stream (types 4-7). A shading that cannot be parsed gives a
        /// <see cref="DummyShading"/> (the problem is reported as a warning).
        /// </summary>
        public static BaseShading ParseShading(object shading, IXRef xref, Dict res, PdfFunctionFactory pdfFunctionFactory,
            GlobalColorSpaceCache globalColorSpaceCache, LocalColorSpaceCache localColorSpaceCache)
        {
            var stream = shading as BaseStream;
            Dict dict = stream != null ? stream.Dict : shading as Dict;
            try
            {
                object type = dict.Get("ShadingType");
                if (!PdfNumber.IsInteger(type) || PdfNumber.ToDouble(type) < ShadingType.FunctionBased ||
                    PdfNumber.ToDouble(type) > ShadingType.TensorPatchMesh)
                {
                    throw new FormatError("Unsupported ShadingType: " + type);
                }
                int shadingType = PdfNumber.ToInt(type);
                bool isMesh = shadingType >= ShadingType.FreeFormMesh;
                if (isMesh && stream == null)
                {
                    throw new FormatError("Mesh data is not a stream");
                }
                ColorSpace cs = ColorSpaceUtils.Parse(dict.GetRaw("CS") ?? dict.GetRaw("ColorSpace"), xref, res,
                    pdfFunctionFactory, globalColorSpaceCache, localColorSpaceCache);
                object fnObj = dict.GetRaw("Function");
                bool isFunctionBased = shadingType == ShadingType.FunctionBased;
                if (isFunctionBased && fnObj == null)
                {
                    throw new FormatError("FunctionBasedShading: missing /Function");
                }
                PdfFunction fn = !isMesh || fnObj != null
                    ? ParseShadingFunction(fnObj, pdfFunctionFactory, isFunctionBased ? 2 : 1, cs.NumComps)
                    : null;
                if (isFunctionBased)
                {
                    return new FunctionBasedShading(dict, cs, fn);
                }
                return !isMesh ? (BaseShading)new RadialAxialShading(dict, cs, fn) : new MeshShading(stream, cs, fn);
            }
            catch (MissingDataException)
            {
                throw;
            }
            catch (Exception ex)
            {
                PdfLog.Warn(ex.Message);
                return new DummyShading();
            }
        }

        /// <summary>pdf.js <c>getTilingPatternIR</c>: the data of a tiling pattern dictionary.</summary>
        public static TilingPatternIR GetTilingPatternIR(object operatorList, Dict dict, object color, bool needsIsolation = true)
        {
            double[] matrix = ShadingUtil.LookupMatrix(dict.GetArray("Matrix"), (double[])ShadingUtil.IdentityMatrix.Clone());
            double[] bbox = Document.DocumentUtils.LookupNormalRect(dict.GetArray("BBox"), null);
            // Ensure that the pattern has a non-zero width and height, to prevent errors
            // in `pattern_helper.js` (fixes issue8330.pdf).
            if (bbox == null || bbox[2] - bbox[0] == 0 || bbox[3] - bbox[1] == 0)
            {
                throw new FormatError("Invalid getTilingPatternIR /BBox array.");
            }
            object xstep = dict.Get("XStep");
            if (!PdfNumber.IsNumber(xstep))
            {
                throw new FormatError("Invalid getTilingPatternIR /XStep value.");
            }
            object ystep = dict.Get("YStep");
            if (!PdfNumber.IsNumber(ystep))
            {
                throw new FormatError("Invalid getTilingPatternIR /YStep value.");
            }
            object paintType = dict.Get("PaintType");
            if (!PdfNumber.IsInteger(paintType))
            {
                throw new FormatError("Invalid getTilingPatternIR /PaintType value.");
            }
            object tilingType = dict.Get("TilingType");
            if (!PdfNumber.IsInteger(tilingType))
            {
                throw new FormatError("Invalid getTilingPatternIR /TilingType value.");
            }
            return new TilingPatternIR
            {
                Color = color,
                OperatorList = operatorList,
                Matrix = matrix,
                Bbox = bbox,
                XStep = PdfNumber.ToDouble(xstep),
                YStep = PdfNumber.ToDouble(ystep),
                PaintType = PdfNumber.ToInt(paintType),
                TilingType = PdfNumber.ToInt(tilingType),
                NeedsIsolation = needsIsolation
            };
        }

        /// <summary>pdf.js <c>clearPatternCaches</c>.</summary>
        public static void ClearPatternCaches()
        {
            MeshShading.ClearBernsteinCache();
        }
    }

    /// <summary>pdf.js <c>BaseShading</c>.</summary>
    public abstract class BaseShading
    {
        /// <summary>
        /// A small number to offset the first/last color stops so we can insert ones to support extend.
        /// double.Epsilon is too small and breaks the extend.
        /// </summary>
        public const double SmallNumber = 1e-6;

        public abstract ShadingIR GetIR();
    }

    /// <summary>pdf.js <c>DummyShading</c>: stands in for a shading that could not be parsed.</summary>
    public sealed class DummyShading : BaseShading
    {
        public override ShadingIR GetIR()
        {
            return new DummyShadingIR();
        }
    }
}
