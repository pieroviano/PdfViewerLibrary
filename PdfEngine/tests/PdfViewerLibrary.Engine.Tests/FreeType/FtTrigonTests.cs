// Tests for the FreeType 2.4.3 fttrigon.c port: every row of the reference (real C, MSVC x64) must match bit for bit.
using System;
using PdfViewerLibrary.Engine.FreeType;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.FreeType
{
    public class FtTrigonTests
    {
        private static string Row(int[] r) { return "[" + string.Join(",", r) + "]"; }

        [Fact]
        public void CosSinTanMatchTheReference()
        {
            Assert.True(FtReference.CosSinTan.Length > 100);
            foreach (int[] r in FtReference.CosSinTan)
            {
                Assert.True(r[1] == FtTrigon.FT_Cos(r[0]), "cos " + Row(r));
                Assert.True(r[2] == FtTrigon.FT_Sin(r[0]), "sin " + Row(r));
                Assert.True(r[3] == FtTrigon.FT_Tan(r[0]), "tan " + Row(r));
            }
        }

        [Fact]
        public void Atan2MatchesTheReference()
        {
            foreach (int[] r in FtReference.Atan2)
                Assert.True(r[2] == FtTrigon.FT_Atan2(r[0], r[1]), Row(r));
        }

        [Fact]
        public void VectorUnitMatchesTheReference()
        {
            foreach (int[] r in FtReference.Unit)
            {
                FtVector v;
                FtTrigon.FT_Vector_Unit(out v, r[0]);
                Assert.True(r[1] == v.X && r[2] == v.Y, Row(r));
            }
        }

        [Fact]
        public void VectorRotateMatchesTheReference()
        {
            Assert.True(FtReference.Rotate.Length > 200);
            foreach (int[] r in FtReference.Rotate)
            {
                var v = new FtVector(r[0], r[1]);
                FtTrigon.FT_Vector_Rotate(ref v, r[2]);
                Assert.True(r[3] == v.X && r[4] == v.Y, Row(r) + " got " + v);
            }
        }

        [Fact]
        public void VectorLengthAndPolarizeMatchTheReference()
        {
            foreach (int[] r in FtReference.Length)
                Assert.True(r[2] == FtTrigon.FT_Vector_Length(new FtVector(r[0], r[1])), "length " + Row(r));
            foreach (int[] r in FtReference.Polarize)
            {
                int len = -777, ang = -888;
                FtTrigon.FT_Vector_Polarize(new FtVector(r[0], r[1]), ref len, ref ang);
                Assert.True(r[2] == len && r[3] == ang, "polarize " + Row(r));
            }
        }

        [Fact]
        public void VectorFromPolarMatchesTheReference()
        {
            foreach (int[] r in FtReference.FromPolar)
            {
                FtVector v;
                FtTrigon.FT_Vector_From_Polar(out v, r[0], r[1]);
                Assert.True(r[2] == v.X && r[3] == v.Y, Row(r));
            }
        }

        [Fact]
        public void AngleDiffMatchesTheReference()
        {
            foreach (int[] r in FtReference.AngleDiff)
                Assert.True(r[2] == FtTrigon.FT_Angle_Diff(r[0], r[1]), Row(r));
        }

        // ---- values that follow from the definitions (independent of the reference) ----

        [Fact]
        public void KnownAnglesGiveTheExpectedFixedPointValues()
        {
            Assert.Equal(0x10000, FtTrigon.FT_Cos(0));
            Assert.Equal(0, FtTrigon.FT_Sin(0));
            Assert.Equal(0x10000, FtTrigon.FT_Sin(FtTrigon.FT_ANGLE_PI2));
            Assert.InRange(FtTrigon.FT_Cos(60 << 16), 0x8000 - 2, 0x8000 + 2);
            Assert.InRange(FtTrigon.FT_Sin(30 << 16), 0x8000 - 2, 0x8000 + 2);
            Assert.InRange(FtTrigon.FT_Cos(45 << 16), 46341 - 2, 46341 + 2);
            Assert.InRange(FtTrigon.FT_Cos(FtTrigon.FT_ANGLE_PI), -0x10000 - 1, -0x10000 + 1);
            Assert.InRange(FtTrigon.FT_Tan(45 << 16), 0x10000 - 3, 0x10000 + 3);
        }

        [Fact]
        public void AngleConstantsAre16Dot16Degrees()
        {
            Assert.Equal(180 << 16, FtTrigon.FT_ANGLE_PI);
            Assert.Equal(360 << 16, FtTrigon.FT_ANGLE_2PI);
            Assert.Equal(90 << 16, FtTrigon.FT_ANGLE_PI2);
            Assert.Equal(45 << 16, FtTrigon.FT_ANGLE_PI4);
        }

        [Fact]
        public void Atan2OfAxesAndDiagonals()
        {
            Assert.Equal(0, FtTrigon.FT_Atan2(0, 0));
            Assert.Equal(0, FtTrigon.FT_Atan2(100, 0));
            Assert.Equal(90 << 16, FtTrigon.FT_Atan2(0, 100));
            Assert.Equal(-(90 << 16), FtTrigon.FT_Atan2(0, -100));
            Assert.Equal(180 << 16, Math.Abs(FtTrigon.FT_Atan2(-100, 0)));
            Assert.InRange(FtTrigon.FT_Atan2(7, 7), (45 << 16) - 16, (45 << 16) + 16);
        }

        [Fact]
        public void LengthOfAThreeFourFiveTriangle()
        {
            Assert.InRange(FtTrigon.FT_Vector_Length(new FtVector(3 << 16, 4 << 16)), (5 << 16) - 2, (5 << 16) + 2);
            Assert.Equal(7, FtTrigon.FT_Vector_Length(new FtVector(0, -7)));
            Assert.Equal(9, FtTrigon.FT_Vector_Length(new FtVector(9, 0)));
        }

        [Fact]
        public void AngleDiffWrapsIntoMinusPiPi()
        {
            Assert.Equal(20 << 16, FtTrigon.FT_Angle_Diff(170 << 16, 190 << 16));
            Assert.Equal(-(20 << 16), FtTrigon.FT_Angle_Diff(190 << 16, 170 << 16));
            Assert.Equal(180 << 16, FtTrigon.FT_Angle_Diff(0, 180 << 16));
            Assert.Equal(0, FtTrigon.FT_Angle_Diff(5 << 16, 365 << 16));
        }

        [Fact]
        public void RotateByZeroAndPolarizeOfZeroLeaveTheirArguments()
        {
            var v = new FtVector(123, -45);
            FtTrigon.FT_Vector_Rotate(ref v, 0);
            Assert.Equal(new FtVector(123, -45).X, v.X);
            Assert.Equal(-45, v.Y);
            int len = 5, ang = 6;
            FtTrigon.FT_Vector_Polarize(new FtVector(0, 0), ref len, ref ang);
            Assert.Equal(5, len);
            Assert.Equal(6, ang);
        }
    }
}
