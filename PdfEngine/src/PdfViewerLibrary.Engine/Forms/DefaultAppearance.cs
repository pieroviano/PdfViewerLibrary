// Ported from pdf.js src/core/default_appearance.js (DefaultAppearanceEvaluator, parseDefaultAppearance,
// AppearanceStreamEvaluator, parseAppearanceStream, getPdfColor, createDefaultAppearance)
// (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Left out: the async plumbing. The fake Unicode font of the same file is in FakeUnicodeFont.cs.
using System;
using System.Collections.Generic;
using System.Text;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Functions;
using PdfViewerLibrary.Engine.Writing;

namespace PdfViewerLibrary.Engine.Forms
{
    /// <summary>The font and colour a default appearance string (/DA) or an appearance stream sets.</summary>
    public sealed class DefaultAppearanceData
    {
        public DefaultAppearanceData()
        {
            FontName = string.Empty;
            FontColor = new byte[3];
        }

        /// <summary>The font resource name ("" when there is none).</summary>
        public string FontName { get; set; }

        /// <summary>The font size; 0 means auto-sized.</summary>
        public double FontSize { get; set; }

        /// <summary>The text colour as RGB (black by default).</summary>
        public byte[] FontColor { get; set; }

        public DefaultAppearanceData Clone()
        {
            return new DefaultAppearanceData { FontName = FontName, FontSize = FontSize, FontColor = (byte[])FontColor.Clone() };
        }
    }

    /// <summary>Parsing and creating default appearance strings.</summary>
    public static class DefaultAppearanceUtils
    {
        /// <summary>
        /// pdf.js parseDefaultAppearance: the font name and size and the fill colour of the /DA string, ignoring what is
        /// inside q/Q pairs. Errors are ignored (the result so far is returned).
        /// </summary>
        public static DefaultAppearanceData Parse(string str, IXRef xref)
        {
            var result = new DefaultAppearanceData();
            try
            {
                var preprocessor = new EvaluatorPreprocessor(new StringStream(str ?? string.Empty), xref, new StateManager(new EvalState()));
                while (preprocessor.Read())
                {
                    if (preprocessor.SavedStatesDepth != 0) continue; // Don't get info in save/restore sections.
                    List<object> args = preprocessor.Args;
                    switch (preprocessor.Fn)
                    {
                        case Ops.SetFont:
                            ApplyFont(result, args);
                            break;
                        case Ops.SetFillRGBColor:
                            ColorSpaceUtils.Rgb.GetRgbItem(FormUtils.ToDoubles(args), 0, result.FontColor, 0);
                            break;
                        case Ops.SetFillGray:
                            ColorSpaceUtils.Gray.GetRgbItem(FormUtils.ToDoubles(args), 0, result.FontColor, 0);
                            break;
                        case Ops.SetFillCMYKColor:
                            ColorSpaceUtils.GetCmyk(xref).GetRgbItem(FormUtils.ToDoubles(args), 0, result.FontColor, 0);
                            break;
                    }
                }
            }
            catch (MissingDataException)
            {
                throw;
            }
            catch (Exception ex)
            {
                PdfLog.Warn("parseDefaultAppearance - ignoring errors: \"" + ex.Message + "\".");
            }
            return result;
        }

        private static void ApplyFont(DefaultAppearanceData result, List<object> args)
        {
            var fontName = args != null && args.Count > 0 ? args[0] as Name : null;
            if (fontName != null) result.FontName = fontName.Value;
            if (args != null && args.Count > 1 && PdfNumber.IsNumber(args[1]) && PdfNumber.ToDouble(args[1]) > 0)
            {
                result.FontSize = PdfNumber.ToDouble(args[1]);
            }
        }

        private sealed class StreamState
        {
            public double ScaleFactor = 1;
            public DefaultAppearanceData Data = new DefaultAppearanceData();
            public ColorSpace FillColorSpace = ColorSpaceUtils.Gray;

            public StreamState Copy()
            {
                return new StreamState { ScaleFactor = ScaleFactor, Data = Data.Clone(), FillColorSpace = FillColorSpace };
            }
        }

        /// <summary>
        /// pdf.js parseAppearanceStream: the font properties used to render the first text object of an appearance stream
        /// (the font size is scaled by the text matrix and the current transformation).
        /// </summary>
        public static DefaultAppearanceData ParseAppearanceStream(BaseStream stream, IXRef xref, GlobalColorSpaceCache globalColorSpaceCache)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            // Parse a copy, since the stream can be shared.
            byte[] bytes;
            try
            {
                bytes = stream.GetBytes();
            }
            catch (MissingDataException)
            {
                throw;
            }
            catch (Exception ex)
            {
                PdfLog.Warn("parseAppearanceStream - ignoring errors: \"" + ex.Message + "\".");
                bytes = new byte[0];
            }
            stream.Reset();
            var copy = new Core.Stream(bytes, 0, bytes.Length, stream.Dict);
            var resources = stream.Dict != null ? stream.Dict.Get("Resources") as Dict : null;
            var preprocessor = new EvaluatorPreprocessor(copy, xref, new StateManager(new EvalState()));
            var stateStack = new List<StreamState>();
            StreamState state = new StreamState();
            PdfFunctionFactory functionFactory = null;
            LocalColorSpaceCache localCache = null;
            globalColorSpaceCache = globalColorSpaceCache ?? new GlobalColorSpaceCache();

            try
            {
                while (preprocessor.Read())
                {
                    List<object> args = preprocessor.Args;
                    bool done = false;
                    switch (preprocessor.Fn)
                    {
                        case Ops.Save:
                            stateStack.Add(state.Copy());
                            break;
                        case Ops.Restore:
                            if (stateStack.Count > 0)
                            {
                                state = stateStack[stateStack.Count - 1];
                                stateStack.RemoveAt(stateStack.Count - 1);
                            }
                            break;
                        case Ops.SetTextMatrix:
                            double[] tm = EvalUtil.Transform(preprocessor.StateManager.State.Ctm, FormUtils.ToDoubles(args));
                            state.ScaleFactor *= Math.Sqrt(tm[0] * tm[0] + tm[1] * tm[1]);
                            break;
                        case Ops.SetFont:
                            ApplyFont(state.Data, args);
                            break;
                        case Ops.SetFillColorSpace:
                            if (functionFactory == null) functionFactory = new PdfFunctionFactory(xref);
                            if (localCache == null) localCache = new LocalColorSpaceCache();
                            state.FillColorSpace = ColorSpaceUtils.Parse(args[0], xref, resources, functionFactory, globalColorSpaceCache, localCache);
                            break;
                        case Ops.SetFillColor:
                            state.FillColorSpace.GetRgbItem(FormUtils.ToDoubles(args), 0, state.Data.FontColor, 0);
                            break;
                        case Ops.SetFillRGBColor:
                            ColorSpaceUtils.Rgb.GetRgbItem(FormUtils.ToDoubles(args), 0, state.Data.FontColor, 0);
                            break;
                        case Ops.SetFillGray:
                            ColorSpaceUtils.Gray.GetRgbItem(FormUtils.ToDoubles(args), 0, state.Data.FontColor, 0);
                            break;
                        case Ops.SetFillCMYKColor:
                            ColorSpaceUtils.GetCmyk(xref).GetRgbItem(FormUtils.ToDoubles(args), 0, state.Data.FontColor, 0);
                            break;
                        case Ops.ShowText:
                        case Ops.ShowSpacedText:
                        case Ops.NextLineShowText:
                        case Ops.NextLineSetSpacingShowText:
                            // The font (Tf) and the text matrix (Tm) can be set in any order, so the scale factor is
                            // applied here, when text is actually shown and both are known to be in effect.
                            state.Data.FontSize *= state.ScaleFactor;
                            done = true;
                            break;
                    }
                    if (done) break;
                }
            }
            catch (MissingDataException)
            {
                throw;
            }
            catch (Exception ex)
            {
                PdfLog.Warn("parseAppearanceStream - ignoring errors: \"" + ex.Message + "\".");
            }
            return state.Data;
        }

        /// <summary>pdf.js getPdfColor: "g"/"G" for a gray colour, else "rg"/"RG" with the components in [0, 1].</summary>
        public static string GetPdfColor(byte[] color, bool isFill)
        {
            if (color[0] == color[1] && color[1] == color[2])
            {
                double gray = color[0] / 255.0;
                return FormUtils.NumberToString(gray) + " " + (isFill ? "g" : "G");
            }
            var sb = new StringBuilder();
            for (int i = 0; i < color.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(FormUtils.NumberToString(color[i] / 255.0));
            }
            sb.Append(isFill ? " rg" : " RG");
            return sb.ToString();
        }

        /// <summary>pdf.js getPdfColorArray: the colour as an array of components in [0, 1], or null.</summary>
        internal static List<object> GetPdfColorArray(byte[] color)
        {
            if (color == null) return null;
            var result = new List<object>(color.Length);
            foreach (byte c in color) result.Add(c / 255.0);
            return result;
        }

        /// <summary>pdf.js createDefaultAppearance: "/Name size Tf color".</summary>
        public static string Create(DefaultAppearanceData data)
        {
            return "/" + PdfSerializer.EscapePdfName(data.FontName) + " " + JsNumberString(data.FontSize) + " Tf "
                + GetPdfColor(data.FontColor, true);
        }

        internal static string JsNumberString(double value)
        {
            return Fonts.JsNumber.ToString(value);
        }
    }
}
