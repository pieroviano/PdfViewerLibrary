// Ported from pdf.js src/display/pattern_helper.js (TilingPattern: createPatternCanvas, _renderTileCanvas,
// _getCombinedScales, getSizeAndScale, setFillAndStrokeStyleToContext, getPattern)
// (pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Project: PdfViewerLibrary.Engine.
//
// The pattern cell is rendered by a callback (the canvas renderer draws the operator list into a bitmap), folded into
// an xstep by ystep tile as pdf.js does, and the tile is repeated over the clip by sampling it with wrap-around (the
// canvas createPattern "repeat"). Left out: the dependency tracker and the transfer-map fallback. The single-tile
// drawPattern path (canSkipPatternCanvas) is done by the canvas renderer (CanvasGraphics.TryPaintTilingDirect), which
// uses this painter for everything else.
using System;
using System.Globalization;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Rendering.Agg;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Engine.Shading;

namespace PdfViewerLibrary.Engine.Rendering.Paint
{
    /// <summary>
    /// Draws the operator list of a pattern cell into <paramref name="cell"/>, a transparent BGRA bitmap.
    /// </summary>
    /// <param name="operatorList">The IR's operator list.</param>
    /// <param name="cell">The cell bitmap to draw into.</param>
    /// <param name="cellMatrix">The initial transform: pattern space to cell pixels (scale and translation, no flip).</param>
    /// <param name="bbox">The pattern /BBox in pattern space: the renderer must clip to it.</param>
    /// <param name="fillColor">
    /// The initial fill and stroke colour as "#rrggbb": black for a coloured pattern (its content selects its own
    /// colours), the pattern's colour for an uncoloured one (PaintType 2), whose colour operators must be ignored.
    /// </param>
    public delegate void PatternCellRenderer(object operatorList, DibBitmap cell, CfxMatrix cellMatrix, double[] bbox,
        string fillColor);

    /// <summary>Fills an area with a tiling pattern.</summary>
    public sealed class TilingPatternPainter
    {
        // 10in @ 300dpi shall be enough.
        public const int MaxPatternSize = 3000;
        public const int ColoredPaintType = 1;
        public const int UncoloredPaintType = 2;

        private readonly PatternCellRenderer _renderer;

        public TilingPatternPainter(PatternCellRenderer renderer)
        {
            if (renderer == null) throw new ArgumentNullException("renderer");
            _renderer = renderer;
        }

        private struct Dim
        {
            public double Scale;
            public int Size;
        }

        /// <summary>
        /// Paints the pattern over the pixels of <paramref name="clip"/> in <paramref name="target"/>.
        /// </summary>
        /// <param name="baseTransform">Default user space (the page's initial transform) to device pixels; the pattern matrix is applied before it.</param>
        public void Paint(DibBitmap target, TilingPatternIR pattern, CfxMatrix baseTransform, AggClipRgn clip, double alpha,
            bool antiAlias)
        {
            if (target == null) throw new ArgumentNullException("target");
            if (pattern == null) throw new ArgumentNullException("pattern");
            if (clip == null) throw new ArgumentNullException("clip");
            if (pattern.PaintType != ColoredPaintType && pattern.PaintType != UncoloredPaintType)
            {
                throw new FormatError("Unsupported paint type: " + pattern.PaintType);
            }
            if (!(alpha > 0))
            {
                return;
            }
            if (alpha > 1)
            {
                alpha = 1;
            }
            double xstep = Math.Abs(pattern.XStep), ystep = Math.Abs(pattern.YStep);
            double[] bbox = pattern.Bbox;
            double width = bbox[2] - bbox[0], height = bbox[3] - bbox[1];
            if (!(xstep > 0) || !(ystep > 0) || !(width > 0) || !(height > 0))
            {
                return;
            }
            double[] matrix = pattern.Matrix ?? new double[] { 1, 0, 0, 1, 0, 0 };
            double[] baseArr = PaintMath.ToArray(baseTransform);
            double[] patternToDevice = PaintMath.Multiply(matrix, baseArr);
            double[] deviceToPattern = PaintMath.Invert(patternToDevice);
            if (deviceToPattern == null)
            {
                return;
            }
            FxRect region = LayerCompositor.Region(target, clip);
            if (region.IsEmpty)
            {
                return;
            }

            DibBitmap tile;
            double scaleX, scaleY;
            BuildTile(pattern, matrix, baseArr, target, out tile, out scaleX, out scaleY);

            DibBitmap layer = LayerCompositor.CreateLayer(region.Width, region.Height);
            byte[] buf = layer.GetBuffer();
            int pitch = (int)layer.Pitch;
            byte[] tb = tile.GetBuffer();
            int tw = tile.Width, th = tile.Height, tp = (int)tile.Pitch;
            double x0 = bbox[0], y0 = bbox[1];
            // Without anti-aliasing a rotated or skewed cell is sampled bilinearly and thresholded, so thin lines do not break up.
            bool rotated = Math.Abs(patternToDevice[1]) > 1e-9 || Math.Abs(patternToDevice[2]) > 1e-9;
            for (int py = region.Top; py < region.Bottom; py++)
            {
                int rowOffset = (py - region.Top) * pitch;
                for (int px = region.Left; px < region.Right; px++)
                {
                    double ux, uy;
                    PaintMath.Apply(deviceToPattern, px + 0.5, py + 0.5, out ux, out uy);
                    double fx = (ux - x0) * scaleX, fy = (uy - y0) * scaleY;
                    int r, g, b, a;
                    SampleTile(tb, tp, tw, th, fx, fy, antiAlias, rotated, out r, out g, out b, out a);
                    if (a == 0)
                    {
                        continue;
                    }
                    int o = rowOffset + (px - region.Left) * 4;
                    buf[o] = (byte)b;
                    buf[o + 1] = (byte)g;
                    buf[o + 2] = (byte)r;
                    buf[o + 3] = (byte)a;
                }
            }
            LayerCompositor.Composite(target, layer, region, clip, alpha);
        }

        private static int Mod(int v, int m)
        {
            int r = v % m;
            return r < 0 ? r + m : r;
        }

        private static void SampleTile(byte[] data, int pitch, int w, int h, double fx, double fy, bool smooth, bool thresholdAlpha, out int r,
            out int g, out int b, out int a)
        {
            r = g = b = a = 0;
            if (double.IsNaN(fx) || double.IsNaN(fy))
            {
                return;
            }
            if (!smooth && !thresholdAlpha)
            {
                int ix = Mod((int)Math.Floor(fx), w), iy = Mod((int)Math.Floor(fy), h);
                int o = iy * pitch + ix * 4;
                b = data[o]; g = data[o + 1]; r = data[o + 2]; a = data[o + 3];
                return;
            }
            fx -= 0.5;
            fy -= 0.5;
            int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
            double wx = fx - x0, wy = fy - y0;
            if (wx < 1e-9) wx = 0;
            if (wy < 1e-9) wy = 0;
            double sr = 0, sg = 0, sb = 0, sa = 0, maxA = 0;
            for (int j = 0; j < 2; j++)
            {
                double wyy = j == 0 ? 1 - wy : wy;
                if (wyy == 0) continue;
                int yy = Mod(y0 + j, h);
                for (int i = 0; i < 2; i++)
                {
                    double w2 = wyy * (i == 0 ? 1 - wx : wx);
                    if (w2 == 0) continue;
                    int o = yy * pitch + Mod(x0 + i, w) * 4;
                    double ta = data[o + 3] * w2;
                    if (data[o + 3] > maxA) maxA = data[o + 3];
                    sb += data[o] * ta;
                    sg += data[o + 1] * ta;
                    sr += data[o + 2] * ta;
                    sa += ta;
                }
            }
            if (sa <= 0)
            {
                return;
            }
            b = (int)Math.Round(sb / sa);
            g = (int)Math.Round(sg / sa);
            r = (int)Math.Round(sr / sa);
            a = (int)Math.Round(sa);
            if (thresholdAlpha && !smooth)
            {
                a = sa >= 0.25 * maxA ? (int)maxA : 0; // keeps the cell's own alpha
            }
        }

        private static Dim GetSizeAndScale(double step, int realOutputSize, double scale)
        {
            // Use the destination canvas's size if it is bigger than the hard-coded limit.
            int maxSize = Math.Max(MaxPatternSize, realOutputSize);
            double sz = Math.Ceiling(step * scale);
            int size;
            if (!(sz < maxSize))
            {
                size = maxSize;
            }
            else
            {
                size = sz < 1 ? 1 : (int)sz;
                scale = size / step;
            }
            return new Dim { Scale = scale, Size = size };
        }

        /// <summary>pdf.js <c>createPatternCanvas</c>.</summary>
        private void BuildTile(TilingPatternIR p, double[] matrix, double[] baseArr, DibBitmap target, out DibBitmap result,
            out double scaleX, out double scaleY)
        {
            double x0 = p.Bbox[0], y0 = p.Bbox[1], x1 = p.Bbox[2], y1 = p.Bbox[3];
            double width = x1 - x0, height = y1 - y0;
            double xstep = Math.Abs(p.XStep), ystep = Math.Abs(p.YStep);

            double m0, m1, b0, b1;
            PaintMath.SingularScale(matrix, out m0, out m1);
            PaintMath.SingularScale(baseArr, out b0, out b1);
            double combinedScaleX = m0 * b0, combinedScaleY = m1 * b1;

            // Use width and height values that are as close as possible to the end result when the pattern is used.
            double canvasWidth = width, canvasHeight = height;
            bool redrawHorizontally = false, redrawVertically = false;
            if (Math.Ceiling(xstep * combinedScaleX) >= Math.Ceiling(width * combinedScaleX))
            {
                canvasWidth = xstep;
            }
            else
            {
                redrawHorizontally = true;
            }
            if (Math.Ceiling(ystep * combinedScaleY) >= Math.Ceiling(height * combinedScaleY))
            {
                canvasHeight = ystep;
            }
            else
            {
                redrawVertically = true;
            }

            Dim dimx = GetSizeAndScale(canvasWidth, target.Width, combinedScaleX);
            Dim dimy = GetSizeAndScale(canvasHeight, target.Height, combinedScaleY);
            DibBitmap image = RenderTile(p, dimx, dimy);

            if (redrawHorizontally || redrawVertically)
            {
                // The tile is overlapping itself, so we create a new tile with dimensions xstep * ystep and draw the
                // overlapping parts of the original tile on it.
                if (redrawHorizontally)
                {
                    canvasWidth = xstep;
                }
                if (redrawVertically)
                {
                    canvasHeight = ystep;
                }
                Dim dimx2 = GetSizeAndScale(canvasWidth, target.Width, combinedScaleX);
                Dim dimy2 = GetSizeAndScale(canvasHeight, target.Height, combinedScaleY);
                int xSize = dimx2.Size, ySize = dimy2.Size;
                DibBitmap tile2 = LayerCompositor.CreateLayer(xSize, ySize);
                int ii = redrawHorizontally
                    ? (int)Math.Min(Math.Floor(width / xstep), Math.Ceiling(image.Width / (double)xSize))
                    : 0;
                int jj = redrawVertically
                    ? (int)Math.Min(Math.Floor(height / ystep), Math.Ceiling(image.Height / (double)ySize))
                    : 0;

                // Fold rows, then columns. Descending indices draw the origin tile last.
                DibBitmap rowSource = image;
                if (redrawVertically)
                {
                    DibBitmap band = LayerCompositor.CreateLayer(image.Width, ySize);
                    for (int j = jj; j >= 0; j--)
                    {
                        band.CompositeBitmap(0, 0, image.Width, ySize, image, 0, ySize * j, BlendMode.Normal);
                    }
                    rowSource = band;
                }
                for (int i = ii; i >= 0; i--)
                {
                    tile2.CompositeBitmap(0, 0, xSize, ySize, rowSource, xSize * i, 0, BlendMode.Normal);
                }
                result = tile2;
                scaleX = dimx2.Scale;
                scaleY = dimy2.Scale;
                return;
            }
            result = image;
            scaleX = dimx.Scale;
            scaleY = dimy.Scale;
        }

        /// <summary>pdf.js <c>_renderTileCanvas</c>.</summary>
        private DibBitmap RenderTile(TilingPatternIR p, Dim dimx, Dim dimy)
        {
            DibBitmap cell = LayerCompositor.CreateLayer(dimx.Size, dimy.Size);
            var m = new CfxMatrix((float)dimx.Scale, 0, 0, (float)dimy.Scale, (float)(-dimx.Scale * p.Bbox[0]),
                (float)(-dimy.Scale * p.Bbox[1]));
            _renderer(p.OperatorList, cell, m, p.Bbox, FillColorOf(p));
            // The cell holds the pattern bbox only: whatever the renderer drew beyond it is dropped.
            ClearOutside(cell, (int)Math.Ceiling(dimx.Scale * (p.Bbox[2] - p.Bbox[0])),
                (int)Math.Ceiling(dimy.Scale * (p.Bbox[3] - p.Bbox[1])));
            return cell;
        }

        private static void ClearOutside(DibBitmap cell, int keepWidth, int keepHeight)
        {
            byte[] buf = cell.GetBuffer();
            int pitch = (int)cell.Pitch;
            for (int row = 0; row < cell.Height; row++)
            {
                int start = row >= keepHeight ? 0 : Math.Min(cell.Width, keepWidth);
                int count = cell.Width - start;
                if (count > 0)
                {
                    Array.Clear(buf, row * pitch + start * 4, count * 4);
                }
            }
        }

        /// <summary>pdf.js <c>setFillAndStrokeStyleToContext</c>: the colour a cell starts with.</summary>
        internal static string FillColorOf(TilingPatternIR p)
        {
            switch (p.PaintType)
            {
                case ColoredPaintType:
                    // The cell starts from the initial graphics state of its parent content stream, hence black.
                    return "#000000";
                case UncoloredPaintType:
                    return ColorToHex(p.Color);
                default:
                    throw new FormatError("Unsupported paint type: " + p.PaintType);
            }
        }

        private static string ColorToHex(object color)
        {
            string s = color as string;
            if (s != null)
            {
                return s;
            }
            var bytes = color as byte[];
            var ints = color as int[];
            var doubles = color as double[];
            if (bytes != null && bytes.Length >= 3) return Hex(bytes[0], bytes[1], bytes[2]);
            if (ints != null && ints.Length >= 3) return Hex(ints[0], ints[1], ints[2]);
            if (doubles != null && doubles.Length >= 3) return Hex((int)doubles[0], (int)doubles[1], (int)doubles[2]);
            var list = color as System.Collections.IList;
            if (list != null && list.Count >= 3)
            {
                var c = new int[3];
                for (int i = 0; i < 3; i++)
                {
                    c[i] = Math.Max(0, Math.Min(255, (int)Math.Round(PdfNumber.ToDouble(list[i]))));
                }
                return Hex(c[0], c[1], c[2]);
            }
            return "#000000";
        }

        private static string Hex(int r, int g, int b)
        {
            return "#" + r.ToString("x2", CultureInfo.InvariantCulture) + g.ToString("x2", CultureInfo.InvariantCulture) +
                b.ToString("x2", CultureInfo.InvariantCulture);
        }
    }
}
