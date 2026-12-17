// Port of: agg_rasterizer_scanline_aa.h, agg_rasterizer_scanline_aa.cpp
// Project: PdfViewerLibrary.Engine (C# port of the AGG 2.3 rasterizer as vendored by PDFium).
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2,
//   third_party/agg23 (AGG 2.3 with PDFium's patches) and core/fxge/agg.
// License: Anti-Grain Geometry permission notice (below) for the AGG parts; PDFium parts:
//   Copyright The PDFium Authors, BSD-3-Clause.
//
// Anti-Grain Geometry - Version 2.3
// Copyright (C) 2002-2005 Maxim Shemanarev (http://www.antigrain.com)
//
// Permission to copy, use, modify, sell and distribute this software
// is granted provided this copyright notice appears in all copies.
// This software is provided "as is" without express or implied
// warranty, and with no claim as to its suitability for any purpose.
using System;

namespace PdfViewerLibrary.Engine.Rendering.Agg
{
    public enum FillingRule
    {
        NonZero,
        EvenOdd
    }

    /// <summary>cell_aa: coverage accumulated for one pixel cell.</summary>
    public struct CellAa
    {
        public int X;
        public int Y;
        public int Cover;
        public int Area;

        public void Set(int x, int y, int c, int a)
        {
            X = x;
            Y = y;
            Cover = c;
            Area = a;
        }

        public void SetCoord(int x, int y)
        {
            X = x;
            Y = y;
        }

        public void SetCover(int c, int a)
        {
            Cover = c;
            Area = a;
        }

        public void AddCover(int c, int a)
        {
            unchecked
            {
                Cover += c;
                Area += a;
            }
        }
    }

    /// <summary>
    /// outline_aa: collects the cells touched by a polygon outline (24.8 fixed point
    /// coordinates) and sorts them by scanline and x. Overflow checks of PDFium (the
    /// CheckedNumeric code) are kept: an overflowing edge is dropped.
    /// </summary>
    public class OutlineAa
    {
        public const int PolyBaseShift = 8;
        public const int PolyBaseSize = 1 << PolyBaseShift;
        public const int PolyBaseMask = PolyBaseSize - 1;

        private const int CellBlockShift = 12;
        private const int CellBlockSize = 1 << CellBlockShift;
        private const int CellBlockMask = CellBlockSize - 1;
        private const int CellBlockLimit = 1024;

        // Largest scanline range sort_cells accepts; AGG would try to allocate the table.
        private const long MaxSortedRange = 1 << 24;

        private struct SortedY
        {
            public uint Start;
            public uint Num;
        }

        private int _numBlocks;
        private int _curBlock;
        private int _numCells;
        private CellAa[][] _cells = new CellAa[16][];
        private CellAa[] _curCellBlock;
        private int _curCellOffset;
        private int[] _sortedCells = new int[0];
        private SortedY[] _sortedY = new SortedY[0];
        private CellAa _curCell;
        private int _curX;
        private int _curY;
        private int _minX;
        private int _minY;
        private int _maxX;
        private int _maxY;
        private bool _sorted;

        public OutlineAa()
        {
            _minX = 0x7FFFFFFF;
            _minY = 0x7FFFFFFF;
            _maxX = -0x7FFFFFFF;
            _maxY = -0x7FFFFFFF;
            _curCell.Set(0x7FFFFFFF, 0x7FFFFFFF, 0, 0);
        }

        public int MinX { get { return _minX; } }
        public int MinY { get { return _minY; } }
        public int MaxX { get { return _maxX; } }
        public int MaxY { get { return _maxY; } }
        public int TotalCells { get { return _numCells; } }
        public bool Sorted { get { return _sorted; } }

        public int ScanlineNumCells(int y)
        {
            return (int)_sortedY[y - _minY].Num;
        }

        /// <summary>Index into <see cref="SortedCellIndex"/> of the first cell of scanline y.</summary>
        public int ScanlineCellsStart(int y)
        {
            return (int)_sortedY[y - _minY].Start;
        }

        /// <summary>The cell index (into the cell table) stored at a sorted position.</summary>
        public int SortedCellIndex(int pos)
        {
            return _sortedCells[pos];
        }

        public CellAa GetCell(int index)
        {
            return _cells[index >> CellBlockShift][index & CellBlockMask];
        }

        public void Reset()
        {
            _numCells = 0;
            _curBlock = 0;
            _curCell.Set(0x7FFFFFFF, 0x7FFFFFFF, 0, 0);
            _sorted = false;
            _minX = 0x7FFFFFFF;
            _minY = 0x7FFFFFFF;
            _maxX = -0x7FFFFFFF;
            _maxY = -0x7FFFFFFF;
        }

        private void AllocateBlock()
        {
            if (_curBlock >= _numBlocks)
            {
                if (_numBlocks >= _cells.Length)
                {
                    Array.Resize(ref _cells, _cells.Length + 256);
                }
                _cells[_numBlocks++] = new CellAa[CellBlockSize];
            }
            _curCellBlock = _cells[_curBlock++];
            _curCellOffset = 0;
        }

        private void AddCurCell()
        {
            if ((_curCell.Area | _curCell.Cover) != 0)
            {
                if ((_numCells & CellBlockMask) == 0)
                {
                    if (_numBlocks >= CellBlockLimit)
                    {
                        return;
                    }
                    AllocateBlock();
                }
                _curCellBlock[_curCellOffset++] = _curCell;
                ++_numCells;
            }
        }

        private void SetCurCell(int x, int y)
        {
            if (_curCell.X != x || _curCell.Y != y)
            {
                AddCurCell();
                _curCell.Set(x, y, 0, 0);
                if (x < _minX) _minX = x;
                if (x > _maxX) _maxX = x;
                if (y < _minY) _minY = y;
                if (y > _maxY) _maxY = y;
            }
        }

        private void RenderHline(int ey, int x1, int y1, int x2, int y2)
        {
            int ex1 = x1 >> PolyBaseShift;
            int ex2 = x2 >> PolyBaseShift;
            int fx1 = x1 & PolyBaseMask;
            int fx2 = x2 & PolyBaseMask;
            int delta, p, first;
            int incr, lift, mod, rem;
            if (y1 == y2)
            {
                SetCurCell(ex2, ey);
                return;
            }
            unchecked
            {
                if (ex1 == ex2)
                {
                    delta = y2 - y1;
                    _curCell.AddCover(delta, (fx1 + fx2) * delta);
                    return;
                }
                p = (PolyBaseSize - fx1) * (y2 - y1);
                first = PolyBaseSize;
                incr = 1;
                long dxl = (long)x2 - x1;
                if (dxl > int.MaxValue || dxl < int.MinValue)
                {
                    return;
                }
                int dx = (int)dxl;
                if (dx < 0)
                {
                    p = fx1 * (y2 - y1);
                    first = 0;
                    incr = -1;
                    if (dx == int.MinValue)
                    {
                        return;
                    }
                    dx = -dx;
                }
                int positiveDx = dx;
                delta = p / positiveDx;
                mod = p % positiveDx;
                if (mod < 0)
                {
                    delta--;
                    mod += positiveDx;
                }
                _curCell.AddCover(delta, (fx1 + first) * delta);
                ex1 += incr;
                SetCurCell(ex1, ey);
                y1 += delta;
                if (ex1 != ex2)
                {
                    p = PolyBaseSize * (y2 - y1 + delta);
                    lift = p / positiveDx;
                    rem = p % positiveDx;
                    if (rem < 0)
                    {
                        lift--;
                        rem += positiveDx;
                    }
                    mod -= positiveDx;
                    while (ex1 != ex2)
                    {
                        delta = lift;
                        mod += rem;
                        if (mod >= 0)
                        {
                            mod -= positiveDx;
                            delta++;
                        }
                        _curCell.AddCover(delta, PolyBaseSize * delta);
                        y1 += delta;
                        ex1 += incr;
                        SetCurCell(ex1, ey);
                    }
                }
                delta = y2 - y1;
                _curCell.AddCover(delta, (fx2 + PolyBaseSize - first) * delta);
            }
        }

        private void RenderLine(int x1, int y1, int x2, int y2)
        {
            const int dxLimit = 16384 << PolyBaseShift;
            long dxLong = (long)x2 - x1;
            if (dxLong > int.MaxValue || dxLong < int.MinValue)
            {
                return;
            }
            int dx = (int)dxLong;
            if (dx >= dxLimit || dx <= -dxLimit)
            {
                long cxl = ((long)x1 + x2) / 2;
                if (cxl > int.MaxValue || cxl < int.MinValue)
                {
                    return;
                }
                long cyl = ((long)y1 + y2) / 2;
                if (cyl > int.MaxValue || cyl < int.MinValue)
                {
                    return;
                }
                int cx = (int)cxl;
                int cy = (int)cyl;
                RenderLine(x1, y1, cx, cy);
                RenderLine(cx, cy, x2, y2);
                // AGG (and PDFium) fall through here without returning.
            }
            long dyLong = (long)y2 - y1;
            if (dyLong > int.MaxValue || dyLong < int.MinValue)
            {
                return;
            }
            int dy = (int)dyLong;
            unchecked
            {
                int ey1 = y1 >> PolyBaseShift;
                int ey2 = y2 >> PolyBaseShift;
                int fy1 = y1 & PolyBaseMask;
                int fy2 = y2 & PolyBaseMask;
                int xFrom, xTo;
                int rem, mod, lift, delta, first, incr;
                if (ey1 == ey2)
                {
                    RenderHline(ey1, x1, fy1, x2, fy2);
                    return;
                }
                incr = 1;
                if (dx == 0)
                {
                    int ex = x1 >> PolyBaseShift;
                    int twoFx = (x1 - (ex << PolyBaseShift)) << 1;
                    int area;
                    first = PolyBaseSize;
                    if (dy < 0)
                    {
                        first = 0;
                        incr = -1;
                    }
                    xFrom = x1;
                    delta = first - fy1;
                    _curCell.AddCover(delta, twoFx * delta);
                    ey1 += incr;
                    SetCurCell(ex, ey1);
                    delta = first + first - PolyBaseSize;
                    area = twoFx * delta;
                    while (ey1 != ey2)
                    {
                        _curCell.SetCover(delta, area);
                        ey1 += incr;
                        SetCurCell(ex, ey1);
                    }
                    delta = fy2 - PolyBaseSize + first;
                    _curCell.AddCover(delta, twoFx * delta);
                    return;
                }
                long safeP = (long)(PolyBaseSize - fy1) * dx;
                if (safeP > int.MaxValue || safeP < int.MinValue)
                {
                    return;
                }
                first = PolyBaseSize;
                if (dy < 0)
                {
                    safeP = (long)fy1 * dx;
                    if (safeP > int.MaxValue || safeP < int.MinValue)
                    {
                        return;
                    }
                    first = 0;
                    incr = -1;
                    if (dy == int.MinValue)
                    {
                        return;
                    }
                    dy = -dy;
                }
                int positiveDy = dy;
                int p = (int)safeP;
                delta = p / positiveDy;
                mod = p % positiveDy;
                if (mod < 0)
                {
                    delta--;
                    mod += positiveDy;
                }
                xFrom = x1 + delta;
                RenderHline(ey1, x1, fy1, xFrom, first);
                ey1 += incr;
                SetCurCell(xFrom >> PolyBaseShift, ey1);
                if (ey1 != ey2)
                {
                    long safeP2 = (long)PolyBaseSize * dx;
                    if (safeP2 > int.MaxValue || safeP2 < int.MinValue)
                    {
                        return;
                    }
                    p = (int)safeP2;
                    lift = p / positiveDy;
                    rem = p % positiveDy;
                    if (rem < 0)
                    {
                        lift--;
                        rem += positiveDy;
                    }
                    mod -= positiveDy;
                    while (ey1 != ey2)
                    {
                        delta = lift;
                        mod += rem;
                        if (mod >= 0)
                        {
                            mod -= positiveDy;
                            delta++;
                        }
                        xTo = xFrom + delta;
                        RenderHline(ey1, xFrom, PolyBaseSize - first, xTo, first);
                        xFrom = xTo;
                        ey1 += incr;
                        SetCurCell(xFrom >> PolyBaseShift, ey1);
                    }
                }
                RenderHline(ey1, xFrom, PolyBaseSize - first, x2, fy2);
            }
        }

        public void MoveTo(int x, int y)
        {
            if (_sorted)
            {
                Reset();
            }
            SetCurCell(x >> PolyBaseShift, y >> PolyBaseShift);
            _curX = x;
            _curY = y;
        }

        public void LineTo(int x, int y)
        {
            RenderLine(_curX, _curY, x, y);
            _curX = x;
            _curY = y;
            _sorted = false;
        }

        private int CellX(int sortedPos)
        {
            int idx = _sortedCells[sortedPos];
            return _cells[idx >> CellBlockShift][idx & CellBlockMask].X;
        }

        private void SwapCells(int a, int b)
        {
            int temp = _sortedCells[a];
            _sortedCells[a] = _sortedCells[b];
            _sortedCells[b] = temp;
        }

        private const int QsortThreshold = 9;

        private void QsortCells(int start, int num)
        {
            int[] stack = new int[80];
            int top;
            int limit;
            int baseIdx;
            limit = start + num;
            baseIdx = start;
            top = 0;
            for (; ; )
            {
                int len = limit - baseIdx;
                int i;
                int j;
                int pivot;
                if (len > QsortThreshold)
                {
                    pivot = baseIdx + len / 2;
                    SwapCells(baseIdx, pivot);
                    i = baseIdx + 1;
                    j = limit - 1;
                    if (CellX(j) < CellX(i))
                    {
                        SwapCells(i, j);
                    }
                    if (CellX(baseIdx) < CellX(i))
                    {
                        SwapCells(baseIdx, i);
                    }
                    if (CellX(j) < CellX(baseIdx))
                    {
                        SwapCells(baseIdx, j);
                    }
                    for (; ; )
                    {
                        int x = CellX(baseIdx);
                        do
                        {
                            i++;
                        } while (CellX(i) < x);
                        do
                        {
                            j--;
                        } while (x < CellX(j));
                        if (i > j)
                        {
                            break;
                        }
                        SwapCells(i, j);
                    }
                    SwapCells(baseIdx, j);
                    if (j - baseIdx > limit - i)
                    {
                        stack[top] = baseIdx;
                        stack[top + 1] = j;
                        baseIdx = i;
                    }
                    else
                    {
                        stack[top] = i;
                        stack[top + 1] = limit;
                        limit = j;
                    }
                    top += 2;
                }
                else
                {
                    j = baseIdx;
                    i = j + 1;
                    for (; i < limit; j = i, i++)
                    {
                        for (; CellX(j + 1) < CellX(j); j--)
                        {
                            SwapCells(j + 1, j);
                            if (j == baseIdx)
                            {
                                break;
                            }
                        }
                    }
                    if (top > 0)
                    {
                        top -= 2;
                        baseIdx = stack[top];
                        limit = stack[top + 1];
                    }
                    else
                    {
                        break;
                    }
                }
            }
        }

        public void SortCells()
        {
            if (_sorted)
            {
                return;
            }
            AddCurCell();
            if (_numCells == 0)
            {
                return;
            }
            if (_sortedCells.Length < _numCells + 16)
            {
                _sortedCells = new int[_numCells + 16];
            }
            if (_maxY > 0 && _minY < 0 && -(long)_minY > (long)int.MaxValue - _maxY)
            {
                return;
            }
            long sizeL = (long)_maxY - _minY;
            if (sizeL < 0 || sizeL + 1 > MaxSortedRange)
            {
                return;
            }
            int size = (int)sizeL + 1;
            if (_sortedY.Length < size + 16)
            {
                _sortedY = new SortedY[size + 16];
            }
            Array.Clear(_sortedY, 0, size);
            for (int n = 0; n < _numCells; n++)
            {
                _sortedY[GetCell(n).Y - _minY].Start++;
            }
            uint start = 0;
            for (int i = 0; i < size; i++)
            {
                uint v = _sortedY[i].Start;
                _sortedY[i].Start = start;
                start += v;
            }
            for (int n = 0; n < _numCells; n++)
            {
                int row = GetCell(n).Y - _minY;
                _sortedCells[(int)(_sortedY[row].Start + _sortedY[row].Num)] = n;
                _sortedY[row].Num++;
            }
            for (int i = 0; i < size; i++)
            {
                if (_sortedY[i].Num != 0)
                {
                    QsortCells((int)_sortedY[i].Start, (int)_sortedY[i].Num);
                }
            }
            _sorted = true;
        }
    }

    /// <summary>
    /// The scanline protocol the rasterizer sweeps into (reset_spans / add_cell / add_span /
    /// finalize / num_spans).
    /// </summary>
    public interface IScanline
    {
        void ResetSpans();
        void AddCell(int x, uint cover);
        void AddSpan(int x, uint len, uint cover);
        void Finalize(int y);
        uint NumSpans { get; }
    }

    /// <summary>scanline_hit_test: reports whether a given x is covered.</summary>
    public class ScanlineHitTest : IScanline
    {
        private readonly int _x;
        private bool _hit;

        public ScanlineHitTest(int x)
        {
            _x = x;
            _hit = false;
        }

        public void ResetSpans()
        {
        }

        public void Finalize(int y)
        {
        }

        public void AddCell(int x, uint cover)
        {
            if (_x == x)
            {
                _hit = true;
            }
        }

        public void AddSpan(int x, uint len, uint cover)
        {
            if (_x >= x && _x < x + (int)len)
            {
                _hit = true;
            }
        }

        public uint NumSpans
        {
            get { return 1; }
        }

        public bool Hit
        {
            get { return _hit; }
        }
    }

    /// <summary>
    /// rasterizer_scanline_aa: converts path vertices to anti-aliased coverage scanlines.
    /// Coordinates are floats converted to 24.8 fixed point with saturation; NaN becomes 0.
    /// </summary>
    public class RasterizerScanlineAa
    {
        private enum Status
        {
            Initial,
            LineTo,
            Closed
        }

        public const int AaShift = 8;
        public const int AaNum = 1 << AaShift;
        public const int AaMask = AaNum - 1;
        public const int Aa2Num = AaNum * 2;
        public const int Aa2Mask = Aa2Num - 1;

        private readonly OutlineAa _outline = new OutlineAa();
        private FillingRule _fillingRule;
        private int _clippedStartX;
        private int _clippedStartY;
        private int _startX;
        private int _startY;
        private int _prevX;
        private int _prevY;
        private uint _prevFlags;
        private Status _status;
        private RectInt _clipBox;
        private bool _clipping;
        private int _curY;
        private readonly int[] _cx = new int[4];
        private readonly int[] _cy = new int[4];

        public RasterizerScanlineAa()
        {
            _fillingRule = FillingRule.NonZero;
            _clippedStartX = 0;
            _clippedStartY = 0;
            _status = Status.Initial;
            _clipping = false;
        }

        /// <summary>poly_coord: float to 24.8 fixed point, saturating (NaN gives 0).</summary>
        public static int PolyCoord(float c)
        {
            return AggBasics.SaturatedCastInt(c * (float)OutlineAa.PolyBaseSize);
        }

        public FillingRule FillingRule
        {
            get { return _fillingRule; }
            set { _fillingRule = value; }
        }

        public int MinX { get { return _outline.MinX; } }
        public int MinY { get { return _outline.MinY; } }
        public int MaxX { get { return _outline.MaxX; } }
        public int MaxY { get { return _outline.MaxY; } }

        public void Reset()
        {
            _outline.Reset();
            _status = Status.Initial;
        }

        public void ClipBox(float x1, float y1, float x2, float y2)
        {
            _clipBox = new RectInt(PolyCoord(x1), PolyCoord(y1), PolyCoord(x2), PolyCoord(y2));
            _clipBox.Normalize();
            _clipping = true;
        }

        public void AddVertex(float x, float y, uint cmd)
        {
            if (AggBasics.IsClose(cmd))
            {
                ClosePolygon();
            }
            else
            {
                if (AggBasics.IsMoveTo(cmd))
                {
                    MoveTo(PolyCoord(x), PolyCoord(y));
                }
                else
                {
                    if (AggBasics.IsVertex(cmd))
                    {
                        LineTo(PolyCoord(x), PolyCoord(y));
                    }
                }
            }
        }

        public void MoveTo(int x, int y)
        {
            if (_clipping)
            {
                if (_outline.Sorted)
                {
                    Reset();
                }
                if (_status == Status.LineTo)
                {
                    ClosePolygon();
                }
                _prevX = _startX = x;
                _prevY = _startY = y;
                _status = Status.Initial;
                _prevFlags = ClipLiangBarsky.ClippingFlags(x, y, _clipBox);
                if (_prevFlags == 0)
                {
                    MoveToNoClip(x, y);
                }
            }
            else
            {
                MoveToNoClip(x, y);
            }
        }

        public void LineTo(int x, int y)
        {
            if (_clipping)
            {
                ClipSegment(x, y);
            }
            else
            {
                LineToNoClip(x, y);
            }
        }

        public void ClosePolygon()
        {
            if (_status != Status.LineTo)
            {
                return;
            }
            if (_clipping)
            {
                ClipSegment(_startX, _startY);
            }
            ClosePolygonNoClip();
        }

        /// <summary>
        /// calculate_alpha: coverage (0..255) from an accumulated area. With
        /// <paramref name="noSmooth"/> the result is aliased (0 or 255).
        /// </summary>
        public uint CalculateAlpha(int area, bool noSmooth)
        {
            int cover = area >> (OutlineAa.PolyBaseShift * 2 + 1 - 8);
            if (cover < 0)
            {
                cover = unchecked(-cover);
            }
            if (_fillingRule == FillingRule.EvenOdd)
            {
                cover &= Aa2Mask;
                if (cover > AaNum)
                {
                    cover = Aa2Num - cover;
                }
            }
            if (noSmooth)
            {
                cover = cover > AaMask / 2 ? AaMask : 0;
            }
            if (cover > AaMask)
            {
                cover = AaMask;
            }
            return (uint)cover;
        }

        public void Sort()
        {
            _outline.SortCells();
        }

        /// <summary>
        /// Closes the open polygon, sorts the cells and positions at the first scanline.
        /// Returns false when nothing was rasterized.
        /// </summary>
        public bool RewindScanlines()
        {
            ClosePolygon();
            _outline.SortCells();
            // Deviation: when the cell table could not be built (scanline range too large)
            // AGG would continue with stale tables; nothing is rendered here.
            if (_outline.TotalCells == 0 || !_outline.Sorted)
            {
                return false;
            }
            _curY = _outline.MinY;
            return true;
        }

        public bool NavigateScanline(int y)
        {
            ClosePolygon();
            _outline.SortCells();
            if (_outline.TotalCells == 0 || !_outline.Sorted ||
                y < _outline.MinY ||
                y > _outline.MaxY)
            {
                return false;
            }
            _curY = y;
            return true;
        }

        private static int CalculateArea(int cover, int shift)
        {
            unchecked
            {
                uint result = (uint)cover;
                result <<= shift;
                return (int)result;
            }
        }

        private static bool SafeAdd(ref int op1, int op2)
        {
            long r = (long)op1 + op2;
            if (r > int.MaxValue || r < int.MinValue)
            {
                return false;
            }
            op1 = (int)r;
            return true;
        }

        /// <summary>
        /// Produces the next scanline into <paramref name="sl"/>; returns false after the
        /// last one.
        /// </summary>
        public bool SweepScanline(IScanline sl, bool noSmooth)
        {
            for (; ; )
            {
                if (_curY > _outline.MaxY)
                {
                    return false;
                }
                sl.ResetSpans();
                int numCells = _outline.ScanlineNumCells(_curY);
                int ci = _outline.ScanlineCellsStart(_curY);
                int cover = 0;
                while (numCells != 0)
                {
                    CellAa curCell = _outline.GetCell(_outline.SortedCellIndex(ci));
                    int x = curCell.X;
                    int area = curCell.Area;
                    bool seenAreaOverflow = false;
                    bool seenCoverOverflow = false;
                    if (!SafeAdd(ref cover, curCell.Cover))
                    {
                        break;
                    }
                    while (--numCells != 0)
                    {
                        curCell = _outline.GetCell(_outline.SortedCellIndex(++ci));
                        if (curCell.X != x)
                        {
                            break;
                        }
                        if (seenAreaOverflow)
                        {
                            continue;
                        }
                        if (!SafeAdd(ref area, curCell.Area))
                        {
                            seenAreaOverflow = true;
                            continue;
                        }
                        if (!SafeAdd(ref cover, curCell.Cover))
                        {
                            seenCoverOverflow = true;
                            break;
                        }
                    }
                    if (seenAreaOverflow)
                    {
                        continue;
                    }
                    if (seenCoverOverflow)
                    {
                        break;
                    }
                    if (area != 0)
                    {
                        uint alpha = CalculateAlpha(unchecked(CalculateArea(cover, OutlineAa.PolyBaseShift + 1) - area), noSmooth);
                        if (alpha != 0)
                        {
                            sl.AddCell(x, alpha);
                        }
                        x++;
                    }
                    if (numCells != 0 && curCell.X > x)
                    {
                        uint alpha = CalculateAlpha(CalculateArea(cover, OutlineAa.PolyBaseShift + 1), noSmooth);
                        if (alpha != 0)
                        {
                            sl.AddSpan(x, (uint)(curCell.X - x), alpha);
                        }
                    }
                }
                if (sl.NumSpans != 0)
                {
                    break;
                }
                ++_curY;
            }
            sl.Finalize(_curY);
            ++_curY;
            return true;
        }

        public void AddPath(IVertexSource vs, uint pathId = 0)
        {
            float x, y;
            uint cmd;
            vs.Rewind(pathId);
            while (!AggBasics.IsStop(cmd = vs.Vertex(out x, out y)))
            {
                AddVertex(x, y, cmd);
            }
        }

        public void AddPathTransformed(IVertexSource vs, AggMatrix matrix, uint pathId = 0)
        {
            float x, y;
            uint cmd;
            vs.Rewind(pathId);
            while (!AggBasics.IsStop(cmd = vs.Vertex(out x, out y)))
            {
                if (matrix != null && AggBasics.IsVertex(cmd))
                {
                    matrix.Transform(x, y, out x, out y);
                }
                AddVertex(x, y, cmd);
            }
        }

        private void MoveToNoClip(int x, int y)
        {
            if (_status == Status.LineTo)
            {
                ClosePolygonNoClip();
            }
            _outline.MoveTo(x * 1, y);
            _clippedStartX = x;
            _clippedStartY = y;
            _status = Status.LineTo;
        }

        private void LineToNoClip(int x, int y)
        {
            if (_status != Status.Initial)
            {
                _outline.LineTo(x * 1, y);
                _status = Status.LineTo;
            }
        }

        private void ClosePolygonNoClip()
        {
            if (_status == Status.LineTo)
            {
                _outline.LineTo(_clippedStartX * 1, _clippedStartY);
                _status = Status.Closed;
            }
        }

        private void ClipSegment(int x, int y)
        {
            uint flags = ClipLiangBarsky.ClippingFlags(x, y, _clipBox);
            if (_prevFlags == flags)
            {
                if (flags == 0)
                {
                    if (_status == Status.Initial)
                    {
                        MoveToNoClip(x, y);
                    }
                    else
                    {
                        LineToNoClip(x, y);
                    }
                }
            }
            else
            {
                uint n = ClipLiangBarsky.Clip(_prevX, _prevY, x, y, _clipBox, _cx, _cy);
                int p = 0;
                while (n-- != 0)
                {
                    if (_status == Status.Initial)
                    {
                        MoveToNoClip(_cx[p], _cy[p]);
                    }
                    else
                    {
                        LineToNoClip(_cx[p], _cy[p]);
                    }
                    p++;
                }
            }
            _prevFlags = flags;
            _prevX = x;
            _prevY = y;
        }
    }
}
