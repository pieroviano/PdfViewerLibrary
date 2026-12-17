// Ported from pdf.js src/core/image.js (PDFImage), part of PdfViewerLibrary.Engine (pdf.js commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
//
// Left out (browser only): OffscreenCanvas/ImageBitmap output (createBitmap, every isOffscreenCanvasSupported
// branch), ImageDecoder (getTransferableImage / #getImage), the ImageResizer based down-scaling decisions
// (needsToBeResized, getReducePower, getReducePowerForJPX: JPEG 2000 images are never decoded at a reduced
// resolution) and all async/Promise plumbing. The reduction helpers that do not depend on a canvas are kept:
// FillDownscaledRgba and CreateDownscaledImageData (pdf.js _fillDownscaledRgba).
// Adapted: the JPEG 2000 decoder of this engine is the JavaScript one of pdf.js 3.11, which has no
// numComponents / isIndexedColormap / smaskInData options; the channel selection those options perform in the
// OpenJPEG based decoder of pdf.js HEAD is done by AdaptJpxData on its interleaved 8-bit output.
// Typed array stores: Uint8ClampedArray stores use JsMath.ToUint8Clamped, Uint8Array/Uint16Array stores of the
// decode step truncate like JavaScript. Missing source samples read as 0 (undefined | x in JavaScript).
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Filters;
using PdfViewerLibrary.Engine.Functions;

namespace PdfViewerLibrary.Engine.Images
{
    /// <summary>Everything <see cref="PdfImage.BuildImage"/> needs (the options object of pdf.js).</summary>
    public sealed class PdfImageOptions
    {
        public IXRef Xref { get; set; }

        /// <summary>The resources used to resolve colour space names of inline images.</summary>
        public Dict Res { get; set; }

        /// <summary>The image stream (its dictionary holds Width, Height, ColorSpace, ...).</summary>
        public BaseStream Image { get; set; }

        public bool IsInline { get; set; }
        public PdfFunctionFactory PdfFunctionFactory { get; set; }
        public GlobalColorSpaceCache GlobalColorSpaceCache { get; set; }
        public LocalColorSpaceCache LocalColorSpaceCache { get; set; }
    }

    /// <summary>
    /// An image XObject or inline image prepared for drawing: decode array, colour space, mask / soft mask.
    /// <see cref="CreateImageData"/> produces its pixels.
    /// </summary>
    public sealed class PdfImage
    {
        private sealed class JpxOptions
        {
            public int NumComponents;
            public bool IsIndexedColormap;
            public bool SmaskInData;
            public int SourceComponents;
        }

        // Image samples: bytes for bpc <= 8, 16-bit words above.
        private sealed class Comps
        {
            public byte[] B;
            public ushort[] W;

            public int Length { get { return B != null ? B.Length : W.Length; } }

            // -1 for a missing sample (undefined in pdf.js).
            public int Get(int i)
            {
                if (i < 0) return -1;
                if (B != null) return i < B.Length ? B[i] : -1;
                return i < W.Length ? W[i] : -1;
            }

            public void Set(int i, int v)
            {
                if (i < 0 || i >= Length) return;
                if (B != null) B[i] = (byte)v; else W[i] = (ushort)v;
            }
        }

        private BaseStream _image;
        private int _width;
        private int _height;
        private int _bpc;
        private int _numComps;
        private bool _interpolate;
        private bool _imageMask;
        private double[] _matte;
        private ColorSpace _colorSpace;
        private double[] _decode;
        private bool _needsDecode;
        private double[] _decodeCoefficients;
        private double[] _decodeAddends;
        private PdfImage _smask;
        private PdfImage _maskImage;
        private double[] _colorKeyMask;
        private JpxOptions _jpx;
        private bool _jpxPremultiplied;
        private byte[] _preblendMatte;

        private PdfImage() { }

        public int Width { get { return _width; } }
        public int Height { get { return _height; } }
        public bool Interpolate { get { return _interpolate; } }
        public bool IsImageMask { get { return _imageMask; } }

        /// <summary>The /Matte colour of a soft mask image, or null.</summary>
        public double[] Matte { get { return _matte; } }

        /// <summary>Bits per component of the samples.</summary>
        public int Bpc { get { return _bpc; } }

        public int NumComps { get { return _numComps; } }

        /// <summary>The colour space; null for an image mask.</summary>
        public ColorSpace ColorSpace { get { return _colorSpace; } }

        /// <summary>The /Decode array, or null.</summary>
        public double[] Decode { get { return _decode; } }

        /// <summary>True when the /Decode array is not the default one of the colour space.</summary>
        public bool NeedsDecode { get { return _needsDecode; } }

        public PdfImage SoftMask { get { return _smask; } }

        /// <summary>The explicit /Mask image, or null.</summary>
        public PdfImage MaskImage { get { return _maskImage; } }

        /// <summary>The colour key mask ranges (min, max per component), or null.</summary>
        public double[] ColorKeyMask { get { return _colorKeyMask; } }

        /// <summary>Width of the output: the widest of the image, its soft mask and its explicit mask.</summary>
        public int DrawWidth
        {
            get { return Math.Max(_width, Math.Max(_smask != null ? _smask._width : 0, _maskImage != null ? _maskImage._width : 0)); }
        }

        public int DrawHeight
        {
            get { return Math.Max(_height, Math.Max(_smask != null ? _smask._height : 0, _maskImage != null ? _maskImage._height : 0)); }
        }

        private static bool Truthy(object v)
        {
            if (v == null) return false;
            if (v is bool) return (bool)v;
            if (PdfNumber.IsNumber(v))
            {
                double d = PdfNumber.ToDouble(v);
                return d != 0 && !double.IsNaN(d);
            }
            var s = v as string;
            if (s != null) return s.Length > 0;
            return true;
        }

        private static double[] ToDoubles(object arr, IXRef xref)
        {
            var list = arr as List<object>;
            if (list == null) return null;
            var result = new double[list.Count];
            for (int i = 0; i < result.Length; i++)
            {
                object v = xref != null ? xref.FetchIfRef(list[i]) : list[i];
                result[i] = PdfNumber.IsNumber(v) ? PdfNumber.ToDouble(v) : double.NaN;
            }
            return result;
        }

        private static int ToDimension(double v, string what)
        {
            if (v > int.MaxValue) throw new FormatError("Image " + what + " too large: " + v);
            int n = (int)v;
            if (n < 1) throw new FormatError("Invalid image " + what + ": " + v);
            return n;
        }

        /// <summary>
        /// Prepares an image for drawing: reads its dictionary, the colour space, the decode array and builds the
        /// /SMask or /Mask image. Throws <see cref="FormatError"/> for unusable images.
        /// </summary>
        public static PdfImage BuildImage(PdfImageOptions options)
        {
            if (options == null) throw new ArgumentNullException("options");
            if (options.Image == null || options.Image.Dict == null) throw new FormatError("Image stream without dictionary.");
            Dict dict = options.Image.Dict;
            object smask = dict.Get("SMask");
            object mask = dict.Get("Mask");
            if (Truthy(smask))
            {
                mask = null;
                if (!(smask is BaseStream))
                {
                    PdfLog.Warn("Unsupported /SMask format.");
                    smask = null;
                }
            }
            else if (Truthy(mask) && !(mask is BaseStream || mask is List<object>))
            {
                PdfLog.Warn("Unsupported /Mask format.");
                mask = null;
            }
            var image = new PdfImage();
            image.Initialize(options, options.Image, smask as BaseStream, mask, false, 0, 0);
            return image;
        }

        private void Initialize(PdfImageOptions o, BaseStream image, BaseStream smask, object mask, bool isMask,
            int fallbackWidth, int fallbackHeight)
        {
            IXRef xref = o.Xref;
            _image = image;
            Dict dict = image.Dict;

            // pdf.js sets these on the stream object for JPX and JBIG2 images.
            int imageWidth = 0, imageHeight = 0, imageNumComps = 0, imageBpc = 0;

            object filter = dict.Get("F", "Filter");
            string filterName = null;
            var filterNameObj = filter as Name;
            if (filterNameObj != null)
            {
                filterName = filterNameObj.Value;
            }
            else
            {
                var filterList = filter as List<object>;
                if (filterList != null && filterList.Count > 0)
                {
                    var lastFilter = xref.FetchIfRef(filterList[filterList.Count - 1]) as Name;
                    if (lastFilter != null) filterName = lastFilter.Value;
                }
            }
            switch (filterName)
            {
                case "JPXDecode":
                    {
                        BaseStream source = image.Source;
                        if (source == null) throw new FormatError("JPXDecode image without JPX data.");
                        var props = new JpxImage();
                        props.ParseImageProperties(source);
                        imageWidth = props.Width;
                        imageHeight = props.Height;
                        imageNumComps = props.ComponentsCount;
                        imageBpc = props.BitsPerComponent;
                        source.Reset();
                        object smaskInData = dict.Get("SMaskInData");
                        _jpx = new JpxOptions
                        {
                            NumComponents = 0,
                            IsIndexedColormap = false,
                            SmaskInData = PdfNumber.IsNumber(smaskInData) && PdfNumber.ToDouble(smaskInData) >= 1,
                            SourceComponents = imageNumComps,
                        };
                    }
                    break;
                case "JBIG2Decode":
                    imageBpc = 1;
                    imageNumComps = 1;
                    break;
            }

            object widthObj = dict.Get("W", "Width");
            object heightObj = dict.Get("H", "Height");
            double widthValue = PdfNumber.IsNumber(widthObj) ? PdfNumber.ToDouble(widthObj) : double.NaN;
            double heightValue = PdfNumber.IsNumber(heightObj) ? PdfNumber.ToDouble(heightObj) : double.NaN;
            int width, height;

            if (imageWidth > 0 && imageHeight > 0 && (imageWidth != widthValue || imageHeight != heightValue))
            {
                PdfLog.Warn("PDFImage - using the Width/Height of the image data, rather than the image dictionary.");
                width = imageWidth;
                height = imageHeight;
            }
            else
            {
                bool validWidth = widthValue > 0, validHeight = heightValue > 0;
                if (!validWidth || !validHeight)
                {
                    if (fallbackWidth <= 0 || fallbackHeight <= 0)
                    {
                        throw new FormatError("Invalid image width: " + widthObj + " or height: " + heightObj);
                    }
                    PdfLog.Warn("PDFImage - using the Width/Height of the parent image, for SMask/Mask data.");
                    if (!validWidth) widthValue = fallbackWidth;
                    if (!validHeight) heightValue = fallbackHeight;
                }
                width = ToDimension(widthValue, "width");
                height = ToDimension(heightValue, "height");
            }
            PdfLimits.CheckedPixels(width, height, "the image");
            _width = width;
            _height = height;

            _interpolate = Truthy(dict.Get("I", "Interpolate"));
            _imageMask = Truthy(dict.Get("IM", "ImageMask"));
            object matteObj = dict.GetArray("Matte");
            _matte = Truthy(matteObj) ? ToDoubles(matteObj, xref) : null;

            int bitsPerComponent = imageBpc;
            if (bitsPerComponent == 0)
            {
                object bpcObj = dict.Get("BPC", "BitsPerComponent");
                if (Truthy(bpcObj) && PdfNumber.IsNumber(bpcObj))
                {
                    bitsPerComponent = PdfNumber.ToInt(bpcObj);
                }
                else if (_imageMask)
                {
                    bitsPerComponent = 1;
                }
                else
                {
                    throw new FormatError("Bits per component missing in image: " + _imageMask);
                }
            }
            if (bitsPerComponent < 1 || bitsPerComponent > 16)
            {
                throw new FormatError("Unsupported bits per component: " + bitsPerComponent);
            }
            _bpc = bitsPerComponent;

            if (!_imageMask)
            {
                object colorSpace = dict.GetRaw("CS");
                if (!Truthy(colorSpace)) colorSpace = dict.GetRaw("ColorSpace");
                bool hasColorSpace = Truthy(colorSpace);

                if (_jpx != null && _jpx.SmaskInData)
                {
                    object smaskInData = dict.Get("SMaskInData");
                    if (PdfNumber.IsNumber(smaskInData) && PdfNumber.ToDouble(smaskInData) == 2)
                    {
                        _jpxPremultiplied = true;
                        if (_matte != null)
                        {
                            ColorSpace matteColorSpace = ColorSpaceUtils.Parse(hasColorSpace ? colorSpace : Name.Get("DeviceRGB"),
                                xref, o.IsInline ? o.Res : null, o.PdfFunctionFactory, o.GlobalColorSpaceCache,
                                o.LocalColorSpaceCache);
                            _preblendMatte = matteColorSpace.GetRgb(_matte, 0);
                        }
                    }
                }

                if (!hasColorSpace)
                {
                    if (_jpx != null)
                    {
                        colorSpace = Name.Get("DeviceRGBA");
                    }
                    else
                    {
                        switch (imageNumComps)
                        {
                            case 1:
                                colorSpace = Name.Get("DeviceGray");
                                break;
                            case 3:
                                colorSpace = Name.Get("DeviceRGB");
                                break;
                            case 4:
                                colorSpace = Name.Get("DeviceCMYK");
                                break;
                            default:
                                throw new PdfException("Images with " + imageNumComps + " color components not supported.");
                        }
                    }
                }
                else if (_jpx != null && _jpx.SmaskInData)
                {
                    // If the jpx image has a color space then it mustn't be used in order to be able to use the
                    // color space that comes from the pdf.
                    colorSpace = Name.Get("DeviceRGBA");
                }

                _colorSpace = ColorSpaceUtils.Parse(colorSpace, xref, o.IsInline ? o.Res : null, o.PdfFunctionFactory,
                    o.GlobalColorSpaceCache, o.LocalColorSpaceCache);
                _numComps = _colorSpace.NumComps;
                if (_numComps < 1) throw new FormatError("Unsupported image colour space: " + _colorSpace.Name);

                if (_jpx != null)
                {
                    _jpx.NumComponents = _colorSpace.Name == "DeviceRGBA" ? 0 : _numComps;
                    _jpx.IsIndexedColormap = _colorSpace.Name == "Indexed";
                }
            }
            else
            {
                _numComps = 1;
            }

            long rowBytes = ((long)width * _numComps * _bpc + 7) >> 3;
            if (rowBytes * height > int.MaxValue) throw new FormatError("Image too large: " + width + "x" + height);
            PdfLimits.CheckedRaster(width, height, _numComps, _bpc, "the image");

            object decodeObj = dict.GetArray("D", "Decode");
            _decode = ToDoubles(decodeObj, xref);
            _needsDecode = false;
            if (_decode != null &&
                ((_colorSpace != null && !_colorSpace.IsDefaultDecode(_decode, bitsPerComponent)) ||
                 (isMask && !ColorSpace.IsDefaultDecodeMap(_decode, 1))))
            {
                _needsDecode = true;
                // Do some preprocessing to avoid more math.
                int max = (1 << bitsPerComponent) - 1;
                int count = (_decode.Length + 1) / 2;
                _decodeCoefficients = new double[count];
                _decodeAddends = new double[count];
                bool isIndexed = _colorSpace != null && _colorSpace.Name == "Indexed";
                for (int i = 0, j = 0; i < _decode.Length; i += 2, ++j)
                {
                    double dmin = _decode[i];
                    double dmax = i + 1 < _decode.Length ? _decode[i + 1] : double.NaN;
                    _decodeCoefficients[j] = isIndexed ? (dmax - dmin) / max : dmax - dmin;
                    _decodeAddends[j] = isIndexed ? dmin : max * dmin;
                }
            }

            if (smask != null)
            {
                // Provide fallback width/height values for corrupt SMask images (see issue19611.pdf).
                _smask = new PdfImage();
                _smask.Initialize(o, smask, null, null, false, width, height);
            }
            else if (mask != null)
            {
                var maskStream = mask as BaseStream;
                if (maskStream != null)
                {
                    object imageMask = maskStream.Dict != null ? maskStream.Dict.Get("IM", "ImageMask") : null;
                    if (!Truthy(imageMask))
                    {
                        PdfLog.Warn("Ignoring /Mask in image without /ImageMask.");
                    }
                    else
                    {
                        _maskImage = new PdfImage();
                        _maskImage.Initialize(o, maskStream, null, null, true, width, height);
                    }
                }
                else
                {
                    // Color key mask (just an array).
                    _colorKeyMask = ToDoubles(mask, xref);
                }
            }
        }

        /// <summary>
        /// Builds the bit mask of an image mask (/ImageMask true) stream (pdf.js <c>PDFImage.createMask</c>, without
        /// the canvas paths).
        /// </summary>
        public static ImageMaskData CreateMask(BaseStream image)
        {
            if (image == null || image.Dict == null) throw new FormatError("Image mask stream without dictionary.");
            Dict dict = image.Dict;
            object widthObj = dict.Get("W", "Width");
            object heightObj = dict.Get("H", "Height");
            if (!PdfNumber.IsNumber(widthObj) || !PdfNumber.IsNumber(heightObj))
            {
                throw new FormatError("Invalid image mask width: " + widthObj + " or height: " + heightObj);
            }
            int width = ToDimension(PdfNumber.ToDouble(widthObj), "width");
            int height = ToDimension(PdfNumber.ToDouble(heightObj), "height");

            bool interpolate = Truthy(dict.Get("I", "Interpolate"));
            double[] decode = ToDoubles(dict.GetArray("D", "Decode"), dict.Xref);
            bool inverseDecode = decode != null && decode.Length > 0 && decode[0] > 0;

            long computedLengthLong = (long)((width + 7) >> 3) * height;
            if (computedLengthLong > int.MaxValue) throw new FormatError("Image mask too large: " + width + "x" + height);
            int computedLength = (int)computedLengthLong;
            image.Reset();
            byte[] imgArray = image.GetBytes(computedLength);

            bool isSingleOpaquePixel = width == 1 && height == 1 &&
                inverseDecode == (imgArray.Length == 0 || (imgArray[0] & 128) != 0);
            if (isSingleOpaquePixel) return new ImageMaskData { IsSingleOpaquePixel = true };

            // |imgArray| might not contain full data for every pixel of the mask, so we need to distinguish
            // between |computedLength| and |actualLength|. In particular, if inverseDecode is true, then the
            // array we return must have a length of |computedLength|.
            int actualLength = imgArray.Length;
            byte[] data;
            if (!inverseDecode || computedLength == actualLength)
            {
                data = imgArray; // GetBytes already returned a private copy.
            }
            else
            {
                data = new byte[computedLength];
                Buffer.BlockCopy(imgArray, 0, data, 0, actualLength);
                for (int i = actualLength; i < computedLength; i++) data[i] = 0xff;
            }

            // If necessary, invert the original mask data (but not any extra we might have added above).
            if (inverseDecode)
            {
                for (int i = 0; i < actualLength; i++) data[i] ^= 0xff;
            }
            return new ImageMaskData { Data = data, Width = width, Height = height, Interpolate = interpolate };
        }

        private void DecodeBuffer(Comps buffer)
        {
            int bpc = _bpc;
            int numComps = _numComps;
            double[] decodeAddends = _decodeAddends;
            double[] decodeCoefficients = _decodeCoefficients;
            int max = (1 << bpc) - 1;
            int length = buffer.Length;

            if (bpc == 1)
            {
                // If the buffer needed decode that means it just needs to be inverted.
                for (int i = 0; i < length; i++) buffer.Set(i, buffer.Get(i) == 0 ? 1 : 0);
                return;
            }
            int index = 0;
            long total = (long)_width * _height;
            for (long i = 0; i < total; i++)
            {
                for (int j = 0; j < numComps; j++)
                {
                    if (index < length)
                    {
                        // Decode and clamp. The formula is different from the spec because we don't decode to
                        // float range [0,1], we decode it in the [0,max] range.
                        double a = j < decodeAddends.Length ? decodeAddends[j] : double.NaN;
                        double c = j < decodeCoefficients.Length ? decodeCoefficients[j] : double.NaN;
                        double v = JsMath.Clamp(a + buffer.Get(index) * c, 0, max);
                        buffer.Set(index, double.IsNaN(v) ? 0 : (int)v);
                    }
                    index++;
                }
            }
        }

        private Comps GetComponents(byte[] buffer)
        {
            int bpc = _bpc;

            // This image doesn't require any extra work.
            if (bpc == 8) return new Comps { B = buffer };

            int width = _width;
            int height = _height;
            int numComps = _numComps;

            long lengthLong = (long)width * height * numComps;
            if (lengthLong > int.MaxValue) throw new FormatError("Image too large.");
            int length = (int)lengthLong;
            int bufferPos = 0;
            var comps = new Comps();
            byte[] output8 = null;
            ushort[] output16 = null;
            if (bpc <= 8) comps.B = output8 = new byte[length];
            else comps.W = output16 = new ushort[length];
            int rowComps = width * numComps;
            int max = (1 << bpc) - 1;
            int i = 0;
            int buf;

            if (bpc == 1)
            {
                // Optimization for reading 1 bpc images.
                for (int j = 0; j < height; j++)
                {
                    int loop1End = i + (rowComps & ~7);
                    int loop2End = i + rowComps;

                    // unroll loop for all full bytes
                    while (i < loop1End)
                    {
                        buf = bufferPos < buffer.Length ? buffer[bufferPos] : 0;
                        bufferPos++;
                        output8[i] = (byte)((buf >> 7) & 1);
                        output8[i + 1] = (byte)((buf >> 6) & 1);
                        output8[i + 2] = (byte)((buf >> 5) & 1);
                        output8[i + 3] = (byte)((buf >> 4) & 1);
                        output8[i + 4] = (byte)((buf >> 3) & 1);
                        output8[i + 5] = (byte)((buf >> 2) & 1);
                        output8[i + 6] = (byte)((buf >> 1) & 1);
                        output8[i + 7] = (byte)(buf & 1);
                        i += 8;
                    }

                    // handle remaining bits
                    if (i < loop2End)
                    {
                        buf = bufferPos < buffer.Length ? buffer[bufferPos] : 0;
                        bufferPos++;
                        int mask = 128;
                        while (i < loop2End)
                        {
                            output8[i++] = (byte)((buf & mask) != 0 ? 1 : 0);
                            mask >>= 1;
                        }
                    }
                }
            }
            else
            {
                // The general case that handles all other bpc values.
                int bits = 0;
                buf = 0;
                for (i = 0; i < length; ++i)
                {
                    if (i % rowComps == 0)
                    {
                        buf = 0;
                        bits = 0;
                    }

                    while (bits < bpc)
                    {
                        buf = (buf << 8) | (bufferPos < buffer.Length ? buffer[bufferPos] : 0);
                        bufferPos++;
                        bits += 8;
                    }

                    int remainingBits = bits - bpc;
                    int value = buf >> remainingBits;
                    value = value < 0 ? 0 : (value > max ? max : value);
                    if (output8 != null) output8[i] = (byte)value; else output16[i] = (ushort)value;
                    buf &= (1 << remainingBits) - 1;
                    bits = remainingBits;
                }
            }
            return comps;
        }

        // Writes the opacity of the pixels into the alpha channel of an RGBA buffer.
        private void FillOpacity(byte[] rgbaBuf, int width, int height, int actualHeight, Comps image)
        {
            const int Offset = 3, Stride = 4;
            if (_smask != null)
            {
                _smask.FillGrayBuffer(rgbaBuf, width, height, false, actualHeight, Offset, Stride);
            }
            else if (_maskImage != null)
            {
                // Single mask.
                _maskImage.FillGrayBuffer(rgbaBuf, width, height, true, actualHeight, Offset, Stride);
            }
            else if (_colorKeyMask != null)
            {
                // Color key mask: if any of the components are outside the range then they should be painted.
                double[] mask = _colorKeyMask;
                long total = (long)width * actualHeight;
                for (long i = 0; i < total; ++i)
                {
                    byte opacity = 0;
                    long imageOffset = i * _numComps;
                    for (int j = 0; j < _numComps; ++j)
                    {
                        int color = image.Get((int)(imageOffset + j));
                        if (color < 0) continue; // undefined compares false.
                        int maskOffset = j * 2;
                        if ((maskOffset < mask.Length && color < mask[maskOffset]) ||
                            (maskOffset + 1 < mask.Length && color > mask[maskOffset + 1]))
                        {
                            opacity = 255;
                            break;
                        }
                    }
                    rgbaBuf[i * Stride + Offset] = opacity;
                }
            }
            else
            {
                // No mask.
                long total = (long)width * actualHeight;
                for (long i = 0; i < total; ++i) rgbaBuf[i * Stride + Offset] = 255;
            }
        }

        private static void UndoPreblend(byte[] buffer, int length, int matteR, int matteG, int matteB)
        {
            for (int i = 0; i + 3 < length && i + 3 < buffer.Length; i += 4)
            {
                int alpha = buffer[i + 3];
                if (alpha == 0)
                {
                    // according formula we have to get Infinity in all components
                    // making it white (typical paper color) should be okay
                    buffer[i] = 255;
                    buffer[i + 1] = 255;
                    buffer[i + 2] = 255;
                    continue;
                }
                double k = 255.0 / alpha;
                buffer[i] = JsMath.ToUint8Clamped((buffer[i] - matteR) * k + matteR);
                buffer[i + 1] = JsMath.ToUint8Clamped((buffer[i + 1] - matteG) * k + matteG);
                buffer[i + 2] = JsMath.ToUint8Clamped((buffer[i + 2] - matteB) * k + matteB);
            }
        }

        private void UndoPreblend(byte[] buffer, int width, int height)
        {
            double[] matte = _smask != null ? _smask._matte : null;
            if (matte == null) return;
            byte[] matteRgb = _colorSpace.GetRgb(matte, 0);
            UndoPreblend(buffer, width * height * 4, matteRgb[0], matteRgb[1], matteRgb[2]);
        }

        /// <summary>
        /// Decodes the image and returns its pixels with the mask applied: <see cref="ImageKind.Grayscale1Bpp"/> or
        /// <see cref="ImageKind.Rgb24Bpp"/> for plain images (unless <paramref name="forceRGBA"/>), otherwise
        /// <see cref="ImageKind.Rgba32Bpp"/>. The size is <see cref="DrawWidth"/> x <see cref="DrawHeight"/>.
        /// </summary>
        public ImageData CreateImageData(bool forceRGBA = false)
        {
            if (_colorSpace == null) throw new FormatError("Cannot create image data for an image mask.");
            int drawWidth = DrawWidth;
            int drawHeight = DrawHeight;
            var imgData = new ImageData { Width = drawWidth, Height = drawHeight, Interpolate = _interpolate, Kind = ImageKind.None };

            int numComps = _numComps;
            int originalWidth = _width;
            int originalHeight = _height;
            int bpc = _bpc;

            // Rows start at byte boundary.
            int rowBytes = (int)(((long)originalWidth * numComps * bpc + 7) >> 3);

            if (_smask == null && _maskImage == null && _colorKeyMask == null && _colorSpace.Name == "DeviceRGBA")
            {
                imgData.Kind = ImageKind.Rgba32Bpp;
                byte[] imgArray = imgData.Data = GetImageBytes(CheckedLength((long)originalHeight * originalWidth * 4));

                if (_jpxPremultiplied)
                {
                    byte[] matteRgb = _preblendMatte;
                    UndoPreblend(imgArray, imgArray.Length, matteRgb != null ? matteRgb[0] : 0,
                        matteRgb != null ? matteRgb[1] : 0, matteRgb != null ? matteRgb[2] : 0);
                }
                return imgData;
            }

            bool noMask = _smask == null && _maskImage == null && _colorKeyMask == null;
            if (!forceRGBA && noMask)
            {
                // If it is a 1-bit-per-pixel grayscale (i.e. black-and-white) image without any complications, we
                // pass a same-sized copy rather than expanding by 32x to RGBA form. This saves *lots* of memory for
                // many scanned documents. Similarly, if it is a 24-bit-per pixel RGB image without any
                // complications, we avoid expanding by 1.333x to RGBA form.
                ImageKind kind = ImageKind.None;
                if (_colorSpace.Name == "DeviceGray" && bpc == 1)
                {
                    kind = ImageKind.Grayscale1Bpp;
                }
                else if (_colorSpace.Name == "DeviceRGB" && bpc == 8 && !_needsDecode)
                {
                    kind = ImageKind.Rgb24Bpp;
                }
                if (kind != ImageKind.None && drawWidth == originalWidth && drawHeight == originalHeight)
                {
                    byte[] data = GetImageBytes(CheckedLength((long)originalHeight * rowBytes));
                    imgData.Kind = kind;
                    imgData.Data = data;

                    if (_needsDecode)
                    {
                        // Invert the buffer (which must be grayscale if we reached here).
                        for (int i = 0; i < data.Length; i++) data[i] ^= 0xff;
                    }
                    return imgData;
                }
                if (_image is JpegStream && !_needsDecode)
                {
                    bool isHandled = false;
                    switch (_colorSpace.Name)
                    {
                        case "DeviceGray":
                        case "DeviceRGB":
                        case "DeviceCMYK":
                            isHandled = true;
                            break;
                    }
                    if (isHandled)
                    {
                        long imageLength = (long)originalHeight * rowBytes;
                        if (_colorSpace.Name == "DeviceGray") imageLength *= 3;
                        imgData.Kind = ImageKind.Rgb24Bpp;
                        imgData.Data = GetImageBytes(CheckedLength(imageLength), drawWidth, drawHeight, false, true);
                        return imgData;
                    }
                }
            }

            byte[] imgBytes = GetImageBytes(CheckedLength((long)originalHeight * rowBytes));
            // imgBytes can be incomplete (e.g. after CCITT fax encoding).
            int actualHeight = ToInt32((((double)imgBytes.Length / rowBytes) * drawHeight) / originalHeight);

            Comps comps = GetComponents(imgBytes);

            // If opacity data is present, use RGBA_32BPP form. Otherwise, use the more compact RGB_24BPP form if
            // allowable.
            int alpha01;
            bool maybeUndoPreblend;
            byte[] output;
            imgData.Kind = ImageKind.Rgba32Bpp;

            if (!forceRGBA && noMask)
            {
                imgData.Kind = ImageKind.Rgb24Bpp;
                output = new byte[CheckedLength((long)drawWidth * drawHeight * 3)];
                alpha01 = 0;
                maybeUndoPreblend = false;
            }
            else
            {
                output = new byte[CheckedLength((long)drawWidth * drawHeight * 4)];
                alpha01 = 1;
                maybeUndoPreblend = true;

                // Color key masking (opacity) must be performed before decoding.
                FillOpacity(output, drawWidth, drawHeight, actualHeight, comps);
            }

            if (_needsDecode) DecodeBuffer(comps);
            if (comps.B != null)
            {
                _colorSpace.FillRgb(output, originalWidth, originalHeight, drawWidth, drawHeight, actualHeight, bpc, comps.B, alpha01);
            }
            else
            {
                _colorSpace.FillRgb(output, originalWidth, originalHeight, drawWidth, drawHeight, actualHeight, bpc, comps.W, alpha01);
            }
            if (maybeUndoPreblend) UndoPreblend(output, drawWidth, actualHeight);

            imgData.Data = output;
            return imgData;
        }

        private static int CheckedLength(long length)
        {
            if (length > int.MaxValue) throw new FormatError("Image too large.");
            return (int)length;
        }

        // JS `0 | x`.
        private static int ToInt32(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return 0;
            if (v >= int.MaxValue) return int.MaxValue;
            if (v <= int.MinValue) return int.MinValue;
            return (int)v;
        }

        /// <summary>
        /// Fills <paramref name="buffer"/> with the decoded gray values of a one component image, scaled to
        /// [0, 255]. When the destination size differs from the image size, nearest neighbour sampling is used.
        /// </summary>
        /// <param name="destWidth">Destination width; 0 or less for the image width (no resampling).</param>
        /// <param name="destHeight">Destination height; 0 or less for the image height.</param>
        /// <param name="invertOutput">Whether to invert the output values (as in <c>x = 255 - x</c>).</param>
        /// <param name="maxRows">Maximum number of destination rows to write; negative for all.</param>
        /// <param name="offset">Where to start.</param>
        /// <param name="stride">Step size between consecutive elements.</param>
        public void FillGrayBuffer(byte[] buffer, int destWidth = 0, int destHeight = 0, bool invertOutput = false,
            int maxRows = -1, int offset = 0, int stride = 1)
        {
            int numComps = _numComps;
            if (numComps != 1) throw new FormatError("Reading gray scale from a color image: " + numComps);

            int srcWidth = _width;
            int srcHeight = _height;
            int bpc = _bpc;

            // rows start at byte boundary
            int rowBytes = (int)(((long)srcWidth * numComps * bpc + 7) >> 3);
            byte[] imgArray = GetImageBytes(CheckedLength((long)srcHeight * rowBytes));
            Comps comps = GetComponents(imgArray);

            int resolvedDestWidth = destWidth > 0 ? destWidth : srcWidth;
            int resolvedDestHeight = destHeight > 0 ? destHeight : srcHeight;
            bool needsResampling = resolvedDestWidth != srcWidth || resolvedDestHeight != srcHeight;
            int rows = maxRows < 0 ? resolvedDestHeight : Math.Min(resolvedDestHeight, maxRows);

            int outputWidth = srcWidth;
            double yRatio = 0;
            int[] xScaled = null;
            if (needsResampling)
            {
                outputWidth = resolvedDestWidth;
                yRatio = (double)srcHeight / resolvedDestHeight;
                double xRatio = (double)srcWidth / resolvedDestWidth;
                xScaled = new int[resolvedDestWidth];
                for (int i = 0; i < resolvedDestWidth; i++) xScaled[i] = (int)Math.Floor(i * xRatio);
            }

            int mask = invertOutput ? 0xff : 0;

            if (bpc == 1)
            {
                // inline decoding (= inversion) for 1 bpc images
                if (xScaled != null)
                {
                    long destIndex = offset;
                    for (int row = 0; row < rows; row++)
                    {
                        long py = (long)Math.Floor(row * yRatio) * srcWidth;
                        for (int col = 0; col < outputWidth; col++)
                        {
                            int c = Math.Max(0, comps.Get((int)(py + xScaled[col])));
                            buffer[destIndex] = (byte)((_needsDecode ? ((c - 1) & 255) : (-c & 255)) ^ mask);
                            destIndex += stride;
                        }
                    }
                }
                else
                {
                    long length = (long)outputWidth * rows;
                    for (long i = 0; i < length; ++i)
                    {
                        int c = Math.Max(0, comps.Get((int)i));
                        // invert and scale to {0, 255}, or just scale to {0, 255}
                        buffer[i * stride + offset] = (byte)((_needsDecode ? ((c - 1) & 255) : (-c & 255)) ^ mask);
                    }
                }
                return;
            }

            if (_needsDecode) DecodeBuffer(comps);
            // we aren't using a colorspace so we need to scale the value
            double scale = 255.0 / ((1 << bpc) - 1);
            if (xScaled != null)
            {
                long destIndex = offset;
                for (int row = 0; row < rows; row++)
                {
                    long py = (long)Math.Floor(row * yRatio) * srcWidth;
                    for (int col = 0; col < outputWidth; col++)
                    {
                        int c = Math.Max(0, comps.Get((int)(py + xScaled[col])));
                        buffer[destIndex] = JsMath.ToUint8Clamped(ToInt32(scale * c) ^ mask);
                        destIndex += stride;
                    }
                }
            }
            else
            {
                long length = (long)outputWidth * rows;
                for (long i = 0; i < length; ++i)
                {
                    int c = Math.Max(0, comps.Get((int)i));
                    buffer[i * stride + offset] = JsMath.ToUint8Clamped(ToInt32(scale * c) ^ mask);
                }
            }
        }

        /// <summary>
        /// Reads the decoded bytes of the image stream. <paramref name="drawWidth"/>, <paramref name="drawHeight"/>,
        /// <paramref name="forceRGBA"/> and <paramref name="forceRGB"/> only matter for JPEG images (see
        /// <see cref="JpegStream"/>); 0 means the image size.
        /// </summary>
        public byte[] GetImageBytes(int length, int drawWidth = 0, int drawHeight = 0, bool forceRGBA = false, bool forceRGB = false)
        {
            _image.Reset();
            var jpeg = _image as JpegStream;
            if (jpeg != null)
            {
                jpeg.DrawWidth = drawWidth > 0 ? drawWidth : _width;
                jpeg.DrawHeight = drawHeight > 0 ? drawHeight : _height;
                jpeg.ForceRGBA = forceRGBA;
                jpeg.ForceRGB = forceRGB;
            }
            if (_jpx != null)
            {
                return AdaptJpxData(_image.GetBytes(0));
            }
            // GetBytes returns a copy, so the caller may modify the result.
            return _image.GetBytes(length);
        }

        // Selects/pads the channels of the interleaved 8-bit JPX samples the way the decoder options of pdf.js HEAD
        // (numComponents 0 = RGBA, smaskInData) ask for.
        private byte[] AdaptJpxData(byte[] data)
        {
            int src = _jpx.SourceComponents;
            if (src < 1) return data;
            int outComps = _jpx.NumComponents == 0 ? 4 : _jpx.NumComponents;
            if (src == outComps) return data;
            int pixels = data.Length / src;
            var result = new byte[CheckedLength((long)pixels * outComps)];
            for (int p = 0, s = 0, d = 0; p < pixels; p++, s += src, d += outComps)
            {
                if (_jpx.NumComponents == 0)
                {
                    if (src < 3)
                    {
                        byte g = data[s];
                        result[d] = result[d + 1] = result[d + 2] = g;
                        result[d + 3] = src == 2 ? data[s + 1] : (byte)255;
                    }
                    else
                    {
                        result[d] = data[s];
                        result[d + 1] = data[s + 1];
                        result[d + 2] = data[s + 2];
                        result[d + 3] = src >= 4 ? data[s + 3] : (byte)255;
                    }
                }
                else
                {
                    for (int k = 0; k < outComps; k++) result[d + k] = data[s + (k < src ? k : 0)];
                }
            }
            return result;
        }

        /// <summary>
        /// Decodes the image reduced by 2^<paramref name="reducePower"/> to RGBA, without a full-size RGBA buffer
        /// (the non-canvas part of pdf.js <c>createImageData</c> for oversized images). Not available with a colour
        /// key mask.
        /// </summary>
        public ImageData CreateDownscaledImageData(int reducePower)
        {
            if (_colorKeyMask != null) throw new FormatError("Downscaling is not supported with a color key mask.");
            if (_colorSpace == null) throw new FormatError("Cannot create image data for an image mask.");
            int width = Math.Max(1, DrawWidth >> reducePower);
            int height = Math.Max(1, DrawHeight >> reducePower);
            var rgba = new byte[CheckedLength((long)width * height * 4)];
            FillDownscaledRgba(rgba, width, height);
            return new ImageData { Width = width, Height = height, Interpolate = _interpolate, Kind = ImageKind.Rgba32Bpp, Data = rgba };
        }

        // Adds an opaque row's RGB values to `sums` (four slots per full-size column).
        private static void SumOpaqueRow(double[] sums, byte[] rgbRow, int rowOffset, int[] rgbX)
        {
            for (int x = 0, k = 0; x < rgbX.Length; x++, k += 4)
            {
                int i = rowOffset + rgbX[x];
                sums[k] += rgbRow[i];
                sums[k + 1] += rgbRow[i + 1];
                sums[k + 2] += rgbRow[i + 2];
            }
        }

        // Adds opacity-weighted RGB and opacity to `sums` (four slots per column).
        private static void SumTransparentRow(double[] sums, byte[] rgbRow, int rowOffset, int[] rgbX, byte[] alpha,
            int alphaOffset, int[] alphaX)
        {
            for (int x = 0, k = 0; x < rgbX.Length; x++, k += 4)
            {
                int opacity = alpha[alphaOffset + alphaX[x]];
                if (opacity != 0)
                {
                    int i = rowOffset + rgbX[x];
                    sums[k] += rgbRow[i] * opacity;
                    sums[k + 1] += rgbRow[i + 1] * opacity;
                    sums[k + 2] += rgbRow[i + 2] * opacity;
                    sums[k + 3] += opacity;
                }
            }
        }

        // Like SumTransparentRow, but undoes /Matte preblending first.
        private static void SumPreblendedRow(double[] sums, byte[] rgbRow, int rowOffset, int[] rgbX, byte[] alpha,
            int alphaOffset, int[] alphaX, byte[] matte)
        {
            for (int x = 0, k = 0; x < rgbX.Length; x++, k += 4)
            {
                int opacity = alpha[alphaOffset + alphaX[x]];
                if (opacity != 0)
                {
                    int i = rowOffset + rgbX[x];
                    // Undo preblending and weight by opacity: ((color - matte) * 255 / opacity + matte) * opacity.
                    double hi = 255.0 * opacity;
                    sums[k] += JsMath.Clamp((rgbRow[i] - matte[0]) * 255.0 + matte[0] * opacity, 0, hi);
                    sums[k + 1] += JsMath.Clamp((rgbRow[i + 1] - matte[1]) * 255.0 + matte[1] * opacity, 0, hi);
                    sums[k + 2] += JsMath.Clamp((rgbRow[i + 2] - matte[2]) * 255.0 + matte[2] * opacity, 0, hi);
                    sums[k + 3] += opacity;
                }
            }
        }

        private void FillDownscaledColorMapImage(byte[] dest, Comps comps, int width, int height, int rows)
        {
            // No mask: drawWidth/drawHeight equal the source dimensions.
            int srcWidth = _width, srcHeight = _height;
            byte[] colorMap = _colorSpace.GetColorMap(_bpc);

            var xBounds = new int[width + 1];
            for (int x = 0; x <= width; x++) xBounds[x] = (int)Math.Floor((double)x * srcWidth / width);
            int destIndex = 0;
            for (int row = 0; row < rows; row++)
            {
                int y0 = (int)Math.Floor((double)row * srcHeight / height);
                int y1 = (int)Math.Floor((double)(row + 1) * srcHeight / height);
                for (int col = 0; col < width; col++, destIndex += 4)
                {
                    int x0 = xBounds[col], x1 = xBounds[col + 1];
                    double r = 0, g = 0, b = 0;
                    for (int y = y0; y < y1; y++)
                    {
                        int offset = y * srcWidth;
                        for (int x = offset + x0, end = offset + x1; x < end; x++)
                        {
                            int c = comps.Get(x);
                            int i = c * 3;
                            if (c >= 0 && i + 2 < colorMap.Length)
                            {
                                r += colorMap[i];
                                g += colorMap[i + 1];
                                b += colorMap[i + 2];
                            }
                            else
                            {
                                r = g = b = double.NaN; // undefined sample or colour: NaN in JavaScript.
                            }
                        }
                    }
                    double area = (double)(y1 - y0) * (x1 - x0);
                    dest[destIndex] = JsMath.ToUint8Clamped(r / area);
                    dest[destIndex + 1] = JsMath.ToUint8Clamped(g / area);
                    dest[destIndex + 2] = JsMath.ToUint8Clamped(b / area);
                    dest[destIndex + 3] = 255;
                }
            }
        }

        /// <summary>
        /// Downscales the <see cref="DrawWidth"/> x <see cref="DrawHeight"/> image to
        /// <paramref name="width"/> x <paramref name="height"/> RGBA pixels without a full-size RGBA buffer. Averages
        /// blocks with boundaries rounded down, weighting colours by opacity after undoing /Matte preblending.
        /// </summary>
        public void FillDownscaledRgba(byte[] dest, int width, int height)
        {
            int srcWidth = _width, srcHeight = _height, numComps = _numComps, bpc = _bpc;
            ColorSpace colorSpace = _colorSpace;
            int fullWidth = DrawWidth;
            int fullHeight = DrawHeight;

            // Rows are byte-aligned.
            int rowBytes = (int)(((long)srcWidth * numComps * bpc + 7) >> 3);
            byte[] imgArray = GetImageBytes(CheckedLength((long)srcHeight * rowBytes));
            // Limit output rows if the decoded data is incomplete.
            int rows = Math.Min(height, ToInt32((((double)imgArray.Length / rowBytes) * height) / srcHeight));
            Comps comps = GetComponents(imgArray);
            if (_needsDecode) DecodeBuffer(comps);

            if (_smask == null && _maskImage == null && numComps == 1 && bpc <= 8)
            {
                // Direct color lookup avoids RGB chunks and column sums (see issue17190_1.pdf).
                FillDownscaledColorMapImage(dest, comps, width, height, rows);
                return;
            }

            PdfImage alphaImage = _smask ?? _maskImage;
            byte[] alpha = null;
            int alphaWidth = 0, alphaHeight = 0;
            if (alphaImage != null)
            {
                alphaWidth = alphaImage._width;
                alphaHeight = alphaImage._height;
                alpha = new byte[CheckedLength((long)alphaWidth * alphaHeight)];
                alphaImage.FillGrayBuffer(alpha, 0, 0, _smask == null);
            }
            double[] matte = _smask != null ? _smask._matte : null;
            byte[] matteRgb = matte != null ? colorSpace.GetRgb(matte, 0) : null;

            // Map full-size columns to RGB byte offsets and alpha columns.
            var rgbX = new int[fullWidth];
            var alphaX = new int[alpha != null ? fullWidth : 0];
            for (int x = 0; x < fullWidth; x++) rgbX[x] = (int)Math.Floor((double)x * srcWidth / fullWidth) * 3;
            for (int x = 0; x < alphaX.Length; x++) alphaX[x] = (int)Math.Floor((double)x * alphaWidth / fullWidth);
            // Round source block boundaries down.
            var xBounds = new int[width + 1];
            for (int i = 0; i <= width; i++) xBounds[i] = (int)Math.Floor((double)i * fullWidth / width);

            int rowComps = srcWidth * numComps;
            // Batch rows to avoid rebuilding color maps for each row.
            int chunkRows = Math.Min(srcHeight, (int)Math.Ceiling((double)(1 << 20) / srcWidth));
            var rgbChunk = new byte[chunkRows * srcWidth * 3];
            int chunkStart = 0, chunkEnd = 0;
            // Per-column RGB/alpha sums for the current destination row.
            var sums = new double[fullWidth * 4];
            int destIndex = 0;

            for (int row = 0; row < rows; row++)
            {
                int y0 = (int)Math.Floor((double)row * fullHeight / height);
                int y1 = (int)Math.Floor((double)(row + 1) * fullHeight / height);
                Array.Clear(sums, 0, sums.Length);

                for (int y = y0; y < y1; y++)
                {
                    int srcY = (int)Math.Floor((double)y * srcHeight / fullHeight);
                    if (srcY >= chunkEnd)
                    {
                        chunkStart = srcY;
                        chunkEnd = Math.Min(srcY + chunkRows, srcHeight);
                        int n = chunkEnd - chunkStart;
                        int start = chunkStart * rowComps;
                        int count = Math.Min(chunkEnd * rowComps, comps.Length) - start;
                        if (count < 0) count = 0;
                        if (comps.B != null)
                        {
                            var part = new byte[count];
                            Buffer.BlockCopy(comps.B, start, part, 0, count);
                            colorSpace.FillRgb(rgbChunk, srcWidth, n, srcWidth, n, n, bpc, part, 0);
                        }
                        else
                        {
                            var part = new ushort[count];
                            Array.Copy(comps.W, start, part, 0, count);
                            colorSpace.FillRgb(rgbChunk, srcWidth, n, srcWidth, n, n, bpc, part, 0);
                        }
                    }
                    int rowOffset = (srcY - chunkStart) * srcWidth * 3;
                    if (alpha == null)
                    {
                        SumOpaqueRow(sums, rgbChunk, rowOffset, rgbX);
                        continue;
                    }
                    int alphaOffset = (int)Math.Floor((double)y * alphaHeight / fullHeight) * alphaWidth;
                    if (matteRgb != null)
                    {
                        SumPreblendedRow(sums, rgbChunk, rowOffset, rgbX, alpha, alphaOffset, alphaX, matteRgb);
                    }
                    else
                    {
                        SumTransparentRow(sums, rgbChunk, rowOffset, rgbX, alpha, alphaOffset, alphaX);
                    }
                }

                for (int i = 0; i < width; i++, destIndex += 4)
                {
                    int xStart = xBounds[i], xEnd = xBounds[i + 1];
                    double r = 0, g = 0, b = 0, a = 0;
                    for (int k = xStart * 4, kEnd = xEnd * 4; k < kEnd; k += 4)
                    {
                        r += sums[k];
                        g += sums[k + 1];
                        b += sums[k + 2];
                        a += sums[k + 3];
                    }
                    double area = (double)(y1 - y0) * (xEnd - xStart);
                    if (alpha == null)
                    {
                        // Opaque pixels have equal weights.
                        dest[destIndex] = JsMath.ToUint8Clamped(r / area);
                        dest[destIndex + 1] = JsMath.ToUint8Clamped(g / area);
                        dest[destIndex + 2] = JsMath.ToUint8Clamped(b / area);
                        dest[destIndex + 3] = 255;
                    }
                    else if (a > 0)
                    {
                        dest[destIndex] = JsMath.ToUint8Clamped(r / a);
                        dest[destIndex + 1] = JsMath.ToUint8Clamped(g / a);
                        dest[destIndex + 2] = JsMath.ToUint8Clamped(b / a);
                        dest[destIndex + 3] = JsMath.ToUint8Clamped(a / area);
                    }
                }
            }
        }
    }
}
