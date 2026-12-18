// Tests for the FreeType 2.4.3 ftoutln.c / ftbbox.c port against the reference output of the real C code.
using System;
using System.Text;
using PdfViewerLibrary.Engine.FreeType;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.FreeType
{
    public class FtOutlineTests
    {
        internal static FtOutline Build(OutlineCase c)
        {
            FtOutline o;
            Assert.Equal(FtErr.Ok, FtOutline.FT_Outline_New(c.Points.Length / 2, c.Contours.Length, out o));
            for (int i = 0; i < c.Points.Length / 2; i++)
            {
                o.Points[i] = new FtVector(c.Points[2 * i], c.Points[2 * i + 1]);
                o.Tags[i] = (byte)c.Tags[i];
            }
            for (int i = 0; i < c.Contours.Length; i++) o.Contours[i] = (short)c.Contours[i];
            return o;
        }

        private sealed class Recorder : IFtOutlineFuncs
        {
            private readonly StringBuilder _sb = new StringBuilder();
            public int Shift { get; set; }
            public int Delta { get; set; }
            public string Text { get { return _sb.ToString(); } }
            public int FailAfter = -1;
            public int Calls;

            private int Next() { return FailAfter >= 0 && Calls++ >= FailAfter ? 77 : 0; }
            public int MoveTo(ref FtVector to) { _sb.Append("M" + to.X + "," + to.Y + " "); return Next(); }
            public int LineTo(ref FtVector to) { _sb.Append("L" + to.X + "," + to.Y + " "); return Next(); }
            public int ConicTo(ref FtVector c, ref FtVector to) { _sb.Append("Q" + c.X + "," + c.Y + "," + to.X + "," + to.Y + " "); return Next(); }
            public int CubicTo(ref FtVector c1, ref FtVector c2, ref FtVector to)
            {
                _sb.Append("C" + c1.X + "," + c1.Y + "," + c2.X + "," + c2.Y + "," + to.X + "," + to.Y + " ");
                return Next();
            }
        }

        private static int[] Flat(FtOutline o)
        {
            var r = new int[o.NPoints * 2];
            for (int i = 0; i < o.NPoints; i++) { r[2 * i] = o.Points[i].X; r[2 * i + 1] = o.Points[i].Y; }
            return r;
        }

        [Fact]
        public void EveryReferenceOutlineMatchesCBoxBBoxAndOrientation()
        {
            Assert.True(FtReference.Outlines.Length >= 15);
            foreach (OutlineCase c in FtReference.Outlines)
            {
                FtOutline o = Build(c);
                FtBBox cb;
                FtOutlineOps.FT_Outline_Get_CBox(o, out cb);
                Assert.True(c.CBox[0] == cb.XMin && c.CBox[1] == cb.YMin && c.CBox[2] == cb.XMax && c.CBox[3] == cb.YMax, c.Name + " cbox " + cb);
                FtBBox bb;
                int err = FtOutlineOps.FT_Outline_Get_BBox(o, out bb);
                Assert.True(c.BBoxErr == err, c.Name + " bbox error " + err);
                Assert.True(c.BBox[0] == bb.XMin && c.BBox[1] == bb.YMin && c.BBox[2] == bb.XMax && c.BBox[3] == bb.YMax, c.Name + " bbox " + bb);
                Assert.True(c.Orientation == (int)FtOutlineOps.FT_Outline_Get_Orientation(o), c.Name + " orientation");
            }
        }

        [Fact]
        public void DecomposeEmitsTheReferenceSequenceWithAndWithoutShiftAndDelta()
        {
            foreach (OutlineCase c in FtReference.Outlines)
            {
                FtOutline o = Build(c);
                var r = new Recorder();
                int err = FtOutlineOps.FT_Outline_Decompose(o, r);
                Assert.True(c.DecomposeErr == err, c.Name + " error " + err);
                Assert.True(c.Decompose == r.Text, c.Name + ": " + r.Text + " vs " + c.Decompose);

                var s = new Recorder { Shift = 2, Delta = 5 };
                err = FtOutlineOps.FT_Outline_Decompose(o, s);
                Assert.True(c.DecomposeShiftErr == err, c.Name + " shift error");
                Assert.True(c.DecomposeShift == s.Text, c.Name + " shifted: " + s.Text);
            }
        }

        [Fact]
        public void DecomposeStopsAtACallbackError()
        {
            OutlineCase c = Find("SquareCw");
            var r = new Recorder { FailAfter = 2 };
            Assert.Equal(77, FtOutlineOps.FT_Outline_Decompose(Build(c), r));
            Assert.Equal("M0,0 L0,640 L640,640 ", r.Text);
        }

        [Fact]
        public void DecomposeRejectsNullArguments()
        {
            Assert.Equal(FtErr.Invalid_Argument, FtOutlineOps.FT_Outline_Decompose(null, new Recorder()));
            Assert.Equal(FtErr.Invalid_Argument, FtOutlineOps.FT_Outline_Decompose(Build(Find("SquareCw")), null));
        }

        [Fact]
        public void DecomposeOfAllConicContourStartsAtTheMidpoint()
        {
            var r = new Recorder();
            Assert.Equal(0, FtOutlineOps.FT_Outline_Decompose(Build(Find("AllConic")), r));
            Assert.Equal("M0,320 Q0,0,320,0 Q640,0,640,320 Q640,640,320,640 Q0,640,0,320 ", r.Text);
        }

        [Fact]
        public void DecomposeOfACubicClosesWithTheContourStart()
        {
            var r = new Recorder();
            Assert.Equal(0, FtOutlineOps.FT_Outline_Decompose(Build(Find("CubicS")), r));
            Assert.Equal("M0,0 C0,800,640,-800,640,0 L0,0 ", r.Text);
        }

        [Fact]
        public void InvalidCubicTagsGiveInvalidOutline()
        {
            FtBBox bb;
            Assert.Equal(FtErr.Invalid_Outline, FtOutlineOps.FT_Outline_Decompose(Build(Find("InvalidCubicFirst")), new Recorder()));
            Assert.Equal(FtErr.Invalid_Outline, FtOutlineOps.FT_Outline_Decompose(Build(Find("InvalidCubicPair")), new Recorder()));
            Assert.Equal(FtErr.Invalid_Outline, FtOutlineOps.FT_Outline_Get_BBox(Build(Find("InvalidCubicPair")), out bb));
        }

        [Fact]
        public void BBoxFindsTheExtremaOfConicAndCubicArcs()
        {
            FtBBox bb;
            // Conic from (0,0) via (320,640) to (640,0): the peak is at y = 320 (t = 1/2).
            Assert.Equal(0, FtOutlineOps.FT_Outline_Get_BBox(Build(Find("ConicArch")), out bb));
            Assert.Equal(new[] { 0, 0, 640, 320 }, new[] { bb.XMin, bb.YMin, bb.XMax, bb.YMax });
            FtBBox cb;
            FtOutlineOps.FT_Outline_Get_CBox(Build(Find("ConicArch")), out cb);
            Assert.Equal(640, cb.YMax); // the control box keeps the control point

            // The cubic S curve leaves its on-curve box on both sides.
            Assert.Equal(0, FtOutlineOps.FT_Outline_Get_BBox(Build(Find("CubicS")), out bb));
            Assert.True(bb.YMax > 0 && bb.YMax < 800 && bb.YMin < 0 && bb.YMin > -800, bb.ToString());
            // Hand check: y(t) = 2400 t (1-t) (1-2t), extremum at t = 1/2 -+ sqrt(3)/6, |y| = 2400 * sqrt(3)/18 = 230.9.
            Assert.InRange(bb.YMax, 230, 232);
            Assert.InRange(bb.YMin, -232, -230);
        }

        [Fact]
        public void EmptyOutlineHasAZeroBox()
        {
            FtOutline o;
            FtOutline.FT_Outline_New(0, 0, out o);
            FtBBox bb;
            Assert.Equal(0, FtOutlineOps.FT_Outline_Get_BBox(o, out bb));
            Assert.Equal(new[] { 0, 0, 0, 0 }, new[] { bb.XMin, bb.YMin, bb.XMax, bb.YMax });
            FtOutlineOps.FT_Outline_Get_CBox(o, out bb);
            Assert.Equal(new[] { 0, 0, 0, 0 }, new[] { bb.XMin, bb.YMin, bb.XMax, bb.YMax });
            Assert.Equal(FtOrientation.TrueType, FtOutlineOps.FT_Outline_Get_Orientation(o));
            Assert.Equal(FtErr.Invalid_Outline, FtOutlineOps.FT_Outline_Get_BBox(null, out bb));
        }

        [Fact]
        public void OrientationOfSquaresAndRings()
        {
            Assert.Equal(FtOrientation.TrueType, FtOutlineOps.FT_Outline_Get_Orientation(Build(Find("SquareCw"))));
            Assert.Equal(FtOrientation.PostScript, FtOutlineOps.FT_Outline_Get_Orientation(Build(Find("SquareCcw"))));
            Assert.Equal(FtOrientation.TrueType, FtOutlineOps.FT_Outline_Get_Orientation(Build(Find("Ring"))));
            Assert.Equal(FtOrientation.PostScript, FtOutlineOps.FT_Outline_Get_Orientation(Build(Find("RingPs"))));
        }

        [Fact]
        public void EmboldenMatchesTheReferenceForEveryStrength()
        {
            int checkedRows = 0;
            foreach (OutlineCase c in FtReference.Outlines)
            {
                foreach (int[] r in c.Embolden)
                {
                    FtOutline o = Build(c);
                    int err = FtOutlineOps.FT_Outline_Embolden(o, r[0]);
                    Assert.True(r[1] == err, c.Name + " strength " + r[0] + " error " + err);
                    for (int i = 0; i < o.NPoints; i++)
                        Assert.True(r[2 + 2 * i] == o.Points[i].X && r[3 + 2 * i] == o.Points[i].Y,
                            c.Name + " strength " + r[0] + " point " + i + ": " + o.Points[i]);
                    checkedRows++;
                }
            }
            Assert.True(checkedRows > 100);
        }

        [Fact]
        public void EmboldenGrowsASquareAndIgnoresZeroStrength()
        {
            FtOutline o = Build(Find("SquareCw"));
            Assert.Equal(0, FtOutlineOps.FT_Outline_Embolden(o, 0));
            Assert.Equal(new[] { 0, 0, 0, 640, 640, 640, 640, 0 }, Flat(o));
            Assert.Equal(0, FtOutlineOps.FT_Outline_Embolden(o, 64));
            FtBBox cb;
            FtOutlineOps.FT_Outline_Get_CBox(o, out cb);
            // Strength 64 widens by 64 in each direction: the box gets 64 larger in width and height (shifted by +32).
            Assert.InRange(cb.XMax - cb.XMin, 640 + 63, 640 + 65);
            Assert.InRange(cb.YMax - cb.YMin, 640 + 63, 640 + 65);
            Assert.Equal(FtErr.Invalid_Argument, FtOutlineOps.FT_Outline_Embolden(null, 64));
        }

        [Fact]
        public void TranslateTransformReverseMatchTheReference()
        {
            foreach (OutlineCase c in FtReference.Outlines)
            {
                FtOutline o = Build(c);
                FtOutlineOps.FT_Outline_Translate(o, 100, -33);
                Assert.True(Same(c.Translated, Flat(o)), c.Name + " translate");

                o = Build(c);
                var m = new FtMatrix(0x10000 + 0x2000, 0x4000, -0x3000, 0x18000);
                FtOutlineOps.FT_Outline_Transform(o, ref m);
                Assert.True(Same(c.Transformed, Flat(o)), c.Name + " transform");

                o = Build(c);
                FtOutlineOps.FT_Outline_Reverse(o);
                Assert.True(Same(c.Reversed, Flat(o)), c.Name + " reverse");
                for (int i = 0; i < o.NPoints; i++) Assert.True(c.ReversedTags[i] == o.Tags[i], c.Name + " reversed tag " + i);
                Assert.Equal(c.ReversedFlags & ~FtConst.OutlineOwner, o.Flags & ~FtConst.OutlineOwner);
                Assert.Equal(FtConst.OutlineReverseFill, o.Flags & FtConst.OutlineReverseFill);
            }
        }

        [Fact]
        public void ReversingTwiceRestoresTheOutlineAndTheFlags()
        {
            FtOutline o = Build(Find("MixedGlyph"));
            int[] before = Flat(o);
            FtOutlineOps.FT_Outline_Reverse(o);
            FtOutlineOps.FT_Outline_Reverse(o);
            Assert.Equal(before, Flat(o));
            Assert.Equal(0, o.Flags & FtConst.OutlineReverseFill);
        }

        [Fact]
        public void NewCopyAndCheck()
        {
            FtOutline a = Build(Find("Ring"));
            FtOutline b;
            FtOutline.FT_Outline_New(8, 2, out b);
            Assert.Equal(FtErr.Ok, FtOutline.FT_Outline_Check(a));
            a.Flags |= FtConst.OutlineEvenOddFill;
            Assert.Equal(FtErr.Ok, FtOutline.FT_Outline_Copy(a, b));
            Assert.Equal(Flat(a), Flat(b));
            Assert.Equal(FtConst.OutlineOwner | FtConst.OutlineEvenOddFill, b.Flags);

            FtOutline wrong;
            FtOutline.FT_Outline_New(7, 2, out wrong);
            Assert.Equal(FtErr.Invalid_Argument, FtOutline.FT_Outline_Copy(a, wrong));
            Assert.Equal(FtErr.Invalid_Argument, FtOutline.FT_Outline_Copy(null, b));
            Assert.Equal(FtErr.Ok, FtOutline.FT_Outline_Copy(a, a));

            b.Contours[1] = 9; // beyond the point count
            Assert.Equal(FtErr.Invalid_Argument, FtOutline.FT_Outline_Check(b));
            Assert.Equal(FtErr.Invalid_Argument, FtOutline.FT_Outline_Check(null));
            FtOutline empty;
            FtOutline.FT_Outline_New(0, 0, out empty);
            Assert.Equal(FtErr.Ok, FtOutline.FT_Outline_Check(empty));
            Assert.Equal(FtErr.Invalid_Argument, FtOutline.FT_Outline_New(-1, 0, out wrong));
        }

        private static bool Same(int[] a, int[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        internal static OutlineCase Find(string name)
        {
            foreach (OutlineCase c in FtReference.Outlines) if (c.Name == name) return c;
            throw new ArgumentException(name);
        }
    }
}
