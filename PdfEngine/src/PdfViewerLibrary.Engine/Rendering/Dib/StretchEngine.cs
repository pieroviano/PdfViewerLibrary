// Port of: core/fxge/dib/cstretchengine.h, cstretchengine.cpp, cfx_imagestretcher.h/.cpp,
//   cfx_bitmapstorer.h/.cpp, scanlinecomposer_iface.h
// Project: PdfViewerLibrary.Engine (C# port of PDFium's rendering layer).
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
// Original code copyright 2014 Foxit Software Inc. http://www.foxitsoftware.com
// Left out: progressive stretching with a PauseIndicator (Continue always runs to completion) and the
// Highway SIMD horizontal-group planning (cstretchengine_hwy.cpp), which is an optimisation of the scalar
// loops that are ported here.
using System;

namespace PdfViewerLibrary.Engine.Rendering.Dib
{
    /// <summary>ScanlineComposerIface.</summary>
    public interface IScanlineComposer
    {
        void ComposeScanline(int line, byte[] scanline, int offset);

        bool SetInfo(int width, int height, FxDibFormat srcFormat, uint[] srcPalette);
    }

    /// <summary>CFX_BitmapStorer: stores composed scanlines in a new bitmap.</summary>
    public sealed class BitmapStorer : IScanlineComposer
    {
        private DibBitmap _bitmap;

        public DibBitmap GetBitmap() { return _bitmap; }

        public DibBitmap Detach()
        {
            DibBitmap b = _bitmap;
            _bitmap = null;
            return b;
        }

        public void Replace(DibBitmap bitmap)
        {
            _bitmap = bitmap;
        }

        public void ComposeScanline(int line, byte[] scanline, int offset)
        {
            int d;
            byte[] dest = _bitmap.GetScanline(line, out d);
            if (dest != null)
            {
                Buffer.BlockCopy(scanline, offset, dest, d, (int)_bitmap.Pitch);
            }
        }

        public bool SetInfo(int width, int height, FxDibFormat srcFormat, uint[] srcPalette)
        {
            DibBitmap bitmap = new DibBitmap();
            if (!bitmap.Create(width, height, srcFormat))
            {
                return false;
            }
            if (srcPalette != null && srcPalette.Length != 0)
            {
                bitmap.TakePalette(srcPalette);
            }
            _bitmap = bitmap;
            return true;
        }
    }

    /// <summary>CFX_ImageStretcher.</summary>
    public sealed class ImageStretcher
    {
        private readonly IScanlineComposer _dest;
        private readonly DibBase _source;
        private StretchEngine _engine;
        private readonly FxDibResampleOptions _options;
        private readonly int _destWidth;
        private readonly int _destHeight;
        private readonly FxRect _clipRect;
        private readonly FxDibFormat _destFormat;

        public ImageStretcher(IScanlineComposer dest, DibBase source, int destWidth, int destHeight, FxRect bitmapRect,
                              FxDibResampleOptions options)
        {
            _dest = dest;
            _source = source;
            _options = options;
            _destWidth = destWidth;
            _destHeight = destHeight;
            _clipRect = bitmapRect;
            _destFormat = GetStretchedFormat(source);
        }

        public DibBase Source { get { return _source; } }

        private static FxDibFormat GetStretchedFormat(DibBase src)
        {
            FxDibFormat format = src.Format;
            if (format == FxDibFormat.Mask1bpp)
            {
                return FxDibFormat.Mask8bpp;
            }
            if (format == FxDibFormat.Rgb1bpp)
            {
                return FxDibFormat.Rgb8bpp;
            }
            if (format == FxDibFormat.Rgb8bpp && src.HasPalette)
            {
                return FxDibFormat.Bgr;
            }
            return format;
        }

        private static uint[] BuildPaletteFrom1BppSource(DibBase source)
        {
            uint p0 = source.GetPaletteArgb(0);
            uint p1 = source.GetPaletteArgb(1);
            if (FxDib.ArgbA(p0) != 255 || FxDib.ArgbA(p1) != 255)
            {
                throw new InvalidOperationException("The palette must be opaque.");
            }
            uint[] palette = new uint[DibBase.PaletteSize];
            for (int i = 0; i < (int)DibBase.PaletteSize; ++i)
            {
                int r = FxDib.ArgbR(p0) + (FxDib.ArgbR(p1) - FxDib.ArgbR(p0)) * i / 255;
                int g = FxDib.ArgbG(p0) + (FxDib.ArgbG(p1) - FxDib.ArgbG(p0)) * i / 255;
                int b = FxDib.ArgbB(p0) + (FxDib.ArgbB(p1) - FxDib.ArgbB(p0)) * i / 255;
                palette[i] = FxDib.ArgbEncode(255, (uint)r, (uint)g, (uint)b);
            }
            return palette;
        }

        /// <summary>Starts (and performs) the stretch. Returns true when Continue() still has work to do.</summary>
        public bool Start()
        {
            if (_destWidth == 0 || _destHeight == 0)
            {
                return false;
            }
            if (_source.Format == FxDibFormat.Rgb1bpp && _source.HasPalette)
            {
                if (!_dest.SetInfo(_clipRect.Width, _clipRect.Height, _destFormat, BuildPaletteFrom1BppSource(_source)))
                {
                    return false;
                }
            }
            else if (!_dest.SetInfo(_clipRect.Width, _clipRect.Height, _destFormat, null))
            {
                return false;
            }
            return StartStretch();
        }

        private bool StartStretch()
        {
            _engine = new StretchEngine(_dest, _destFormat, _destWidth, _destHeight, _clipRect, _source, _options);
            _engine.StartStretchHorz();
            // PDFium stretches big sources progressively; here the work is always done at once.
            _engine.Continue();
            return false;
        }

        public bool Continue()
        {
            return _engine != null && _engine.Continue();
        }
    }

    /// <summary>CStretchEngine: separable resampling (horizontal pass into an intermediate buffer, then vertical).</summary>
    public sealed class StretchEngine
    {
        public const uint FixedPointBits = 16;
        public const uint FixedPointOne = 1 << 16;

        public static uint FixedFromDouble(double d)
        {
            return unchecked((uint)CfxMath.Round(d * FixedPointOne));
        }

        public static byte PixelFromFixed(uint fixedValue)
        {
            return unchecked((byte)(fixedValue >> (int)FixedPointBits));
        }

        public static bool UseInterpolateBilinear(FxDibResampleOptions options, int destWidth, int destHeight,
                                                  int srcWidth, int srcHeight)
        {
            return !options.InterpolateBilinear && !options.NoSmoothing && Math.Abs(destWidth) != 0 &&
                   Math.Abs(destHeight) / 8 < (long)srcWidth * srcHeight / Math.Abs(destWidth);
        }

        public static bool IsValidDestinationDimension(float value)
        {
            const int kMaxImageDimension = 1024 * 1024;
            return value >= -kMaxImageDimension && value <= kMaxImageDimension;
        }

        /// <summary>
        /// CStretchEngine::PixelWeight: a read-only view of one destination pixel's inclusive source range and
        /// its weights, which live in the table's flat arrays starting at WeightOffset.
        /// </summary>
        public struct PixelWeight
        {
            public int SrcStart;
            public int SrcEnd;
            public uint[] Weights;
            public int WeightOffset;

            /// <summary>The number of weights (0 for an empty range).</summary>
            public int Count
            {
                get { return SrcEnd < SrcStart ? 0 : SrcEnd - SrcStart + 1; }
            }
        }

        /// <summary>CStretchEngine::WeightTable (flat storage: two ints and weightCount weights per pixel).</summary>
        public sealed class WeightTable
        {
            private int _destMin;
            private int _weightCount;
            private int[] _srcStart = new int[0];
            private int[] _srcEnd = new int[0];
            private uint[] _weights = new uint[0];

            private void SetStartEnd(int idx, int srcStart, int srcEnd)
            {
                if (srcStart < 0 || srcEnd - srcStart >= _weightCount)
                {
                    throw new InvalidOperationException("Invalid weight range.");
                }
                _srcStart[idx] = srcStart;
                _srcEnd[idx] = srcEnd;
            }

            private void SetWeightForPosition(int idx, int position, uint weight)
            {
                if (position < _srcStart[idx] || position > _srcEnd[idx])
                {
                    throw new InvalidOperationException("Weight position out of range.");
                }
                _weights[idx * _weightCount + position - _srcStart[idx]] = weight;
            }

            private void RemoveLastWeightAndAdjust(int idx, uint weightChange)
            {
                if (_srcEnd[idx] <= _srcStart[idx])
                {
                    throw new InvalidOperationException("Cannot remove the only weight.");
                }
                --_srcEnd[idx];
                _weights[idx * _weightCount + _srcEnd[idx] - _srcStart[idx]] += weightChange;
            }

            public bool CalculateWeights(int destLen, int destMin, int destMax, int srcLen, int srcMin, int srcMax,
                                         FxDibResampleOptions options)
            {
                const long kMaxTableBytesAllowed = 512L * 1024 * 1024;
                bool bilinear = options.InterpolateBilinear;
                _destMin = 0;
                _weightCount = 0;
                _srcStart = new int[0];
                _srcEnd = new int[0];
                _weights = new uint[0];
                if (destLen == 0)
                {
                    return true;
                }
                if (destMin > destMax)
                {
                    return false;
                }
                _destMin = destMin;

                double scale = (double)srcLen / destLen;
                double baseV = destLen < 0 ? srcLen : 0;
                int weightCount = (int)Math.Ceiling(Math.Abs(scale)) + 1;
                // Per pixel: two ints plus weightCount weights (PDFium's sizeof(PixelWeight) + extra weights).
                long itemSizeBytes = 8 + (long)weightCount * 4;
                long destRange = (long)destMax - destMin;
                long kMaxTableItemsAllowed = kMaxTableBytesAllowed / itemSizeBytes;
                if (destRange > kMaxTableItemsAllowed)
                {
                    return false;
                }
                _weightCount = weightCount;
                _srcStart = new int[destRange];
                _srcEnd = new int[destRange];
                _weights = new uint[destRange * weightCount];

                if (options.ReferenceMapping)
                {
                    long absLen = Math.Abs((long)destLen);
                    for (int destPixel = destMin; destPixel < destMax; ++destPixel)
                    {
                        int idx = destPixel - destMin;
                        long dp = destLen < 0 ? absLen - 1 - destPixel : destPixel;
                        long a = dp * srcLen / absLen;
                        long b = (dp + 1) * srcLen / absLen;
                        if (b <= a)
                        {
                            b = a + 1;
                        }
                        a = Math.Min(Math.Max(a, srcMin), Math.Max(srcMax - 1, srcMin));
                        b = Math.Min(Math.Max(b, a + 1), Math.Max(srcMax, a + 1));
                        int n = (int)(b - a);
                        SetStartEnd(idx, (int)a, (int)(b - 1));
                        uint each = FixedPointOne / (uint)n;
                        uint rest = FixedPointOne;
                        for (int j = 0; j < n - 1; j++)
                        {
                            _weights[idx * weightCount + j] = each;
                            rest -= each;
                        }
                        _weights[idx * weightCount + n - 1] = rest;
                    }
                    return true;
                }

                if (options.NoSmoothing || Math.Abs(scale) < 1.0f)
                {
                    for (int destPixel = destMin; destPixel < destMax; ++destPixel)
                    {
                        int idx = destPixel - destMin;
                        double srcPos = destPixel * scale + scale / 2 + baseV;
                        if (bilinear)
                        {
                            int srcStart = (int)Math.Floor(srcPos - 0.5);
                            int srcEnd = (int)Math.Floor(srcPos + 0.5);
                            srcStart = Math.Max(srcStart, srcMin);
                            srcEnd = Math.Min(srcEnd, srcMax - 1);
                            SetStartEnd(idx, srcStart, srcEnd);
                            if (_srcStart[idx] >= _srcEnd[idx])
                            {
                                _weights[idx * weightCount] = FixedPointOne;
                            }
                            else
                            {
                                uint secondWeight = FixedFromDouble(srcPos - _srcStart[idx] - 0.5f);
                                SetWeightForPosition(idx, _srcStart[idx], FixedPointOne - secondWeight);
                                SetWeightForPosition(idx, _srcStart[idx] + 1, secondWeight);
                            }
                        }
                        else
                        {
                            int pixelPos = (int)Math.Floor(srcPos);
                            int srcStart = Math.Max(pixelPos, srcMin);
                            int srcEnd = Math.Min(pixelPos, srcMax - 1);
                            SetStartEnd(idx, srcStart, srcEnd);
                            _weights[idx * weightCount] = FixedPointOne;
                        }
                    }
                    return true;
                }

                for (int destPixel = destMin; destPixel < destMax; ++destPixel)
                {
                    int idx = destPixel - destMin;
                    double srcStart = destPixel * scale + baseV;
                    double srcEnd = srcStart + scale;
                    int startI = (int)Math.Floor(Math.Min(srcStart, srcEnd));
                    int endI = (int)Math.Floor(Math.Max(srcStart, srcEnd));
                    startI = Math.Max(startI, srcMin);
                    endI = Math.Min(endI, srcMax - 1);
                    if (startI > endI)
                    {
                        startI = Math.Min(Math.Max(startI, 0), Math.Max(srcMax - 1, 0));
                        SetStartEnd(idx, startI, startI);
                        continue;
                    }
                    SetStartEnd(idx, startI, endI);
                    uint remaining = FixedPointOne;
                    double roundingError = 0.0;
                    for (int j = startI; j < endI; ++j)
                    {
                        double destStart = (j - baseV) / scale;
                        double destEnd = (j + 1 - baseV) / scale;
                        if (destStart > destEnd)
                        {
                            double t = destStart; destStart = destEnd; destEnd = t;
                        }
                        double areaStart = Math.Max(destStart, (double)destPixel);
                        double areaEnd = Math.Min(destEnd, (double)(destPixel + 1));
                        double weight = Math.Max(0.0, areaEnd - areaStart);
                        uint fixedWeight = FixedFromDouble(weight + roundingError);
                        SetWeightForPosition(idx, j, fixedWeight);
                        remaining = unchecked(remaining - fixedWeight);
                        roundingError = weight - (double)fixedWeight / FixedPointOne;
                    }
                    if (remaining != 0 && remaining <= FixedPointOne)
                    {
                        SetWeightForPosition(idx, endI, remaining);
                    }
                    else
                    {
                        RemoveLastWeightAndAdjust(idx, remaining);
                    }
                }
                return true;
            }

            public PixelWeight GetPixelWeight(int pixel)
            {
                int idx = pixel - _destMin;
                PixelWeight pw;
                pw.SrcStart = _srcStart[idx];
                pw.SrcEnd = _srcEnd[idx];
                pw.Weights = _weights;
                pw.WeightOffset = idx * _weightCount;
                return pw;
            }
        }

        private enum State { Initial, Horizontal, Vertical }

        private enum TransformMethod
        {
            Bpp1To8,
            Bpp1ToMany,
            Bpp8To8,
            Bpp8ToMany,
            ManyToMany,
            ManyToManyWithAlpha
        }

        private readonly FxDibFormat _destFormat;
        private readonly int _destBpp;
        private readonly int _srcBpp;
        private readonly bool _hasAlpha;
        private readonly DibBase _source;
        private readonly uint[] _srcPalette;
        private readonly int _srcWidth;
        private readonly int _srcHeight;
        private readonly IScanlineComposer _destBitmap;
        private readonly int _destWidth;
        private readonly int _destHeight;
        private readonly FxRect _destClip;
        private byte[] _destScanline = new byte[0];
        private byte[] _interBuf = new byte[0];
        private byte[] _expandedRow = new byte[0];
        private FxRect _srcClip;
        private int _interPitch;
        private FxDibResampleOptions _resampleOptions;
        private TransformMethod _transMethod;
        private State _state = State.Initial;
        private int _curRow;
        private readonly WeightTable _weightTable = new WeightTable();

        public FxDibResampleOptions ResampleOptions { get { return _resampleOptions; } }

        public StretchEngine(IScanlineComposer destBitmap, FxDibFormat destFormat, int destWidth, int destHeight,
                             FxRect clipRect, DibBase srcBitmap, FxDibResampleOptions options)
        {
            _destFormat = destFormat;
            _destBpp = FxDib.GetBppFromFormat(destFormat);
            _srcBpp = srcBitmap.Bpp;
            _hasAlpha = srcBitmap.IsAlphaFormat;
            _source = srcBitmap;
            _srcPalette = srcBitmap.GetPalette();
            _srcWidth = srcBitmap.Width;
            _srcHeight = srcBitmap.Height;
            _destBitmap = destBitmap;
            _destWidth = destWidth;
            _destHeight = destHeight;
            _destClip = clipRect;
            if (_hasAlpha)
            {
                if (_destFormat != FxDibFormat.Bgra || _source.Format != FxDibFormat.Bgra)
                {
                    throw new InvalidOperationException("Alpha sources must stretch to BGRA.");
                }
            }

            uint? maybeSize = FxPitch.CalculatePitch32(_destBpp, clipRect.Width);
            if (!maybeSize.HasValue)
            {
                return;
            }
            if (!IsValidDestinationDimension(_destWidth) || !IsValidDestinationDimension(_destHeight))
            {
                return;
            }
            _destScanline = new byte[maybeSize.Value];
            if (destFormat == FxDibFormat.Bgrx)
            {
                for (int i = 0; i < _destScanline.Length; i++)
                {
                    _destScanline[i] = 255;
                }
            }
            _interPitch = (int)FxPitch.CalculatePitch32(_destBpp, _destClip.Width).Value;
            if (options.NoSmoothing)
            {
                _resampleOptions.NoSmoothing = true;
            }
            else if (UseInterpolateBilinear(options, _destWidth, _destHeight, _srcWidth, _srcHeight))
            {
                _resampleOptions.InterpolateBilinear = true;
            }
            else
            {
                _resampleOptions = options;
            }
            _resampleOptions.ReferenceMapping = options.ReferenceMapping;
            double scaleX = (float)_srcWidth / _destWidth;
            double scaleY = (float)_srcHeight / _destHeight;
            double baseX = _destWidth > 0 ? 0.0f : _destWidth;
            double baseY = _destHeight > 0 ? 0.0f : _destHeight;
            double srcLeft = scaleX * (clipRect.Left + baseX);
            double srcRight = scaleX * (clipRect.Right + baseX);
            double srcTop = scaleY * (clipRect.Top + baseY);
            double srcBottom = scaleY * (clipRect.Bottom + baseY);
            if (srcLeft > srcRight)
            {
                double t = srcLeft; srcLeft = srcRight; srcRight = t;
            }
            if (srcTop > srcBottom)
            {
                double t = srcTop; srcTop = srcBottom; srcBottom = t;
            }
            _srcClip.Left = (int)Math.Floor(srcLeft);
            _srcClip.Right = (int)Math.Ceiling(srcRight);
            _srcClip.Top = (int)Math.Floor(srcTop);
            _srcClip.Bottom = (int)Math.Ceiling(srcBottom);
            FxRect srcRect = new FxRect(0, 0, _srcWidth, _srcHeight);
            _srcClip.Intersect(srcRect);

            switch (_srcBpp)
            {
                case 1:
                    _transMethod = _destBpp == 8 ? TransformMethod.Bpp1To8 : TransformMethod.Bpp1ToMany;
                    break;
                case 8:
                    _transMethod = _destBpp == 8 ? TransformMethod.Bpp8To8 : TransformMethod.Bpp8ToMany;
                    break;
                default:
                    _transMethod = _hasAlpha ? TransformMethod.ManyToManyWithAlpha : TransformMethod.ManyToMany;
                    break;
            }
        }

        public bool Continue()
        {
            while (_state == State.Horizontal)
            {
                if (ContinueStretchHorz())
                {
                    return true;
                }
                _state = State.Vertical;
                StretchVert();
            }
            return false;
        }

        public bool StartStretchHorz()
        {
            if (_destWidth == 0 || _interPitch == 0 || _destScanline.Length == 0)
            {
                return false;
            }
            long size = (long)_srcClip.Height * _interPitch;
            if (size <= 0 || size > int.MaxValue)
            {
                return false;
            }
            _interBuf = new byte[size];
            if (!_weightTable.CalculateWeights(_destWidth, _destClip.Left, _destClip.Right, _srcWidth, _srcClip.Left,
                                               _srcClip.Right, _resampleOptions))
            {
                return false;
            }
            if (_srcWidth > 0 && (_transMethod == TransformMethod.Bpp1To8 || _transMethod == TransformMethod.Bpp1ToMany))
            {
                long expanded = ((long)_srcWidth + 7) / 8 * 8;
                _expandedRow = new byte[expanded];
            }
            _curRow = _srcClip.Top;
            _state = State.Horizontal;
            return true;
        }

        internal bool ContinueStretchHorz()
        {
            if (_destWidth == 0)
            {
                return false;
            }
            int bpp = _destBpp / 8;
            for (; _curRow < _srcClip.Bottom; ++_curRow)
            {
                int so;
                byte[] srcRow = _source.GetScanline(_curRow, out so);
                int destBase = (_curRow - _srcClip.Top) * _interPitch;
                int di = destBase;
                switch (_transMethod)
                {
                    case TransformMethod.Bpp1To8:
                    case TransformMethod.Bpp8To8:
                        {
                            if (_transMethod == TransformMethod.Bpp1To8)
                            {
                                srcRow = Expand1BppRow(srcRow, so);
                                so = 0;
                            }
                            for (int col = _destClip.Left; col < _destClip.Right; col++)
                            {
                                PixelWeight pw = _weightTable.GetPixelWeight(col);
                                int n = pw.Count;
                                uint destA = 0;
                                unchecked
                                {
                                    for (int k = 0; k < n; k++)
                                    {
                                        destA += pw.Weights[pw.WeightOffset + k] * srcRow[so + pw.SrcStart + k];
                                    }
                                }
                                _interBuf[di++] = PixelFromFixed(destA);
                            }
                            break;
                        }
                    case TransformMethod.Bpp1ToMany:
                    case TransformMethod.Bpp8ToMany:
                        {
                            if (_transMethod == TransformMethod.Bpp1ToMany)
                            {
                                srcRow = Expand1BppRow(srcRow, so);
                                so = 0;
                            }
                            for (int col = _destClip.Left; col < _destClip.Right; ++col)
                            {
                                PixelWeight pw = _weightTable.GetPixelWeight(col);
                                int n = pw.Count;
                                uint destR = 0, destG = 0, destB = 0;
                                unchecked
                                {
                                    for (int k = 0; k < n; k++)
                                    {
                                        uint argb = _srcPalette[srcRow[so + pw.SrcStart + k]];
                                        uint w = pw.Weights[pw.WeightOffset + k];
                                        if (_destFormat == FxDibFormat.Bgr)
                                        {
                                            destR += w * (byte)(argb >> 16);
                                            destG += w * (byte)(argb >> 8);
                                            destB += w * (byte)argb;
                                        }
                                        else
                                        {
                                            destB += w * (byte)(argb >> 24);
                                            destG += w * (byte)(argb >> 16);
                                            destR += w * (byte)(argb >> 8);
                                        }
                                    }
                                }
                                _interBuf[di] = PixelFromFixed(destB);
                                _interBuf[di + 1] = PixelFromFixed(destG);
                                _interBuf[di + 2] = PixelFromFixed(destR);
                                di += 3;
                            }
                            break;
                        }
                    case TransformMethod.ManyToMany:
                        {
                            int srcBpp = bpp;
                            for (int col = _destClip.Left; col < _destClip.Right; col++)
                            {
                                PixelWeight pw = _weightTable.GetPixelWeight(col);
                                int n = pw.Count;
                                uint destR = 0, destG = 0, destB = 0;
                                unchecked
                                {
                                    for (int k = 0; k < n; k++)
                                    {
                                        int sp = so + (pw.SrcStart + k) * srcBpp;
                                        uint w = pw.Weights[pw.WeightOffset + k];
                                        destB += w * srcRow[sp];
                                        destG += w * srcRow[sp + 1];
                                        destR += w * srcRow[sp + 2];
                                    }
                                }
                                _interBuf[di] = PixelFromFixed(destB);
                                _interBuf[di + 1] = PixelFromFixed(destG);
                                _interBuf[di + 2] = PixelFromFixed(destR);
                                di += bpp;
                            }
                            break;
                        }
                    case TransformMethod.ManyToManyWithAlpha:
                        {
                            for (int col = _destClip.Left; col < _destClip.Right; col++)
                            {
                                PixelWeight pw = _weightTable.GetPixelWeight(col);
                                int n = pw.Count;
                                uint destA = 0, destR = 0, destG = 0, destB = 0;
                                unchecked
                                {
                                    for (int k = 0; k < n; k++)
                                    {
                                        int sp = so + (pw.SrcStart + k) * 4;
                                        uint pixelWeight = pw.Weights[pw.WeightOffset + k] * srcRow[sp + 3] / 255;
                                        destB += pixelWeight * srcRow[sp];
                                        destG += pixelWeight * srcRow[sp + 1];
                                        destR += pixelWeight * srcRow[sp + 2];
                                        destA += pixelWeight;
                                    }
                                }
                                _interBuf[di] = PixelFromFixed(destB);
                                _interBuf[di + 1] = PixelFromFixed(destG);
                                _interBuf[di + 2] = PixelFromFixed(destR);
                                _interBuf[di + 3] = PixelFromFixed(unchecked(255 * destA));
                                di += 4;
                            }
                            break;
                        }
                }
            }
            return false;
        }

        internal void StretchVert()
        {
            if (_destHeight == 0)
            {
                return;
            }
            WeightTable table = new WeightTable();
            if (!table.CalculateWeights(_destHeight, _destClip.Top, _destClip.Bottom, _srcHeight, _srcClip.Top,
                                        _srcClip.Bottom, _resampleOptions))
            {
                return;
            }
            int destCols = _destClip.Right - _destClip.Left;
            if (destCols <= 0)
            {
                return;
            }
            int destBpp = _destBpp / 8;
            int rowBytes = destCols * destBpp;
            uint[] accum = new uint[rowBytes];

            for (int row = _destClip.Top; row < _destClip.Bottom; ++row)
            {
                PixelWeight pw = table.GetPixelWeight(row);
                int n = pw.Count;
                if (n != 0 && (pw.SrcStart < _srcClip.Top || pw.SrcEnd >= _srcClip.Bottom))
                {
                    throw new InvalidOperationException("Weight range outside the source clip.");
                }
                if (n == 0)
                {
                    Array.Clear(accum, 0, accum.Length);
                }
                unchecked
                {
                    for (int i = 0; i < n; ++i)
                    {
                        uint pixelWeight = pw.Weights[pw.WeightOffset + i];
                        int srcRowOff = (pw.SrcStart - _srcClip.Top + i) * _interPitch;
                        if (i == 0)
                        {
                            for (int k = 0; k < rowBytes; k++)
                            {
                                accum[k] = pixelWeight * _interBuf[srcRowOff + k];
                            }
                        }
                        else
                        {
                            for (int k = 0; k < rowBytes; k++)
                            {
                                accum[k] += pixelWeight * _interBuf[srcRowOff + k];
                            }
                        }
                    }
                }

                switch (_transMethod)
                {
                    case TransformMethod.Bpp1To8:
                    case TransformMethod.Bpp1ToMany:
                    case TransformMethod.Bpp8To8:
                        if (destBpp == 1)
                        {
                            for (int k = 0; k < rowBytes; k++)
                            {
                                _destScanline[k] = PixelFromFixed(accum[k]);
                            }
                        }
                        else
                        {
                            // Only the first channel of each pixel is written.
                            for (int k = 0; k < rowBytes; k += destBpp)
                            {
                                _destScanline[k] = PixelFromFixed(accum[k]);
                            }
                        }
                        break;
                    case TransformMethod.Bpp8ToMany:
                    case TransformMethod.ManyToMany:
                        if (destBpp == 3)
                        {
                            for (int k = 0; k < rowBytes; k++)
                            {
                                _destScanline[k] = PixelFromFixed(accum[k]);
                            }
                        }
                        else
                        {
                            // BGRA/BGRx destination: the fourth byte (alpha) is left untouched.
                            for (int k = 0; k < rowBytes; k += 4)
                            {
                                _destScanline[k] = PixelFromFixed(accum[k]);
                                _destScanline[k + 1] = PixelFromFixed(accum[k + 1]);
                                _destScanline[k + 2] = PixelFromFixed(accum[k + 2]);
                            }
                        }
                        break;
                    case TransformMethod.ManyToManyWithAlpha:
                        for (int k = 0; k < rowBytes; k += 4)
                        {
                            uint accAlpha = accum[k + 3];
                            if (accAlpha != 0)
                            {
                                int r = unchecked((int)(accum[k + 2] * 255 / accAlpha));
                                int g = unchecked((int)(accum[k + 1] * 255 / accAlpha));
                                int b = unchecked((int)(accum[k] * 255 / accAlpha));
                                _destScanline[k] = (byte)Math.Min(Math.Max(b, 0), 255);
                                _destScanline[k + 1] = (byte)Math.Min(Math.Max(g, 0), 255);
                                _destScanline[k + 2] = (byte)Math.Min(Math.Max(r, 0), 255);
                            }
                            _destScanline[k + 3] = PixelFromFixed(accAlpha);
                        }
                        break;
                }
                _destBitmap.ComposeScanline(row - _destClip.Top, _destScanline, 0);
            }
        }

        private byte[] Expand1BppRow(byte[] srcRow, int so)
        {
            int srcBytes = _expandedRow.Length / 8;
            for (int i = 0; i < srcBytes; ++i)
            {
                byte v = srcRow[so + i];
                for (int bit = 0; bit < 8; ++bit)
                {
                    _expandedRow[i * 8 + bit] = ((v >> (7 - bit)) & 1) != 0 ? (byte)255 : (byte)0;
                }
            }
            return _expandedRow;
        }
    }
}
