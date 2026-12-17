// Port of: core/fxge/dib/cfx_imagetransformer.h, cfx_imagetransformer.cpp
// Project: PdfViewerLibrary.Engine (C# port of PDFium's rendering layer).
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
// Original code copyright 2014 Foxit Software Inc. http://www.foxitsoftware.com
// Left out: progressive operation (PauseIndicator) and the CMYK branch of CalcColor, which cannot be
// reached (the transformed bitmap is only ever a BGRA bitmap or an 8 bpp mask).
using System;

namespace PdfViewerLibrary.Engine.Rendering.Dib
{
    /// <summary>CFX_ImageTransformer: draws a bitmap through an affine matrix.</summary>
    public sealed class ImageTransformer
    {
        private struct BilinearData
        {
            public int ResX, ResY, SrcColL, SrcRowL, SrcColR, SrcRowR, RowOffsetL, RowOffsetR;
        }

        private enum StretchType { None, Normal, Rotate, Other }

        private const int Base = 256;
        private const float Fix16 = 0.05f;
        private const byte OpaqueAlpha = 0xff;

        private readonly DibBase _src;
        private readonly CfxMatrix _matrix;
        private FxRect _stretchClip;
        private FxRect _result;
        private CfxMatrix _destToStretch = CfxMatrix.Identity;
        private ImageStretcher _stretcher;
        private readonly BitmapStorer _storer = new BitmapStorer();
        private readonly FxDibResampleOptions _resampleOptions;
        private StretchType _type = StretchType.None;

        public ImageTransformer(DibBase source, CfxMatrix matrix, FxDibResampleOptions options, FxRect? clip)
        {
            _src = source;
            _matrix = matrix;
            _resampleOptions = options;

            FxRect resultRect = _matrix.GetUnitRect().GetClosestRect();
            FxRect resultClip = resultRect;
            if (clip.HasValue)
            {
                resultClip.Intersect(clip.Value);
            }
            if (resultClip.IsEmpty)
            {
                return;
            }
            _result = resultClip;
            if (Math.Abs(_matrix.A) < Math.Abs(_matrix.B) / 20 && Math.Abs(_matrix.D) < Math.Abs(_matrix.C) / 20 &&
                Math.Abs(_matrix.A) < 0.5f && Math.Abs(_matrix.D) < 0.5f)
            {
                int destWidth = resultRect.Width;
                int destHeight = resultRect.Height;
                resultClip.Offset(-resultRect.Left, -resultRect.Top);
                resultClip = resultClip.SwappedClipBox(destWidth, destHeight, _matrix.C > 0, _matrix.B < 0);
                _stretcher = new ImageStretcher(_storer, _src, destHeight, destWidth, resultClip, _resampleOptions);
                _stretcher.Start();
                _type = StretchType.Rotate;
                return;
            }
            if (Math.Abs(_matrix.B) < Fix16 && Math.Abs(_matrix.C) < Fix16)
            {
                float destWidthF = _matrix.A > 0 ? (float)Math.Ceiling(_matrix.A) : (float)Math.Floor(_matrix.A);
                float destHeightF = _matrix.D > 0 ? -(float)Math.Ceiling(_matrix.D) : -(float)Math.Floor(_matrix.D);
                if (!StretchEngine.IsValidDestinationDimension(destWidthF) ||
                    !StretchEngine.IsValidDestinationDimension(destHeightF))
                {
                    return;
                }
                int destWidth = (int)destWidthF;
                int destHeight = (int)destHeightF;
                resultClip.Offset(-resultRect.Left, -resultRect.Top);
                _stretcher = new ImageStretcher(_storer, _src, destWidth, destHeight, resultClip, _resampleOptions);
                _stretcher.Start();
                _type = StretchType.Normal;
                return;
            }

            float stretchWidthF = (float)Math.Ceiling(CfxMath.Hypot(_matrix.A, _matrix.B));
            if (!StretchEngine.IsValidDestinationDimension(stretchWidthF))
            {
                return;
            }
            int stretchWidth = (int)stretchWidthF;
            if (stretchWidth == 0)
            {
                return;
            }
            float stretchHeightF = (float)Math.Ceiling(CfxMath.Hypot(_matrix.C, _matrix.D));
            if (!StretchEngine.IsValidDestinationDimension(stretchHeightF))
            {
                return;
            }
            int stretchHeight = (int)stretchHeightF;
            if (stretchHeight == 0)
            {
                return;
            }

            CfxMatrix stretchToDest = new CfxMatrix(1.0f, 0.0f, 0.0f, -1.0f, 0.0f, stretchHeight);
            stretchToDest.Concat(new CfxMatrix(_matrix.A / stretchWidth, _matrix.B / stretchWidth,
                                               _matrix.C / stretchHeight, _matrix.D / stretchHeight,
                                               _matrix.E, _matrix.F));
            CfxMatrix destToStretch = stretchToDest.GetInverse();

            FxRect stretchClip = destToStretch.TransformRect(new CfxFloatRect(resultClip)).GetOuterRect();
            if (!stretchClip.Valid())
            {
                return;
            }
            stretchClip.Intersect(0, 0, stretchWidth, stretchHeight);
            if (!stretchClip.Valid())
            {
                return;
            }
            _destToStretch = destToStretch;
            _stretchClip = stretchClip;
            _stretcher = new ImageStretcher(_storer, _src, stretchWidth, stretchHeight, _stretchClip, _resampleOptions);
            _stretcher.Start();
            _type = StretchType.Other;
        }

        /// <summary>The destination rectangle of the transformed bitmap.</summary>
        public FxRect Result { get { return _result; } }

        public bool Continue()
        {
            if (_type == StretchType.None)
            {
                return false;
            }
            if (_stretcher.Continue())
            {
                return true;
            }
            switch (_type)
            {
                case StretchType.Normal:
                    return false;
                case StretchType.Rotate:
                    ContinueRotate();
                    return false;
                case StretchType.Other:
                    ContinueOther();
                    return false;
            }
            return false;
        }

        public DibBitmap DetachBitmap()
        {
            return _storer.Detach();
        }

        private void ContinueRotate()
        {
            if (_storer.GetBitmap() != null)
            {
                _storer.Replace(_storer.GetBitmap().SwapXY(_matrix.C > 0, _matrix.B < 0));
            }
        }

        private void ContinueOther()
        {
            DibBitmap srcBitmap = _storer.GetBitmap();
            if (srcBitmap == null)
            {
                return;
            }
            DibBitmap transformed = new DibBitmap();
            FxDibFormat destFormat = _stretcher.Source.IsMaskFormat ? FxDibFormat.Mask8bpp : FxDibFormat.Bgra;
            if (!transformed.Create(_result.Width, _result.Height, destFormat))
            {
                return;
            }
            CfxMatrix result2Stretch = new CfxMatrix(1.0f, 0.0f, 0.0f, 1.0f, _result.Left, _result.Top);
            result2Stretch.Concat(_destToStretch);
            result2Stretch.Translate(-_stretchClip.Left, -_stretchClip.Top);

            byte[] buf = srcBitmap.GetBuffer();
            int pitch = (int)srcBitmap.Pitch;
            if (srcBitmap.IsMaskFormat)
            {
                DoBilinearLoop(transformed, result2Stretch, buf, pitch, 1, delegate (BilinearData d, byte[] dest, int p)
                {
                    dest[p] = BilinearInterpolate(buf, d, 1, 0);
                });
                _storer.Replace(transformed);
                return;
            }
            int srcBytesPerPixel = srcBitmap.Bpp / 8;
            int destBytesPerPixel = transformed.Bpp / 8;
            if (srcBytesPerPixel == 1)
            {
                uint[] argb = new uint[256];
                if (srcBitmap.HasPalette)
                {
                    Array.Copy(srcBitmap.GetPalette(), argb, 256);
                }
                else
                {
                    for (uint i = 0; i < 256; ++i)
                    {
                        argb[i] = FxDib.ArgbEncode(0xff, i, i, i);
                    }
                }
                DoBilinearLoop(transformed, result2Stretch, buf, pitch, destBytesPerPixel,
                               delegate (BilinearData d, byte[] dest, int p)
                               {
                                   byte idx = BilinearInterpolate(buf, d, 1, 0);
                                   FxDib.SetDib(dest, p, argb[idx]);
                               });
            }
            else if (!srcBitmap.IsAlphaFormat)
            {
                DoBilinearLoop(transformed, result2Stretch, buf, pitch, destBytesPerPixel,
                               delegate (BilinearData d, byte[] dest, int p)
                               {
                                   byte b = BilinearInterpolate(buf, d, srcBytesPerPixel, 0);
                                   byte g = BilinearInterpolate(buf, d, srcBytesPerPixel, 1);
                                   byte r = BilinearInterpolate(buf, d, srcBytesPerPixel, 2);
                                   FxDib.SetDib(dest, p, FxDib.ArgbEncode(OpaqueAlpha, r, g, b));
                               });
            }
            else
            {
                DoBilinearLoop(transformed, result2Stretch, buf, pitch, destBytesPerPixel,
                               delegate (BilinearData d, byte[] dest, int p)
                               {
                                   byte b = BilinearInterpolate(buf, d, srcBytesPerPixel, 0);
                                   byte g = BilinearInterpolate(buf, d, srcBytesPerPixel, 1);
                                   byte r = BilinearInterpolate(buf, d, srcBytesPerPixel, 2);
                                   byte a = BilinearInterpolate(buf, d, srcBytesPerPixel, 3);
                                   FxDib.SetDib(dest, p, FxDib.ArgbEncode(a, r, g, b));
                               });
            }
            _storer.Replace(transformed);
        }

        private delegate void BilinearFunc(BilinearData data, byte[] dest, int destPos);

        private static byte BilinearInterpolate(byte[] buf, BilinearData data, int bytesPerPixel, int cOffset)
        {
            int iResx = 255 - data.ResX;
            int colBppL = data.SrcColL * bytesPerPixel;
            int colBppR = data.SrcColR * bytesPerPixel;
            int bufU = data.RowOffsetL + cOffset;
            int bufD = data.RowOffsetR + cOffset;
            int pos0 = bufU + colBppL;
            int pos1 = bufU + colBppR;
            int pos2 = bufD + colBppL;
            int pos3 = bufD + colBppR;
            byte rPos0 = (byte)((buf[pos0] * iResx + buf[pos1] * data.ResX) >> 8);
            byte rPos1 = (byte)((buf[pos2] * iResx + buf[pos3] * data.ResX) >> 8);
            return (byte)((rPos0 * (255 - data.ResY) + rPos1 * data.ResY) >> 8);
        }

        private static void BilinearTransform(int a, int b, int c, int d, int e, int f, int x, int y, out int x1,
                                              out int y1, out int resX, out int resY)
        {
            float vx = a * (float)x + c * (float)y + e + Base / 2;
            float vy = b * (float)x + d * (float)y + f + Base / 2;
            int fixedX = CfxMath.SaturatedInt(vx);
            int fixedY = CfxMath.SaturatedInt(vy);
            x1 = fixedX / Base;
            y1 = fixedY / Base;
            resX = fixedX % Base;
            resY = fixedY % Base;
            if (resX < 0 && resX > -Base)
            {
                resX = Base + resX;
            }
            if (resY < 0 && resY > -Base)
            {
                resY = Base + resY;
            }
        }

        private void DoBilinearLoop(DibBitmap bitmap, CfxMatrix matrix, byte[] buf, int pitch, int increment, BilinearFunc func)
        {
            int a = CfxMath.RoundF(matrix.A * Base);
            int b = CfxMath.RoundF(matrix.B * Base);
            int c = CfxMath.RoundF(matrix.C * Base);
            int d = CfxMath.RoundF(matrix.D * Base);
            int e = CfxMath.RoundF(matrix.E * Base);
            int f = CfxMath.RoundF(matrix.F * Base);
            FxRect clipRect = _stretchClip;
            for (int row = 0; row < _result.Height; row++)
            {
                int off;
                byte[] dest = bitmap.GetScanline(row, out off);
                for (int col = 0; col < _result.Width; col++)
                {
                    BilinearData bd = new BilinearData();
                    BilinearTransform(a, b, c, d, e, f, col, row, out bd.SrcColL, out bd.SrcRowL, out bd.ResX, out bd.ResY);
                    if (bd.SrcColL >= 0 && bd.SrcColL <= clipRect.Width && bd.SrcRowL >= 0 && bd.SrcRowL <= clipRect.Height)
                    {
                        if (bd.SrcColL == clipRect.Width) bd.SrcColL--;
                        if (bd.SrcRowL == clipRect.Height) bd.SrcRowL--;
                        bd.SrcColR = bd.SrcColL + 1;
                        bd.SrcRowR = bd.SrcRowL + 1;
                        if (bd.SrcColR == clipRect.Width) bd.SrcColR--;
                        if (bd.SrcRowR == clipRect.Height) bd.SrcRowR--;
                        bd.RowOffsetL = bd.SrcRowL * pitch;
                        bd.RowOffsetR = bd.SrcRowR * pitch;
                        func(bd, dest, off);
                    }
                    off += increment;
                }
            }
        }
    }
}
