// Allocation and recursion limits that keep malformed input from exhausting memory or the stack (hardening phase).
// Values follow PDFium where it defines one (cited per field); the parsers report a violation as a FormatError.
using System;
using System.Globalization;

namespace PdfViewerLibrary.Engine.Core
{
    /// <summary>
    /// Process-wide limits of the parsing layers. The class is internal: the tests and the fuzz tool change the fields
    /// (through InternalsVisibleTo); an application cannot yet. The defaults are far above anything a real document needs.
    /// </summary>
    internal static class PdfLimits
    {
        /// <summary>
        /// Largest decoded stream, in bytes (any filter chain). PDFium: <c>kMaxTotalOutSize</c> of the Flate module is 1 GiB;
        /// the default here is half of it so a doubling buffer stays below the .NET array limit.
        /// </summary>
        public static int MaxDecodedStreamSize = 512 * 1024 * 1024;

        /// <summary>Largest width or height of a raster image. PDFium: <c>kMaxImageDimension</c> = 0x01FFFF in CPDF_DIB.</summary>
        public static int MaxImageDimension = 0x01FFFF;

        /// <summary>Largest JBIG2 bitmap side. PDFium: <c>kJBig2MaxImageSize</c> = 65535.</summary>
        public static int MaxJbig2ImageSize = 65535;

        /// <summary>Deepest nesting of arrays and dictionaries in the object parser. PDFium: <c>kParserMaxRecursionDepth</c> = 64.</summary>
        public static int MaxNesting = 64;

        /// <summary>Deepest nesting of the /Fields tree of an AcroForm that is followed (pdf.js has no limit; it only skips visited references).</summary>
        public static int MaxFieldTreeDepth = 128;

        /// <summary>
        /// Largest number of code mappings of the ranges of one CMap: pdf.js MAX_MAP_RANGE (2^24 - 1). A filled map costs about
        /// 1 GiB in .NET, so a memory constrained host may lower it.
        /// </summary>
        public static long MaxCMapEntries = (1 << 24) - 1;

        /// <summary>Largest number of entries a single table of a font program (glyphs, CIDs, widths ranges) may have.</summary>
        public static int MaxFontTableEntries = 1 << 20;

        /// <summary>
        /// Largest CID a /W or /W2 range of a CID font may set (CIDs are 16-bit; see FontLoader.ExtractWidths). Without it
        /// a range such as <c>[0 2147483647 500]</c> would make the loader create two billion entries.
        /// </summary>
        public static int MaxWidthsRange = 0xFFFF;

        /// <summary>
        /// Returns <c>count * itemSize</c> when it is a valid allocation size (non-negative and not above
        /// <see cref="MaxDecodedStreamSize"/>); throws a <see cref="FormatError"/> otherwise.
        /// </summary>
        public static int CheckedSize(long count, long itemSize, string what)
        {
            if (count < 0 || itemSize < 0) throw new FormatError("Invalid size of " + what + ".");
            long total;
            try
            {
                total = checked(count * itemSize);
            }
            catch (OverflowException)
            {
                throw new FormatError("The size of " + what + " is too large.");
            }
            if (total > MaxDecodedStreamSize)
            {
                throw new FormatError("The size of " + what + " (" + total.ToString(CultureInfo.InvariantCulture) + " bytes) exceeds the limit.");
            }
            return (int)total;
        }

        /// <summary>
        /// Checks the dimensions of a raster: each side up to <see cref="MaxImageDimension"/> (PDFium; pdf.js has no limit) and
        /// the decoded bytes (<c>ceil(width * components * bitsPerComponent / 8) * height</c>) up to <see cref="MaxDecodedStreamSize"/>.
        /// Returns the byte count.
        /// </summary>
        public static long CheckedRaster(long width, long height, long components, long bitsPerComponent, string what)
        {
            CheckedPixels(width, height, what);
            if (components < 1 || bitsPerComponent < 1) throw new FormatError("Invalid format of " + what + ".");
            // The sides are at most 0x1FFFF and the factors below 2^16 in practice; saturate instead of overflowing.
            long rowBits = width * Math.Min(components, 1 << 16) * Math.Min(bitsPerComponent, 64);
            return CheckedSize((rowBits + 7) >> 3, height, what);
        }

        /// <summary>Checks the sides of a raster before it is allocated; returns the pixel count.</summary>
        public static long CheckedPixels(long width, long height, string what)
        {
            if (width < 0 || height < 0 || width > MaxImageDimension || height > MaxImageDimension)
            {
                throw new FormatError("Invalid dimensions of " + what + ": " + width.ToString(CultureInfo.InvariantCulture) + "x"
                    + height.ToString(CultureInfo.InvariantCulture) + ".");
            }
            return width * height;
        }
    }
}
