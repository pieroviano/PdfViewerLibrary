// Tests for FreeType 2.4.3 ftcalc.c port. Reference rows come from the real C code (FtReference.Generated.cs, MSVC x64,
// 32-bit long); the hand-computed cases document the rounding rules.
using System;
using PdfViewerLibrary.Engine.FreeType;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.FreeType
{
    public class FtCalcTests
    {
        private static string Row(int[] r) { return "[" + string.Join(",", r) + "]"; }

        [Fact]
        public void MulDivMatchesTheReferenceOnEveryRow()
        {
            Assert.True(FtReference.MulDiv.Length > 300);
            foreach (int[] r in FtReference.MulDiv)
                Assert.True(r[3] == FtCalc.FT_MulDiv(r[0], r[1], r[2]), Row(r) + " got " + FtCalc.FT_MulDiv(r[0], r[1], r[2]));
        }

        [Fact]
        public void MulDivNoRoundMatchesTheReferenceOnEveryRow()
        {
            foreach (int[] r in FtReference.MulDivNoRound)
                Assert.True(r[3] == FtCalc.FT_MulDiv_No_Round(r[0], r[1], r[2]), Row(r));
        }

        [Fact]
        public void MulFixMatchesTheReferenceOnEveryRow()
        {
            foreach (int[] r in FtReference.MulFix)
                Assert.True(r[2] == FtCalc.FT_MulFix(r[0], r[1]), Row(r));
        }

        [Fact]
        public void DivFixMatchesTheReferenceOnEveryRow()
        {
            foreach (int[] r in FtReference.DivFix)
                Assert.True(r[2] == FtCalc.FT_DivFix(r[0], r[1]), Row(r));
        }

        [Fact]
        public void RoundCeilFloorFixMatchTheReference()
        {
            foreach (int[] r in FtReference.RoundCeilFloorFix)
            {
                Assert.True(r[1] == FtCalc.FT_RoundFix(r[0]), "round " + Row(r));
                Assert.True(r[2] == FtCalc.FT_CeilFix(r[0]), "ceil " + Row(r));
                Assert.True(r[3] == FtCalc.FT_FloorFix(r[0]), "floor " + Row(r));
            }
        }

        [Fact]
        public void SqrtFixedMatchesTheReference()
        {
            foreach (int[] r in FtReference.SqrtFixed)
                Assert.True(r[1] == FtCalc.FT_SqrtFixed(r[0]), Row(r));
        }

        [Fact]
        public void CornerOrientationAndFlatnessMatchTheReference()
        {
            foreach (int[] r in FtReference.Corner)
            {
                Assert.True(r[4] == FtCalc.ft_corner_orientation(r[0], r[1], r[2], r[3]), "orientation " + Row(r));
                Assert.True(r[5] == FtCalc.ft_corner_is_flat(r[0], r[1], r[2], r[3]), "flat " + Row(r));
            }
        }

        [Fact]
        public void MatrixOperationsMatchTheReference()
        {
            foreach (int[] r in FtReference.Matrix)
            {
                var a = new FtMatrix(r[0], r[1], r[2], r[3]);
                var b = new FtMatrix(r[4], r[5], r[6], r[7]);
                FtCalc.FT_Matrix_Multiply(ref a, ref b);
                Assert.True(r[8] == b.Xx && r[9] == b.Xy && r[10] == b.Yx && r[11] == b.Yy, Row(r));
            }
            foreach (int[] r in FtReference.MatrixInvert)
            {
                var m = new FtMatrix(r[0], r[1], r[2], r[3]);
                int err = FtCalc.FT_Matrix_Invert(ref m);
                Assert.True(r[4] == err, "error " + Row(r));
                Assert.True(r[5] == m.Xx && r[6] == m.Xy && r[7] == m.Yx && r[8] == m.Yy, Row(r));
            }
            foreach (int[] r in FtReference.MatrixScaled)
            {
                var a = new FtMatrix(r[0], r[1], r[2], r[3]);
                var b = new FtMatrix(r[4], r[5], r[6], r[7]);
                var v = new FtVector(100000, -70000);
                var a2 = a;
                FtCalc.FT_Matrix_Multiply_Scaled(ref a, ref b, 4);
                FtCalc.FT_Vector_Transform_Scaled(ref v, ref a2, 3);
                Assert.True(r[8] == b.Xx && r[9] == b.Xy && r[10] == b.Yx && r[11] == b.Yy, Row(r));
                Assert.True(r[12] == v.X && r[13] == v.Y, "vector " + Row(r));
            }
        }

        // ---- hand-computed values ----

        [Fact]
        public void MulDivRoundsHalfAwayFromZeroOnTheMagnitude()
        {
            Assert.Equal(11, FtCalc.FT_MulDiv(7, 3, 2));     // 21/2 = 10.5 -> 11
            Assert.Equal(-11, FtCalc.FT_MulDiv(-7, 3, 2));   // symmetric
            Assert.Equal(11, FtCalc.FT_MulDiv(-7, -3, 2));
            Assert.Equal(-11, FtCalc.FT_MulDiv(7, -3, 2));
            Assert.Equal(1, FtCalc.FT_MulDiv(1, 1, 2));      // 0.5 -> 1
            Assert.Equal(0, FtCalc.FT_MulDiv(1, 1, 3));
            Assert.Equal(0x7FFFFFFF, FtCalc.FT_MulDiv(5, 5, 0));
            Assert.Equal(-0x7FFFFFFF, FtCalc.FT_MulDiv(-5, 5, 0));
        }

        [Fact]
        public void MulDivNoRoundTruncatesTheMagnitude()
        {
            Assert.Equal(10, FtCalc.FT_MulDiv_No_Round(7, 3, 2));
            Assert.Equal(-10, FtCalc.FT_MulDiv_No_Round(-7, 3, 2));
            Assert.Equal(0x7FFFFFFF, FtCalc.FT_MulDiv_No_Round(7, 3, 0));
        }

        [Fact]
        public void MulFixRoundsTheMagnitudeAndKeepsTheSign()
        {
            Assert.Equal(1, FtCalc.FT_MulFix(0x8000, 1));    // 0.5 * 1/65536 ... (0x8000*1 + 0x8000) >> 16 = 1
            Assert.Equal(-1, FtCalc.FT_MulFix(-0x8000, 1));
            Assert.Equal(0, FtCalc.FT_MulFix(0x7FFF, 1));
            Assert.Equal(100, FtCalc.FT_MulFix(100, 0x10000));
            Assert.Equal(-100, FtCalc.FT_MulFix(100, -0x10000));
            Assert.Equal(768, FtCalc.FT_MulFix(1000, 50332));
        }

        [Fact]
        public void DivFixRoundsTheMagnitudeAndSaturatesOnZero()
        {
            Assert.Equal(0x8000, FtCalc.FT_DivFix(1, 2));
            Assert.Equal(-0x8000, FtCalc.FT_DivFix(-1, 2));
            Assert.Equal(0x7FFFFFFF, FtCalc.FT_DivFix(1, 0));
            Assert.Equal(-0x7FFFFFFF, FtCalc.FT_DivFix(-1, 0));
            Assert.Equal(50332, FtCalc.FT_DivFix(768, 1000));
            Assert.Equal(24576, FtCalc.FT_DivFix(768, 2048));
        }

        [Fact]
        public void ThirtyTwoBitWrapsLikeAWindowsLong()
        {
            // 0x7FFFFFFF * 0x7FFFFFFF >> 16 does not fit 32 bits: the C cast keeps the low 32 bits.
            long expected = (((long)0x7FFFFFFF * 0x7FFFFFFF) + 0x8000) >> 16;
            Assert.Equal(unchecked((int)expected), FtCalc.FT_MulFix(0x7FFFFFFF, 0x7FFFFFFF));
            // Negating int.MinValue stays int.MinValue (a = -a overflow), as MSVC does: (-2^31 + 0x8000) >> 16 = -32768, sign flipped.
            Assert.Equal(32768, FtCalc.FT_MulFix(int.MinValue, 1));
        }

        [Fact]
        public void Sqrt32IsTheFloorSquareRoot()
        {
            foreach (int x in new[] { 0, 1, 2, 3, 4, 15, 16, 17, 99, 100, 65535, 65536, 0x7FFFFFFF, 1000000 })
                Assert.Equal((int)Math.Floor(Math.Sqrt(x)), FtCalc.FT_Sqrt32(x));
        }

        [Fact]
        public void PixelAndPaddingHelpers()
        {
            Assert.Equal(64, FtConst.PixCeil(1));
            Assert.Equal(0, FtConst.PixFloor(63));
            Assert.Equal(64, FtConst.PixRound(32));
            Assert.Equal(0, FtConst.PixRound(31));
            Assert.Equal(-64, FtConst.PixFloor(-1));
            Assert.Equal(32, FtConst.PadRound(17, 32));
            Assert.Equal(0, FtConst.PadRound(15, 32));
        }
    }
}
