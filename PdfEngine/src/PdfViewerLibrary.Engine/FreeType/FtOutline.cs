// Ported from FreeType 2.4.3 include/freetype/ftimage.h (FT_Outline, FT_Outline_Funcs) and the allocation part of
// src/base/ftoutln.c (FT_Outline_New / FT_Outline_Check / FT_Outline_Copy) (commit a5a32c15c594d57b9a512e3b50721caedb5697bc).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
using System;

namespace PdfViewerLibrary.Engine.FreeType
{
    /// <summary>
    /// FT_Outline. Points are 26.6 (or font units when unscaled). <see cref="Tags"/> holds FT_CURVE_TAG_* bits
    /// (see <see cref="FtConst"/>); <see cref="Contours"/> holds the index of each contour's last point (FT_Short).
    /// The arrays may be longer than <see cref="NPoints"/> / <see cref="NContours"/>; only the counts are authoritative.
    /// </summary>
    public sealed class FtOutline
    {
        public int NContours;
        public int NPoints;
        public FtVector[] Points;
        public byte[] Tags;
        public short[] Contours;
        public int Flags;

        public FtOutline()
        {
            Points = new FtVector[0];
            Tags = new byte[0];
            Contours = new short[0];
        }

        /// <summary>FT_Outline_New: allocates the arrays; returns FtErr.Ok.</summary>
        public static int FT_Outline_New(int numPoints, int numContours, out FtOutline outline)
        {
            outline = null;
            if (numPoints < 0 || numContours < 0 || numPoints > ushort.MaxValue || numContours > short.MaxValue)
                return FtErr.Invalid_Argument;
            outline = new FtOutline
            {
                Points = new FtVector[numPoints],
                Tags = new byte[numPoints],
                Contours = new short[numContours],
                NPoints = numPoints,
                NContours = numContours,
                Flags = FtConst.OutlineOwner,
            };
            return FtErr.Ok;
        }

        /// <summary>FT_Outline_Check.</summary>
        public static int FT_Outline_Check(FtOutline outline)
        {
            if (outline != null)
            {
                int nPoints = outline.NPoints, nContours = outline.NContours;
                if (nPoints == 0 && nContours == 0) return 0;
                if (nPoints > 0 && nContours > 0)
                {
                    int end0 = -1, end = -1;
                    bool ok = true;
                    for (int n = 0; n < nContours; n++)
                    {
                        end = outline.Contours[n];
                        if (end <= end0 || end >= nPoints) { ok = false; break; }
                        end0 = end;
                    }
                    if (ok && end == nPoints - 1) return 0;
                }
            }
            return FtErr.Invalid_Argument;
        }

        /// <summary>FT_Outline_Copy: copies into an outline with the same counts; keeps the target's OWNER flag.</summary>
        public static int FT_Outline_Copy(FtOutline source, FtOutline target)
        {
            if (source == null || target == null || source.NPoints != target.NPoints || source.NContours != target.NContours)
                return FtErr.Invalid_Argument;
            if (ReferenceEquals(source, target)) return FtErr.Ok;

            Array.Copy(source.Points, target.Points, source.NPoints);
            Array.Copy(source.Tags, target.Tags, source.NPoints);
            Array.Copy(source.Contours, target.Contours, source.NContours);

            int isOwner = target.Flags & FtConst.OutlineOwner;
            target.Flags = (source.Flags & ~FtConst.OutlineOwner) | isOwner;
            return FtErr.Ok;
        }

        /// <summary>A copy with exact-size arrays (not an FT function).</summary>
        public FtOutline Clone()
        {
            var c = new FtOutline { NPoints = NPoints, NContours = NContours, Flags = Flags };
            c.Points = new FtVector[NPoints];
            c.Tags = new byte[NPoints];
            c.Contours = new short[NContours];
            Array.Copy(Points, c.Points, NPoints);
            Array.Copy(Tags, c.Tags, NPoints);
            Array.Copy(Contours, c.Contours, NContours);
            return c;
        }
    }

    /// <summary>
    /// FT_Outline_Funcs: the callbacks of <see cref="FtOutlineOps.FT_Outline_Decompose"/>. Each returns 0 to continue
    /// or a non-zero error code to stop. <see cref="Shift"/> and <see cref="Delta"/> map a point p to
    /// <c>(p &lt;&lt; Shift) - Delta</c> before it is passed on. User data lives in the implementing object.
    /// </summary>
    public interface IFtOutlineFuncs
    {
        int MoveTo(ref FtVector to);
        int LineTo(ref FtVector to);
        int ConicTo(ref FtVector control, ref FtVector to);
        int CubicTo(ref FtVector control1, ref FtVector control2, ref FtVector to);
        int Shift { get; }
        int Delta { get; }
    }
}
