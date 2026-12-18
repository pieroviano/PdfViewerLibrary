// Part of PdfViewerLibrary.Engine, the C# PDF engine. Original code: the front end between the page renderer and the
// FreeType 2.4.3 port (FT_Set_Char_Size / FT_Set_Transform / FT_Load_Glyph / FT_Render_Glyph in one call), with a glyph cache.
using System;
using PdfViewerLibrary.Engine.FreeType;
using PdfViewerLibrary.Engine.FreeType.Raster;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Engine.Rendering;

namespace PdfViewerLibrary.Engine.Rendering.Canvas
{
    /// <summary>One glyph to load and render: size in 26.6 pixels, the 16.16 residual transform and the pen's subpixel origin (26.6).</summary>
    internal struct GlyphRequest
    {
        public FtFontFace Face;
        public int GlyphId;
        public int Width26, Height26;

        /// <summary>The face transform (FT_Set_Transform) applied to the hinted outline; y up.</summary>
        public FtMatrix Matrix;

        public FtHintMode Hint;
        public FtTarget Target;

        /// <summary>Render with the monochrome scan converter (otherwise 256 grays).</summary>
        public bool MonoRaster;

        /// <summary>With gray rendering, threshold the coverage at 50 % (aliased text from the smooth rasterizer).</summary>
        public bool Threshold;

        public int OriginX, OriginY;

        public bool IsIdentityMatrix { get { return Matrix.Xx == 0x10000 && Matrix.Yy == 0x10000 && Matrix.Xy == 0 && Matrix.Yx == 0; } }
    }

    internal static class GlyphRasterizer
    {
        private const int OutlineMarker = int.MinValue;

        /// <summary>FT_Load_Glyph accepts the auto-hinter only for a transform that is a slant or a multiple of 90 degrees.</summary>
        internal static bool AutoHintAllowed(FtMatrix m)
        {
            return (m.Yx == 0 && m.Xx != 0) || (m.Xx == 0 && m.Yx != 0);
        }

        private static GlyphKey KeyOf(GlyphRequest r, bool outlineOnly)
        {
            var k = new GlyphKey
            {
                Face = r.Face.Id,
                GlyphId = r.GlyphId,
                Width26 = r.Width26,
                Height26 = r.Height26,
                Mode = ((int)r.Hint) | ((int)r.Target << 4)
            };
            if (outlineOnly)
            {
                k.OriginX = OutlineMarker;
                return k;
            }
            k.Xx = r.Matrix.Xx; k.Xy = r.Matrix.Xy; k.Yx = r.Matrix.Yx; k.Yy = r.Matrix.Yy;
            k.OriginX = r.OriginX;
            k.OriginY = r.OriginY;
            k.Mode |= (r.MonoRaster ? 0x100 : 0) | (r.Threshold ? 0x200 : 0);
            return k;
        }

        /// <summary>The hinted (unrendered, untransformed) outline of a glyph; null when it cannot be loaded. Never modify it.</summary>
        public static FtOutline GetOutline(GlyphBitmapCache cache, GlyphRequest r)
        {
            GlyphRequest rr = r;
            return cache.GetOrAdd(KeyOf(r, true), delegate
            {
                FtOutline o;
                if (!rr.Face.Load(rr.GlyphId, rr.Width26, rr.Height26, rr.Hint, rr.Target, AutoHintAllowed(rr.Matrix), out o)) return EmptyOutline;
                return o;
            }, o => (long)o.NPoints * 9 + o.NContours * 2);
        }

        private static readonly FtOutline EmptyOutline = new FtOutline();

        /// <summary>The rendered bitmap; null when the glyph cannot be loaded or rendered (the caller draws the plain outline).</summary>
        public static GlyphBitmap GetBitmap(GlyphBitmapCache cache, GlyphRequest r)
        {
            GlyphRequest rr = r;
            GlyphBitmap result = cache.GetOrAdd(KeyOf(r, false), delegate { return Render(cache, rr); }, b => b.Mask == null ? 0 : (long)b.Width * b.Height);
            return result.Left == int.MinValue ? null : result;
        }

        private static readonly GlyphBitmap Failed = new GlyphBitmap { Left = int.MinValue };

        private static GlyphBitmap Render(GlyphBitmapCache cache, GlyphRequest r)
        {
            FtOutline hinted = GetOutline(cache, r);
            if (hinted == null || hinted.NPoints == 0 && ReferenceEquals(hinted, EmptyOutline)) return Failed;
            FtOutline outline = hinted;
            if (hinted.NPoints > 0 && !r.IsIdentityMatrix)
            {
                outline = hinted.Clone();
                FtMatrix m = r.Matrix;
                FtOutlineOps.FT_Outline_Transform(outline, ref m);
            }
            if (outline.NPoints == 0) return new GlyphBitmap();

            FtRenderMode mode = r.MonoRaster ? FtRenderMode.Mono : FtRenderMode.Normal;
            FtRenderedGlyph g;
            if (FtRenderer.Render(outline, mode, new FtVector(r.OriginX, r.OriginY), out g) != 0 || g == null || g.Bitmap == null) return Failed;

            FtBitmap bm = g.Bitmap;
            if (bm.Width <= 0 || bm.Rows <= 0) return new GlyphBitmap();
            var mask = new DibBitmap();
            if (!mask.Create(bm.Width, bm.Rows, FxDibFormat.Mask8bpp)) return Failed;
            byte[] dst = mask.GetBuffer();
            int pitch = (int)mask.Pitch;
            byte[] src = bm.Buffer;
            int spitch = bm.Pitch;
            int srow0 = spitch < 0 ? (bm.Rows - 1) * -spitch : 0;
            for (int y = 0; y < bm.Rows; y++)
            {
                int s = srow0 + y * spitch, d = y * pitch;
                if (bm.PixelMode == FtPixelMode.Mono)
                {
                    for (int x = 0; x < bm.Width; x++)
                        dst[d + x] = (src[s + (x >> 3)] & (0x80 >> (x & 7))) != 0 ? (byte)255 : (byte)0;
                }
                else if (r.Threshold)
                {
                    for (int x = 0; x < bm.Width; x++) dst[d + x] = src[s + x] >= 128 ? (byte)255 : (byte)0;
                }
                else
                {
                    Buffer.BlockCopy(src, s, dst, d, bm.Width);
                }
            }
            return new GlyphBitmap { Mask = mask, Left = g.Left, Top = g.Top, Width = bm.Width, Height = bm.Rows };
        }

        /// <summary>True for the marker <see cref="GetOutline"/> returns when the glyph cannot be loaded.</summary>
        public static bool IsFailure(FtOutline o)
        {
            return ReferenceEquals(o, EmptyOutline);
        }

        /// <summary>The outline as a path in em units (y up): 26.6 pixels divided by 64 and by the pixels per em.</summary>
        public static CfxPath ToPath(FtOutline outline, double xPpem, double yPpem)
        {
            var b = new PathBuilder(1.0 / (64.0 * xPpem), 1.0 / (64.0 * yPpem));
            FtOutlineOps.FT_Outline_Decompose(outline, b);
            b.Finish();
            return b.Path;
        }

        private sealed class PathBuilder : IFtOutlineFuncs
        {
            public readonly CfxPath Path = new CfxPath();
            private readonly double _kx, _ky;
            private double _x, _y;
            private bool _open;

            public PathBuilder(double kx, double ky) { _kx = kx; _ky = ky; }

            public int Shift { get { return 0; } }
            public int Delta { get { return 0; } }

            private CfxPointF P(FtVector v) { return new CfxPointF((float)(v.X * _kx), (float)(v.Y * _ky)); }

            public void Finish()
            {
                if (_open) Path.ClosePath();
                _open = false;
            }

            public int MoveTo(ref FtVector to)
            {
                Finish();
                Path.AppendPoint(P(to), CfxPointType.Move);
                _x = to.X; _y = to.Y;
                _open = true;
                return 0;
            }

            public int LineTo(ref FtVector to)
            {
                Path.AppendPoint(P(to), CfxPointType.Line);
                _x = to.X; _y = to.Y;
                return 0;
            }

            public int ConicTo(ref FtVector control, ref FtVector to)
            {
                double x1 = _x + 2.0 / 3.0 * (control.X - _x), y1 = _y + 2.0 / 3.0 * (control.Y - _y);
                double x2 = to.X + 2.0 / 3.0 * (control.X - to.X), y2 = to.Y + 2.0 / 3.0 * (control.Y - to.Y);
                Path.AppendPoint(new CfxPointF((float)(x1 * _kx), (float)(y1 * _ky)), CfxPointType.Bezier);
                Path.AppendPoint(new CfxPointF((float)(x2 * _kx), (float)(y2 * _ky)), CfxPointType.Bezier);
                Path.AppendPoint(P(to), CfxPointType.Bezier);
                _x = to.X; _y = to.Y;
                return 0;
            }

            public int CubicTo(ref FtVector control1, ref FtVector control2, ref FtVector to)
            {
                Path.AppendPoint(P(control1), CfxPointType.Bezier);
                Path.AppendPoint(P(control2), CfxPointType.Bezier);
                Path.AppendPoint(P(to), CfxPointType.Bezier);
                _x = to.X; _y = to.Y;
                return 0;
            }
        }
    }
}
