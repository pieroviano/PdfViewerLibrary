// Ported from pdf.js src/display/pattern_helper.js (drawTriangle, MeshShadingPattern._createMeshCanvas and getPattern)
// (pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
//
// The Gouraud triangle rasteriser and the mesh canvas (scale, border, background) follow pdf.js. The canvas
// createPattern("no-repeat") draw is replaced by a bilinear (nearest when not anti-aliased) sampler over the mesh
// canvas. Left out: the WebGPU path (drawMeshWithGPU) and the transfer-map fallback.
using System;

namespace PdfViewerLibrary.Engine.Rendering.Paint
{
    /// <summary>The raster of a mesh shading in its own (scaled) space, as pdf.js' temporary mesh canvas.</summary>
    internal sealed class MeshCanvas
    {
        // We need to keep transparent border around our pattern for fill().
        public const int BorderSize = 2;
        // we will increase scale on some weird factor to let antialiasing take care of "rough" edges.
        private const double ExpectedScale = 1.1;
        // MAX_PATTERN_SIZE is used to avoid OOM situation.
        private const int MaxPatternSize = 3000;

        /// <summary>RGBA, <see cref="PaddedWidth"/> x <see cref="PaddedHeight"/> pixels, non-premultiplied.</summary>
        public byte[] Data;
        public int PaddedWidth, PaddedHeight;

        /// <summary>Mesh space position of the top left corner of the padded canvas.</summary>
        public double OffsetX, OffsetY;
        public double ScaleX, ScaleY;

        /// <summary>pdf.js <c>_createMeshCanvas</c>; <paramref name="scale0"/>/<paramref name="scale1"/> are the combined scale.</summary>
        public static MeshCanvas Create(float[] coords, byte[] colors, int vertexCount, double[] bounds, double scale0,
            double scale1, byte[] backgroundColor)
        {
            double offsetX = Math.Floor(bounds[0]);
            double offsetY = Math.Floor(bounds[1]);
            double boundsWidth = Math.Ceiling(bounds[2]) - offsetX;
            double boundsHeight = Math.Ceiling(bounds[3]) - offsetY;

            // Ensure that the shading has non-zero width and height (fixes issue17848.pdf).
            int width = SizeOf(boundsWidth * scale0 * ExpectedScale);
            int height = SizeOf(boundsHeight * scale1 * ExpectedScale);
            double scaleX = boundsWidth != 0 ? boundsWidth / width : 1;
            double scaleY = boundsHeight != 0 ? boundsHeight / height : 1;

            var data = new byte[width * height * 4];
            if (backgroundColor != null)
            {
                for (int i = 0; i < data.Length; i += 4)
                {
                    data[i] = backgroundColor[0];
                    data[i + 1] = backgroundColor[1];
                    data[i + 2] = backgroundColor[2];
                    data[i + 3] = 255;
                }
            }
            double ox = -offsetX, oy = -offsetY, sx = 1 / scaleX, sy = 1 / scaleY;
            for (int i = 0; i + 2 < vertexCount; i += 3)
            {
                DrawTriangle(data, width, height, coords, colors, ox, oy, sx, sy, i, i + 1, i + 2, i, i + 1, i + 2);
            }

            int pw = width + BorderSize * 2, ph = height + BorderSize * 2;
            var padded = new byte[pw * ph * 4];
            for (int row = 0; row < height; row++)
            {
                Buffer.BlockCopy(data, row * width * 4, padded, ((row + BorderSize) * pw + BorderSize) * 4, width * 4);
            }
            return new MeshCanvas
            {
                Data = padded,
                PaddedWidth = pw,
                PaddedHeight = ph,
                OffsetX = offsetX - BorderSize * scaleX,
                OffsetY = offsetY - BorderSize * scaleY,
                ScaleX = scaleX,
                ScaleY = scaleY
            };
        }

        private static int SizeOf(double v)
        {
            double size = Math.Min(Math.Ceiling(Math.Abs(v)), MaxPatternSize);
            // JS: `|| 1` also catches NaN.
            return size >= 1 ? (int)size : 1;
        }

        private static int ToInt(double v)
        {
            // JS `| 0`.
            if (double.IsNaN(v)) return 0;
            if (v > int.MaxValue) return int.MaxValue;
            if (v < int.MinValue) return int.MinValue;
            return (int)v;
        }

        /// <summary>pdf.js <c>drawTriangle</c>: a very basic Gouraud-shaded triangle rasterisation algorithm.</summary>
        internal static void DrawTriangle(byte[] bytes, int dataWidth, int dataHeight, float[] coords, byte[] colors,
            double offsetX, double offsetY, double scaleX, double scaleY, int p1, int p2, int p3, int c1, int c2, int c3)
        {
            int rowSize = dataWidth * 4;
            int tmp;
            if (coords[p1 * 2 + 1] > coords[p2 * 2 + 1])
            {
                tmp = p1; p1 = p2; p2 = tmp;
                tmp = c1; c1 = c2; c2 = tmp;
            }
            if (coords[p2 * 2 + 1] > coords[p3 * 2 + 1])
            {
                tmp = p2; p2 = p3; p3 = tmp;
                tmp = c2; c2 = c3; c3 = tmp;
            }
            if (coords[p1 * 2 + 1] > coords[p2 * 2 + 1])
            {
                tmp = p1; p1 = p2; p2 = tmp;
                tmp = c1; c1 = c2; c2 = tmp;
            }
            double x1 = (coords[p1 * 2] + offsetX) * scaleX;
            double y1 = (coords[p1 * 2 + 1] + offsetY) * scaleY;
            double x2 = (coords[p2 * 2] + offsetX) * scaleX;
            double y2 = (coords[p2 * 2 + 1] + offsetY) * scaleY;
            double x3 = (coords[p3 * 2] + offsetX) * scaleX;
            double y3 = (coords[p3 * 2 + 1] + offsetY) * scaleY;
            if (y1 >= y3)
            {
                return;
            }
            double c1r = colors[c1 * 4], c1g = colors[c1 * 4 + 1], c1b = colors[c1 * 4 + 2];
            double c2r = colors[c2 * 4], c2g = colors[c2 * 4 + 1], c2b = colors[c2 * 4 + 2];
            double c3r = colors[c3 * 4], c3g = colors[c3 * 4 + 1], c3b = colors[c3 * 4 + 2];

            int minY = (int)Math.Max(0, PaintMath.JsRound(y1));
            int maxY = (int)Math.Min(dataHeight - 1, PaintMath.JsRound(y3));
            double xa, car, cag, cab;
            double xb, cbr, cbg, cbb;
            for (int y = minY; y <= maxY; y++)
            {
                double k;
                if (y < y2)
                {
                    k = y < y1 ? 0 : (y1 - y) / (y1 - y2);
                    xa = x1 - (x1 - x2) * k;
                    car = c1r - (c1r - c2r) * k;
                    cag = c1g - (c1g - c2g) * k;
                    cab = c1b - (c1b - c2b) * k;
                }
                else
                {
                    if (y > y3)
                    {
                        k = 1;
                    }
                    else if (y2 == y3)
                    {
                        k = 0;
                    }
                    else
                    {
                        k = (y2 - y) / (y2 - y3);
                    }
                    xa = x2 - (x2 - x3) * k;
                    car = c2r - (c2r - c3r) * k;
                    cag = c2g - (c2g - c3g) * k;
                    cab = c2b - (c2b - c3b) * k;
                }

                if (y < y1)
                {
                    k = 0;
                }
                else if (y > y3)
                {
                    k = 1;
                }
                else
                {
                    k = (y1 - y) / (y1 - y3);
                }
                xb = x1 - (x1 - x3) * k;
                cbr = c1r - (c1r - c3r) * k;
                cbg = c1g - (c1g - c3g) * k;
                cbb = c1b - (c1b - c3b) * k;
                int minX = (int)Math.Max(0, PaintMath.JsRound(Math.Min(xa, xb)));
                int maxX = (int)Math.Min(dataWidth - 1, PaintMath.JsRound(Math.Max(xa, xb)));
                double span = xa - xb;
                int j = rowSize * y + minX * 4;
                for (int x = minX; x <= maxX; x++)
                {
                    k = span != 0 ? (xa - x) / span : 0;
                    if (k < 0)
                    {
                        k = 0;
                    }
                    else if (k > 1)
                    {
                        k = 1;
                    }
                    bytes[j++] = (byte)ToInt(car - (car - cbr) * k);
                    bytes[j++] = (byte)ToInt(cag - (cag - cbg) * k);
                    bytes[j++] = (byte)ToInt(cab - (cab - cbb) * k);
                    bytes[j++] = 255;
                }
            }
        }

        /// <summary>
        /// Samples the canvas at the device pixel centre; <paramref name="deviceToMesh"/> maps device pixels to mesh
        /// space. Returns non-premultiplied RGBA; transparent outside the canvas.
        /// </summary>
        public void Sample(double[] deviceToMesh, int px, int py, bool smooth, out int r, out int g, out int b, out int a)
        {
            double ux, uy;
            PaintMath.Apply(deviceToMesh, px + 0.5, py + 0.5, out ux, out uy);
            double fx = (ux - OffsetX) / ScaleX;
            double fy = (uy - OffsetY) / ScaleY;
            r = g = b = a = 0;
            if (!smooth)
            {
                int ix = (int)Math.Floor(fx), iy = (int)Math.Floor(fy);
                if (double.IsNaN(fx) || double.IsNaN(fy) || ix < 0 || iy < 0 || ix >= PaddedWidth || iy >= PaddedHeight)
                {
                    return;
                }
                int o = (iy * PaddedWidth + ix) * 4;
                r = Data[o]; g = Data[o + 1]; b = Data[o + 2]; a = Data[o + 3];
                return;
            }
            fx -= 0.5;
            fy -= 0.5;
            if (double.IsNaN(fx) || double.IsNaN(fy) || fx < -1 || fy < -1 || fx >= PaddedWidth || fy >= PaddedHeight)
            {
                return;
            }
            int x0 = (int)Math.Floor(fx), y0 = (int)Math.Floor(fy);
            double wx = fx - x0, wy = fy - y0;
            double sr = 0, sg = 0, sb = 0, sa = 0;
            for (int j = 0; j < 2; j++)
            {
                int yy = y0 + j;
                if (yy < 0 || yy >= PaddedHeight) continue;
                double wyy = j == 0 ? 1 - wy : wy;
                for (int i = 0; i < 2; i++)
                {
                    int xx = x0 + i;
                    if (xx < 0 || xx >= PaddedWidth) continue;
                    double w = wyy * (i == 0 ? 1 - wx : wx);
                    int o = (yy * PaddedWidth + xx) * 4;
                    double ta = Data[o + 3] * w;
                    sr += Data[o] * ta;
                    sg += Data[o + 1] * ta;
                    sb += Data[o + 2] * ta;
                    sa += ta;
                }
            }
            if (sa <= 0)
            {
                return;
            }
            r = (int)Math.Round(sr / sa);
            g = (int)Math.Round(sg / sa);
            b = (int)Math.Round(sb / sa);
            a = (int)Math.Round(sa);
        }
    }
}
