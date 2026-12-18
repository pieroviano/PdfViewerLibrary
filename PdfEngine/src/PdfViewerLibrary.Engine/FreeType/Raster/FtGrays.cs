// Ported from FreeType 2.4.3 src/smooth/ftgrays.c (commit a5a32c15c594d57b9a512e3b50721caedb5697bc).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// The anti-aliased ("smooth") scan-line converter: an exact area/cover coverage computation per pixel cell.
//
// Integer widths follow FreeType 2.4.3 built with MSVC for Win64 (LLP64): `long` (TPos, TCoord, ...) is 32 bits and
// all arithmetic wraps; sizeof(PCell) is 8 and sizeof(TCell) is 24. These sizes fix the render pool partitioning
// (cells available per band, band size) and so when a band is split because the cell pool overflows; the result of
// a split is the same pixels, but the constants are kept identical to the C build so that even that path matches.
// Pointer arithmetic is expressed with array indices; `longjmp` on cell pool overflow is an exception.
// Left out: the `_STANDALONE_` code, the trace macros, FT_CONFIG_OPTION_PIC.
using System;

namespace PdfViewerLibrary.Engine.FreeType.Raster
{
    /// <summary>FT_Span: a horizontal run of equal coverage (x is relative to the target bitmap / clip origin).</summary>
    public struct FtSpan
    {
        public short X;
        public ushort Len;
        public byte Coverage;
    }

    /// <summary>FT_SpanFunc: receives the spans of scan line <paramref name="y"/> (the first <paramref name="count"/> entries).</summary>
    public delegate void FtSpanFunc(int y, int count, FtSpan[] spans);

    /// <summary>FT_RASTER_FLAG_* (ftimage.h).</summary>
    public static class FtRasterFlag
    {
        public const int Default = 0x0;
        public const int Aa = 0x1;
        public const int Direct = 0x2;
        public const int Clip = 0x4;
    }

    /// <summary>The smooth rasterizer (FT_Raster_Funcs ft_grays_raster).</summary>
    public sealed class FtGraysRaster
    {
        // ---- constants ----
        private const int PixelBits = 8;
        private const int OnePixel = 1 << PixelBits;
        private const int MaxCurveDeviation = 16;
        private const int MaxGraySpans = 32;

        // Render pool (FT_RENDER_POOL_SIZE) partitioning for the Win64 build, see gray_raster_reset.
        private const int PoolSize = 16384;
        private const int WorkerSize = 1616; // sizeof(TWorker)
        private const int CellSize = 24;     // sizeof(TCell)
        private const int PtrSize = 8;       // sizeof(PCell)

        private static readonly int BufferOffset = (WorkerSize + CellSize - 1) & ~(CellSize - 1);
        private static readonly int BufferSize = (PoolSize - BufferOffset) & ~(CellSize - 1);
        private static readonly int BandSize = BufferSize / (CellSize * 8);

        private sealed class CellOverflow : Exception { }

        private static readonly CellOverflow Overflow = new CellOverflow();

        // ---- worker state (TWorker) ----
        private int ex, ey;
        private int minEx, maxEx, minEy, maxEy, countEx, countEy;
        private int area, cover;
        private bool invalid;
        private int maxCells, numCells;
        private int x, y;
        private int lastEy;
        private readonly FtVector[] bezStack = new FtVector[32 * 3 + 1];
        private readonly int[] levStack = new int[32];
        private FtOutline outline;
        private FtBitmap target;
        private int clipXMin, clipYMin, clipXMax, clipYMax;
        private readonly FtSpan[] graySpans = new FtSpan[MaxGraySpans];
        private int numGraySpans;
        private FtSpanFunc renderSpan;
        private int spanY;
        private int bandSize, bandShoot;

        // Cell pool: ycells holds the head of each row's list (-1 = NULL), cells are in parallel arrays.
        private int[] ycells = new int[0];
        private int ycount;
        private int[] cellX = new int[0], cellArea = new int[0], cellCover = new int[0], cellNext = new int[0];

        private FtGraysRaster() { }

        /// <summary>
        /// gray_raster_render. <paramref name="flags"/> are FtRasterFlag bits; without Direct the coverage is written
        /// into <paramref name="target"/> (a Gray bitmap whose rows are bottom-up in the coordinate system of the
        /// outline: y = 0 is the last row for a positive pitch), with Direct the spans are passed to
        /// <paramref name="spanFunc"/> and <paramref name="clip"/> (with Clip) bounds the output. Returns 0 or an error code.
        /// </summary>
        public static int Render(FtOutline outline, FtBitmap target, int flags, FtSpanFunc spanFunc, FtBBox clip)
        {
            if (outline == null) return FtErr.Invalid_Outline;
            if (outline.NPoints == 0 || outline.NContours <= 0) return 0;
            if (outline.Contours == null || outline.Points == null) return FtErr.Invalid_Outline;
            if (outline.NPoints != outline.Contours[outline.NContours - 1] + 1) return FtErr.Invalid_Outline;

            if ((flags & FtRasterFlag.Direct) == 0)
            {
                if (target == null) return FtErr.Invalid_Argument;
                if (target.Width == 0 || target.Rows == 0) return 0;
                if (target.Buffer == null) return FtErr.Invalid_Argument;
            }
            if ((flags & FtRasterFlag.Aa) == 0) return FtErr.Cannot_Render_Glyph;

            var r = new FtGraysRaster();
            if ((flags & FtRasterFlag.Direct) == 0)
            {
                r.clipXMin = 0;
                r.clipYMin = 0;
                r.clipXMax = target.Width;
                r.clipYMax = target.Rows;
            }
            else if ((flags & FtRasterFlag.Clip) != 0)
            {
                r.clipXMin = clip.XMin;
                r.clipYMin = clip.YMin;
                r.clipXMax = clip.XMax;
                r.clipYMax = clip.YMax;
            }
            else
            {
                r.clipXMin = -32768;
                r.clipYMin = -32768;
                r.clipXMax = 32767;
                r.clipYMax = 32767;
            }

            r.outline = outline;
            r.numCells = 0;
            r.invalid = true;
            r.bandSize = BandSize;
            r.numGraySpans = 0;

            if ((flags & FtRasterFlag.Direct) != 0)
            {
                r.renderSpan = spanFunc;
            }
            else
            {
                r.target = target;
                r.renderSpan = r.GrayRenderSpan;
            }
            return r.ConvertGlyph();
        }

        // ---- cells ----

        private void ComputeCBox()
        {
            FtVector[] pts = outline.Points;
            int n = outline.NPoints;
            if (n <= 0)
            {
                minEx = maxEx = 0;
                minEy = maxEy = 0;
                return;
            }
            minEx = maxEx = pts[0].X;
            minEy = maxEy = pts[0].Y;
            for (int i = 1; i < n; i++)
            {
                int px = pts[i].X, py = pts[i].Y;
                if (px < minEx) minEx = px;
                if (px > maxEx) maxEx = px;
                if (py < minEy) minEy = py;
                if (py > maxEy) maxEy = py;
            }
            minEx = minEx >> 6;
            minEy = minEy >> 6;
            maxEx = (maxEx + 63) >> 6;
            maxEy = (maxEy + 63) >> 6;
        }

        private int FindCell()
        {
            int px = ex;
            if (px > countEx) px = countEx;

            int prev = -1; // -1: the list head is ycells[ey]
            int cell = ycells[ey];
            for (;;)
            {
                if (cell < 0 || cellX[cell] > px) break;
                if (cellX[cell] == px) return cell;
                prev = cell;
                cell = cellNext[cell];
            }

            if (numCells >= maxCells) throw Overflow;

            int c = numCells++;
            cellX[c] = px;
            cellArea[c] = 0;
            cellCover[c] = 0;
            cellNext[c] = cell;
            if (prev < 0) ycells[ey] = c; else cellNext[prev] = c;
            return c;
        }

        private void RecordCell()
        {
            if (!invalid && (area | cover) != 0)
            {
                int cell = FindCell();
                cellArea[cell] += area;
                cellCover[cell] += cover;
            }
        }

        private void SetCell(int cx, int cy)
        {
            cy -= minEy;
            if (cx > maxEx) cx = maxEx;
            cx -= minEx;
            if (cx < 0) cx = -1;

            if (cx != ex || cy != ey)
            {
                if (!invalid) RecordCell();
                area = 0;
                cover = 0;
            }

            ex = cx;
            ey = cy;
            invalid = (uint)cy >= (uint)countEy || cx >= countEx;
        }

        private void StartCell(int cx, int cy)
        {
            if (cx > maxEx) cx = maxEx;
            if (cx < minEx) cx = minEx - 1;

            area = 0;
            cover = 0;
            ex = cx - minEx;
            ey = cy - minEy;
            lastEy = cy << PixelBits;
            invalid = false;

            SetCell(cx, cy);
        }

        // ---- line rendering ----

        private void RenderScanline(int cy, int x1, int y1, int x2, int y2)
        {
            int ex1, ex2, fx1, fx2, delta, mod, lift, rem;
            int p, first, dx;
            int incr;

            dx = x2 - x1;

            ex1 = x1 >> PixelBits;
            ex2 = x2 >> PixelBits;
            fx1 = x1 - (ex1 << PixelBits);
            fx2 = x2 - (ex2 << PixelBits);

            // trivial case: only the cell changes
            if (y1 == y2)
            {
                SetCell(ex2, cy);
                return;
            }

            // everything is located in a single cell
            if (ex1 == ex2)
            {
                delta = y2 - y1;
                area += (fx1 + fx2) * delta;
                cover += delta;
                return;
            }

            // ok, we'll have to render a run of adjacent cells on the same scanline
            p = (OnePixel - fx1) * (y2 - y1);
            first = OnePixel;
            incr = 1;

            if (dx < 0)
            {
                p = fx1 * (y2 - y1);
                first = 0;
                incr = -1;
                dx = -dx;
            }

            delta = p / dx;
            mod = p % dx;
            if (mod < 0)
            {
                delta--;
                mod += dx;
            }

            area += (fx1 + first) * delta;
            cover += delta;

            ex1 += incr;
            SetCell(ex1, cy);
            y1 += delta;

            if (ex1 != ex2)
            {
                p = OnePixel * (y2 - y1 + delta);
                lift = p / dx;
                rem = p % dx;
                if (rem < 0)
                {
                    lift--;
                    rem += dx;
                }

                mod -= dx;

                while (ex1 != ex2)
                {
                    delta = lift;
                    mod += rem;
                    if (mod >= 0)
                    {
                        mod -= dx;
                        delta++;
                    }

                    area += OnePixel * delta;
                    cover += delta;
                    y1 += delta;
                    ex1 += incr;
                    SetCell(ex1, cy);
                }
            }

            delta = y2 - y1;
            area += (fx2 + OnePixel - first) * delta;
            cover += delta;
        }

        private void RenderLine(int toX, int toY)
        {
            int ey1, ey2, fy1, fy2, mod;
            int dx, dy, px, x2;
            int p, first;
            int delta, rem, lift, incr;

            ey1 = lastEy >> PixelBits;
            ey2 = toY >> PixelBits;
            fy1 = y - lastEy;
            fy2 = toY - (ey2 << PixelBits);

            dx = toX - x;
            dy = toY - y;

            // perform vertical clipping
            {
                int min = ey1, max = ey2;
                if (ey1 > ey2)
                {
                    min = ey2;
                    max = ey1;
                }
                if (min >= maxEy || max < minEy) goto End;
            }

            // everything is on a single scanline
            if (ey1 == ey2)
            {
                RenderScanline(ey1, x, fy1, toX, fy2);
                goto End;
            }

            incr = 1;

            // vertical line - avoid calling gray_render_scanline
            if (dx == 0)
            {
                int cx = x >> PixelBits;
                int twoFx = (x - (cx << PixelBits)) << 1;
                int area2;

                first = OnePixel;
                if (dy < 0)
                {
                    first = 0;
                    incr = -1;
                }

                delta = first - fy1;
                area += twoFx * delta;
                cover += delta;
                ey1 += incr;

                SetCell(cx, ey1);

                delta = first + first - OnePixel;
                area2 = twoFx * delta;
                while (ey1 != ey2)
                {
                    area += area2;
                    cover += delta;
                    ey1 += incr;

                    SetCell(cx, ey1);
                }

                delta = fy2 - OnePixel + first;
                area += twoFx * delta;
                cover += delta;

                goto End;
            }

            // ok, we have to render several scanlines
            p = (OnePixel - fy1) * dx;
            first = OnePixel;
            incr = 1;

            if (dy < 0)
            {
                p = fy1 * dx;
                first = 0;
                incr = -1;
                dy = -dy;
            }

            delta = p / dy;
            mod = p % dy;
            if (mod < 0)
            {
                delta--;
                mod += dy;
            }

            px = x + delta;
            RenderScanline(ey1, x, fy1, px, first);

            ey1 += incr;
            SetCell(px >> PixelBits, ey1);

            if (ey1 != ey2)
            {
                p = OnePixel * dx;
                lift = p / dy;
                rem = p % dy;
                if (rem < 0)
                {
                    lift--;
                    rem += dy;
                }
                mod -= dy;

                while (ey1 != ey2)
                {
                    delta = lift;
                    mod += rem;
                    if (mod >= 0)
                    {
                        mod -= dy;
                        delta++;
                    }

                    x2 = px + delta;
                    RenderScanline(ey1, px, OnePixel - first, x2, first);
                    px = x2;

                    ey1 += incr;
                    SetCell(px >> PixelBits, ey1);
                }
            }

            RenderScanline(ey1, px, OnePixel - first, toX, fy2);

        End:
            x = toX;
            y = toY;
            lastEy = ey2 << PixelBits;
        }

        // ---- curves ----

        private static void SplitConic(FtVector[] b, int o)
        {
            int a, c;

            b[o + 4].X = b[o + 2].X;
            c = b[o + 1].X;
            a = b[o + 3].X = (b[o + 2].X + c) / 2;
            c = b[o + 1].X = (b[o + 0].X + c) / 2;
            b[o + 2].X = (a + c) / 2;

            b[o + 4].Y = b[o + 2].Y;
            c = b[o + 1].Y;
            a = b[o + 3].Y = (b[o + 2].Y + c) / 2;
            c = b[o + 1].Y = (b[o + 0].Y + c) / 2;
            b[o + 2].Y = (a + c) / 2;
        }

        private void RenderConic(ref FtVector control, ref FtVector to)
        {
            int dx, dy;
            int top, level;
            int arc;

            dx = (x >> 2) + to.X - (control.X << 1);
            if (dx < 0) dx = -dx;
            dy = (y >> 2) + to.Y - (control.Y << 1);
            if (dy < 0) dy = -dy;
            if (dx < dy) dx = dy;

            // We can calculate the number of necessary bisections because each bisection predictably reduces deviation exactly 4-fold.
            if (dx <= MaxCurveDeviation)
            {
                RenderLine(to.X << 2, to.Y << 2);
                return;
            }

            level = 1;
            dx /= MaxCurveDeviation;
            while (dx > 1)
            {
                dx >>= 2;
                level++;
            }

            // We can calculate the number of necessary bisections ... and the stack.
            arc = 0;
            top = 0;
            levStack[0] = level;

            bezStack[0].X = to.X << 2;
            bezStack[0].Y = to.Y << 2;
            bezStack[1].X = control.X << 2;
            bezStack[1].Y = control.Y << 2;
            bezStack[2].X = x;
            bezStack[2].Y = y;

            while (top >= 0)
            {
                level = levStack[top];
                if (level > 1)
                {
                    // check that the arc crosses the current band
                    int min, max, yy;

                    min = max = bezStack[arc].Y;

                    yy = bezStack[arc + 1].Y;
                    if (yy < min) min = yy;
                    if (yy > max) max = yy;

                    yy = bezStack[arc + 2].Y;
                    if (yy < min) min = yy;
                    if (yy > max) max = yy;

                    if ((min >> PixelBits) >= maxEy || (max >> PixelBits) < minEy)
                        goto Draw;

                    SplitConic(bezStack, arc);
                    arc += 2;
                    top++;
                    levStack[top] = levStack[top - 1] = level - 1;
                    continue;
                }

            Draw:
                RenderLine(bezStack[arc].X, bezStack[arc].Y);
                top--;
                arc -= 2;
            }
        }

        private static void SplitCubic(FtVector[] b, int o)
        {
            int a, c, d, e;

            b[o + 6].X = b[o + 3].X;
            c = b[o + 1].X;
            d = b[o + 2].X;
            b[o + 1].X = a = (b[o + 0].X + c) / 2;
            b[o + 5].X = e = (b[o + 3].X + d) / 2;
            c = (c + d) / 2;
            b[o + 2].X = a = (a + c) / 2;
            b[o + 4].X = e = (e + c) / 2;
            b[o + 3].X = (a + e) / 2;

            b[o + 6].Y = b[o + 3].Y;
            c = b[o + 1].Y;
            d = b[o + 2].Y;
            b[o + 1].Y = a = (b[o + 0].Y + c) / 2;
            b[o + 5].Y = e = (b[o + 3].Y + d) / 2;
            c = (c + d) / 2;
            b[o + 2].Y = a = (a + c) / 2;
            b[o + 4].Y = e = (e + c) / 2;
            b[o + 3].Y = (a + e) / 2;
        }

        private void RenderCubic(ref FtVector control1, ref FtVector control2, ref FtVector to)
        {
            int arc = 0;

            bezStack[0].X = to.X << 2;
            bezStack[0].Y = to.Y << 2;
            bezStack[1].X = control2.X << 2;
            bezStack[1].Y = control2.Y << 2;
            bezStack[2].X = control1.X << 2;
            bezStack[2].Y = control1.Y << 2;
            bezStack[3].X = x;
            bezStack[3].Y = y;

            // short-cut the arc that crosses the current band
            for (;;)
            {
                int min, max, yy;

                min = max = bezStack[arc].Y;

                yy = bezStack[arc + 1].Y;
                if (yy < min) min = yy;
                if (yy > max) max = yy;

                yy = bezStack[arc + 2].Y;
                if (yy < min) min = yy;
                if (yy > max) max = yy;

                yy = bezStack[arc + 3].Y;
                if (yy < min) min = yy;
                if (yy > max) max = yy;

                if ((min >> PixelBits) >= maxEy || (max >> PixelBits) < minEy)
                    goto Draw;

                {
                    int dx, dy, dxA, dyA;
                    int dx1, dy1, dx2, dy2;
                    int L, s, sLimit;

                    // dx and dy are x and y components of the P0-P3 chord vector.
                    dx = bezStack[arc + 3].X - bezStack[arc].X;
                    dy = bezStack[arc + 3].Y - bezStack[arc].Y;

                    dxA = Math.Abs(dx);
                    dyA = Math.Abs(dy);

                    // L is an (under)estimate of the Euclidean distance P0-P3.
                    L = (236 * Math.Max(dxA, dyA) + 97 * Math.Min(dxA, dyA)) >> 8;

                    // avoid possible arithmetic overflow below by splitting
                    if (L > 32767) goto Split;

                    // max deviation may be as much as (s/L) * 3/4 (if Hain's v = 1).
                    sLimit = L * (int)(MaxCurveDeviation / 0.75);

                    // s is L * the perpendicular distance from P1 to the line P0-P3.
                    dx1 = bezStack[arc + 1].X - bezStack[arc].X;
                    dy1 = bezStack[arc + 1].Y - bezStack[arc].Y;
                    s = Math.Abs(dy * dx1 - dx * dy1);
                    if (s > sLimit) goto Split;

                    // s is L * the perpendicular distance from P2 to the line P0-P3.
                    dx2 = bezStack[arc + 2].X - bezStack[arc].X;
                    dy2 = bezStack[arc + 2].Y - bezStack[arc].Y;
                    s = Math.Abs(dy * dx2 - dx * dy2);
                    if (s > sLimit) goto Split;

                    // Split super curvy segments where the off points are so far from the chord that the angles P0-P1-P3 or P0-P2-P3 become acute.
                    if (dy * dy1 + dx * dx1 < 0
                        || dy * dy2 + dx * dx2 < 0
                        || dy * (bezStack[arc + 3].Y - bezStack[arc + 1].Y) + dx * (bezStack[arc + 3].X - bezStack[arc + 1].X) < 0
                        || dy * (bezStack[arc + 3].Y - bezStack[arc + 2].Y) + dx * (bezStack[arc + 3].X - bezStack[arc + 2].X) < 0)
                        goto Split;

                    // no reason to split
                    goto Draw;
                }

            Split:
                SplitCubic(bezStack, arc);
                arc += 3;
                continue;

            Draw:
                RenderLine(bezStack[arc].X, bezStack[arc].Y);

                if (arc == 0) return;
                arc -= 3;
            }
        }

        // ---- outline callbacks ----

        private sealed class Funcs : IFtOutlineFuncs
        {
            private readonly FtGraysRaster r;

            public Funcs(FtGraysRaster r) { this.r = r; }

            public int Shift { get { return 0; } }
            public int Delta { get { return 0; } }

            public int MoveTo(ref FtVector to)
            {
                r.RecordCell();

                int px = to.X << 2;
                int py = to.Y << 2;
                r.StartCell(px >> PixelBits, py >> PixelBits);

                r.x = px;
                r.y = py;
                return 0;
            }

            public int LineTo(ref FtVector to)
            {
                r.RenderLine(to.X << 2, to.Y << 2);
                return 0;
            }

            public int ConicTo(ref FtVector control, ref FtVector to)
            {
                r.RenderConic(ref control, ref to);
                return 0;
            }

            public int CubicTo(ref FtVector control1, ref FtVector control2, ref FtVector to)
            {
                r.RenderCubic(ref control1, ref control2, ref to);
                return 0;
            }
        }

        // ---- sweep ----

        // gray_render_span: writes a run into the target bitmap.
        private void GrayRenderSpan(int row, int count, FtSpan[] spans)
        {
            byte[] buf = target.Buffer;
            int p = -row * target.Pitch;
            if (target.Pitch >= 0) p += (int)((uint)(target.Rows - 1) * (uint)target.Pitch);

            for (int i = 0; i < count; i++)
            {
                byte coverage = spans[i].Coverage;
                if (coverage != 0)
                {
                    int q = p + spans[i].X;
                    int end = q + spans[i].Len;
                    while (q < end) buf[q++] = coverage;
                }
            }
        }

        private void Hline(int hx, int hy, int harea, int acount)
        {
            int count;
            int coverage;

            // compute the coverage line's coverage, depending on the outline fill rule
            coverage = harea >> (PixelBits * 2 + 1 - 8); // use range 0..256
            if (coverage < 0) coverage = -coverage;

            if ((outline.Flags & FtConst.OutlineEvenOddFill) != 0)
            {
                coverage &= 511;

                if (coverage > 256)
                    coverage = 512 - coverage;
                else if (coverage == 256)
                    coverage = 255;
            }
            else
            {
                // normal non-zero winding rule
                if (coverage >= 256) coverage = 255;
            }

            hy += minEy;
            hx += minEx;

            // FT_Span.x is a 16-bit short, so limit our coordinates appropriately
            if (hx >= 32767) hx = 32767;

            // FT_Span has an `int' y field
            if (hy >= int.MaxValue) hy = int.MaxValue;

            if (coverage != 0)
            {
                // see whether we can add this span to the current list
                count = numGraySpans;
                int span = count - 1;
                if (count > 0
                    && spanY == hy
                    && graySpans[span].X + graySpans[span].Len == hx
                    && graySpans[span].Coverage == coverage)
                {
                    graySpans[span].Len = (ushort)(graySpans[span].Len + acount);
                    return;
                }

                if (spanY != hy || count >= MaxGraySpans)
                {
                    if (renderSpan != null && count > 0)
                        renderSpan(spanY, count, graySpans);

                    numGraySpans = 0;
                    spanY = hy;

                    count = 0;
                    span = 0;
                }
                else
                {
                    span++;
                }

                // add a gray span to the current list
                graySpans[span].X = (short)hx;
                graySpans[span].Len = (ushort)acount;
                graySpans[span].Coverage = (byte)coverage;

                numGraySpans++;
            }
        }

        private void Sweep()
        {
            int yindex;

            if (numCells == 0) return;

            numGraySpans = 0;

            for (yindex = 0; yindex < ycount; yindex++)
            {
                int cell = ycells[yindex];
                int cv = 0;
                int sx = 0;

                for (; cell >= 0; cell = cellNext[cell])
                {
                    int a;

                    if (cellX[cell] > sx && cv != 0)
                        Hline(sx, yindex, cv * (OnePixel * 2), cellX[cell] - sx);

                    cv += cellCover[cell];
                    a = cv * (OnePixel * 2) - cellArea[cell];

                    if (a != 0 && cellX[cell] >= 0)
                        Hline(cellX[cell], yindex, a, 1);

                    sx = cellX[cell] + 1;
                }

                if (cv != 0)
                    Hline(sx, yindex, cv * (OnePixel * 2), countEx - sx);
            }

            if (renderSpan != null && numGraySpans > 0)
                renderSpan(spanY, numGraySpans, graySpans);
        }

        // ---- glyph conversion ----

        private int ConvertGlyphInner()
        {
            int error;
            try
            {
                error = FtOutlineOps.FT_Outline_Decompose(outline, new Funcs(this));
                RecordCell();
            }
            catch (CellOverflow)
            {
                error = FtErr.Out_Of_Memory; // ErrRaster_Memory_Overflow
            }
            return error;
        }

        private int ConvertGlyph()
        {
            int[] bandMin = new int[40], bandMax = new int[40];
            int band;
            int n, numBands;
            int min, max, maxY;

            ComputeCBox();

            // Set up state in the raster object so that we can pass a single pointer to the callbacks.
            // clip to target bitmap, exit if nothing to do
            if (maxEx <= clipXMin || minEx >= clipXMax || maxEy <= clipYMin || minEy >= clipYMax)
                return 0;

            if (minEx < clipXMin) minEx = clipXMin;
            if (minEy < clipYMin) minEy = clipYMin;
            if (maxEx > clipXMax) maxEx = clipXMax;
            if (maxEy > clipYMax) maxEy = clipYMax;

            countEx = maxEx - minEx;
            countEy = maxEy - minEy;

            // simple heuristic used to speed-up the bezier decomposition
            numBands = (maxEy - minEy) / bandSize;
            if (numBands == 0) numBands = 1;
            if (numBands >= 39) numBands = 39;

            bandShoot = 0;

            min = minEy;
            maxY = maxEy;

            for (n = 0; n < numBands; n++, min = max)
            {
                max = min + bandSize;
                if (n == numBands - 1 || max > maxY) max = maxY;

                bandMin[0] = min;
                bandMax[0] = max;
                band = 0;

                while (band >= 0)
                {
                    int bottom, top, middle;
                    int error;

                    {
                        int yindex;
                        int cellStart, cellEnd, cellMod;

                        ycount = bandMax[band] - bandMin[band];

                        cellStart = PtrSize * ycount;
                        cellMod = cellStart % CellSize;
                        if (cellMod > 0) cellStart += CellSize - cellMod;

                        cellEnd = BufferSize;
                        cellEnd -= cellEnd % CellSize;

                        if (cellStart >= cellEnd) goto ReduceBands;

                        maxCells = (cellEnd - cellStart) / CellSize;
                        if (maxCells < 2) goto ReduceBands;

                        if (ycells.Length < ycount) ycells = new int[ycount];
                        if (cellX.Length < maxCells)
                        {
                            cellX = new int[maxCells];
                            cellArea = new int[maxCells];
                            cellCover = new int[maxCells];
                            cellNext = new int[maxCells];
                        }
                        for (yindex = 0; yindex < ycount; yindex++) ycells[yindex] = -1;
                    }

                    numCells = 0;
                    invalid = true;
                    minEy = bandMin[band];
                    maxEy = bandMax[band];
                    countEy = bandMax[band] - bandMin[band];

                    error = ConvertGlyphInner();

                    if (error == 0)
                    {
                        Sweep();
                        band--;
                        continue;
                    }
                    else if (error != FtErr.Out_Of_Memory)
                        return 1;

                ReduceBands:
                    // render pool overflow; we will reduce the render band by half
                    bottom = bandMin[band];
                    top = bandMax[band];
                    middle = bottom + ((top - bottom) >> 1);

                    // This is too complex for a single scanline; there must be some problems.
                    if (middle == bottom) return 1;

                    if (bottom - top >= bandSize) bandShoot++;

                    bandMin[band + 1] = bottom;
                    bandMax[band + 1] = middle;
                    bandMin[band] = middle;
                    bandMax[band] = top;
                    band++;
                }
            }

            if (bandShoot > 8 && bandSize > 16) bandSize = bandSize / 2;

            return 0;
        }
    }
}
