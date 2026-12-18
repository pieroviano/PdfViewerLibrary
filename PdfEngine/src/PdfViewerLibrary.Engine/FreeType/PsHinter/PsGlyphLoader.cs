// Ported from FreeType 2.4.3 src/base/ftgloader.c (FT_GlyphLoader: Rewind, CheckPoints, Prepare, Add), the
// t1_builder_* functions of src/psaux/psobjs.c and the cff_builder_* functions of src/cff/cffgload.c
// (commit a5a32c15c594d57b9a512e3b50721caedb5697bc).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// The glyph loader keeps a `base` outline (what was finished so far) followed by a `current` outline (the glyph being
// decoded). The hinter works on the current part only: its contour end indices are relative to the current part until
// Add() moves them into the base. Sub-glyph storage (the no_recurse composite path) is left out.
using System;

namespace PdfViewerLibrary.Engine.FreeType.PsHinter
{
    internal sealed class PsGlyphLoader
    {
        public FtVector[] Points = new FtVector[16];
        public byte[] Tags = new byte[16];
        public short[] Contours = new short[4];

        public int BasePoints;
        public int BaseContours;
        public int CurPoints;
        public int CurContours;

        /// <summary>FT_GlyphLoader_Rewind.</summary>
        public void Rewind()
        {
            BasePoints = 0;
            BaseContours = 0;
            CurPoints = 0;
            CurContours = 0;
        }

        private int _maxPoints;
        private int _maxContours;

        /// <summary>FT_GlyphLoader_CheckPoints: room for extra points and contours after the current ones.</summary>
        public int CheckPoints(int nPoints, int nContours)
        {
            int newMax = BasePoints + CurPoints + nPoints;
            if (newMax > _maxPoints)
            {
                newMax = (newMax + 7) & ~7;
                if (newMax > 32767) return FtErr.Array_Too_Large;
                if (newMax > Points.Length)
                {
                    Array.Resize(ref Points, newMax);
                    Array.Resize(ref Tags, newMax);
                }
                _maxPoints = newMax;
            }

            newMax = BaseContours + CurContours + nContours;
            if (newMax > _maxContours)
            {
                newMax = (newMax + 3) & ~3;
                if (newMax > 32767) return FtErr.Array_Too_Large;
                if (newMax > Contours.Length) Array.Resize(ref Contours, newMax);
                _maxContours = newMax;
            }
            return FtErr.Ok;
        }

        /// <summary>FT_GlyphLoader_Prepare: forgets the current outline.</summary>
        public void Prepare()
        {
            CurPoints = 0;
            CurContours = 0;
        }

        /// <summary>FT_GlyphLoader_Add: moves the current outline into the base.</summary>
        public void Add()
        {
            unchecked
            {
                for (int n = 0; n < CurContours; n++)
                    Contours[BaseContours + n] = (short)(Contours[BaseContours + n] + BasePoints);

                BasePoints = (short)(BasePoints + CurPoints);
                BaseContours = (short)(BaseContours + CurContours);
                CurPoints = 0;
                CurContours = 0;
            }
        }

        /// <summary>The current outline as a hinter view.</summary>
        public PsOutlineView CurrentView()
        {
            return new PsOutlineView
            {
                Points = Points,
                Tags = Tags,
                Contours = Contours,
                PointOffset = BasePoints,
                ContourOffset = BaseContours,
                NPoints = CurPoints,
                NContours = CurContours,
            };
        }

        /// <summary>The base outline (the finished glyph) copied to an FtOutline of exact size.</summary>
        public FtOutline BaseOutline()
        {
            var o = new FtOutline();
            o.NPoints = BasePoints;
            o.NContours = BaseContours;
            o.Points = new FtVector[BasePoints];
            o.Tags = new byte[BasePoints];
            o.Contours = new short[BaseContours];
            Array.Copy(Points, o.Points, BasePoints);
            Array.Copy(Tags, o.Tags, BasePoints);
            Array.Copy(Contours, o.Contours, BaseContours);
            return o;
        }

        // ---- builder (t1_builder_* and cff_builder_* share these bodies) ----

        /// <summary>Appends a point to the current outline with FIXED_TO_INT rounding of the 16.16 input (T1).</summary>
        public void AddPointFixed(int x, int y, bool on)
        {
            int i = BasePoints + CurPoints;
            Points[i].X = FtCalc.FT_RoundFix(x) >> 16;
            Points[i].Y = FtCalc.FT_RoundFix(y) >> 16;
            Tags[i] = (byte)(on ? FtConst.CurveTagOn : FtConst.CurveTagCubic);
            CurPoints++;
        }

        /// <summary>Appends a point whose coordinates are 16.16 values truncated by >> 16 (CFF).</summary>
        public void AddPointTrunc(int x, int y, bool on)
        {
            int i = BasePoints + CurPoints;
            Points[i].X = x >> 16;
            Points[i].Y = y >> 16;
            Tags[i] = (byte)(on ? FtConst.CurveTagOn : FtConst.CurveTagCubic);
            CurPoints++;
        }

        /// <summary>t1_builder_add_contour / cff_builder_add_contour.</summary>
        public int AddContour()
        {
            int error = CheckPoints(0, 1);
            if (error == 0)
            {
                if (CurContours > 0) Contours[BaseContours + CurContours - 1] = (short)(CurPoints - 1);
                CurContours++;
            }
            return error;
        }

        /// <summary>t1_builder_close_contour.</summary>
        public void T1CloseContour()
        {
            unchecked
            {
                int first = CurContours <= 1 ? 0 : Contours[BaseContours + CurContours - 2] + 1;

                if (CurPoints > 1)
                {
                    int p1 = BasePoints + first;
                    int p2 = BasePoints + CurPoints - 1;
                    if (Points[p1].X == Points[p2].X && Points[p1].Y == Points[p2].Y)
                        if (Tags[p2] == FtConst.CurveTagOn) CurPoints--;
                }

                if (CurContours > 0)
                {
                    if (first == CurPoints - 1)
                    {
                        CurContours--;
                        CurPoints--;
                    }
                    else
                    {
                        Contours[BaseContours + CurContours - 1] = (short)(CurPoints - 1);
                    }
                }
            }
        }
    }
}
