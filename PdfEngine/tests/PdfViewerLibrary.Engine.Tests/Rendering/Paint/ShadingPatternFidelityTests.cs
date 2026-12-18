// Original tests (shading-fix task): exact pixels of shadings and patterns through PageRenderer, the path of the
// ReferenceCompare runner. They pin the output where the recorded reference (the native engine) is wrong:
// see "Shading and pattern fidelity" in corpus/ACCEPTANCE.md.
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Dib;
using Xunit;
using K = PdfViewerLibrary.Engine.Tests.Rendering.Canvas.CanvasTestKit;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Paint
{
    public class ShadingPatternFidelityTests
    {
        private const string RedToBlue = "/Function << /FunctionType 2 /Domain [0 1] /C0 [1 0 0] /C1 [0 0 1] /N 1 >>";

        /// <summary>A 100 x 100 page; <paramref name="resources"/> is the content of the resource dictionary, objects from 10 up.</summary>
        private static DibBitmap Render(string content, string resources, string extraObjects = "")
        {
            var sb = new StringBuilder("%PDF-1.4\n");
            sb.Append("1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
            sb.Append("2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n");
            sb.Append("3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] /Contents 4 0 R /Resources << ")
                .Append(resources).Append(" >> >>\nendobj\n");
            sb.Append("4 0 obj\n<< /Length ").Append(content.Length).Append(" >>\nstream\n").Append(content).Append("\nendstream\nendobj\n");
            sb.Append(extraObjects);
            sb.Append("trailer\n<< /Root 1 0 R /Size 30 >>\n%%EOF\n");
            PdfFile pdf = PdfFile.Open(Encoding.ASCII.GetBytes(sb.ToString()), null);
            return PageRenderer.Render(pdf, 0, new PageRenderOptions { Dpi = 72, TextOffsetX = 0, TextOffsetY = 0 });
        }

        private static string Tile(string name, string matrix, string bbox, string steps, string body)
        {
            return "10 0 obj\n<< /Type /Pattern /PatternType 1 /PaintType 1 /TilingType 1 /BBox " + bbox + " " + steps + " " +
                matrix + " /Resources << >> /Length " + body.Length + " >>\nstream\n" + body + "\nendstream\nendobj\n";
        }

        private static int R(DibBitmap b, int x, int y) { return K.Channel(K.Cell(b, x, y), 16); }
        private static int G(DibBitmap b, int x, int y) { return K.Channel(K.Cell(b, x, y), 8); }
        private static int B(DibBitmap b, int x, int y) { return K.Channel(K.Cell(b, x, y), 0); }

        [Fact]
        public void AxialShadingPattern_WithoutExtendLeavesTheOutsideUnpainted()
        {
            string objs = "10 0 obj\n<< /PatternType 2 /Shading << /ShadingType 2 /ColorSpace /DeviceRGB /Coords [30 0 70 0] " + RedToBlue +
                " /Extend [false false] >> >>\nendobj\n";
            DibBitmap bmp = Render("/Pattern cs /P scn 0 0 100 100 re f", "/Pattern << /P 10 0 R >>", objs);
            Assert.Equal(K.White, K.Cell(bmp, 10, 50));
            Assert.Equal(K.White, K.Cell(bmp, 90, 50));
            Assert.InRange(R(bmp, 50, 50), 118, 132);
            Assert.InRange(B(bmp, 50, 50), 123, 137);
            Assert.True(R(bmp, 31, 50) > 235, "start " + R(bmp, 31, 50));
            Assert.True(B(bmp, 68, 50) > 220, "end " + B(bmp, 68, 50));
        }

        [Fact]
        public void AxialShadingPattern_ExtendStartPaintsTheFirstColourBeforeTheAxis()
        {
            string objs = "10 0 obj\n<< /PatternType 2 /Shading << /ShadingType 2 /ColorSpace /DeviceRGB /Coords [30 0 70 0] " + RedToBlue +
                " /Extend [true false] >> >>\nendobj\n";
            DibBitmap bmp = Render("/Pattern cs /P scn 0 0 100 100 re f", "/Pattern << /P 10 0 R >>", objs);
            Assert.Equal(0xFFFF0000u, K.Cell(bmp, 5, 50));
            Assert.Equal(0xFFFF0000u, K.Cell(bmp, 25, 90));
            Assert.Equal(K.White, K.Cell(bmp, 90, 50));
        }

        [Fact]
        public void RadialShading_ExtendPaintsInsideAndBeyondTheCircles()
        {
            string res = "/Shading << /S 10 0 R /T 11 0 R >>";
            string objs = "10 0 obj\n<< /ShadingType 3 /ColorSpace /DeviceRGB /Coords [50 50 10 50 50 30] " + RedToBlue +
                " /Extend [true true] >>\nendobj\n" +
                "11 0 obj\n<< /ShadingType 3 /ColorSpace /DeviceRGB /Coords [50 50 10 50 50 30] " + RedToBlue +
                " /Extend [false false] >>\nendobj\n";
            DibBitmap extended = Render("/S sh", res, objs);
            Assert.Equal(0xFFFF0000u, K.Cell(extended, 50, 50));
            Assert.Equal(0xFF0000FFu, K.Cell(extended, 2, 2));
            DibBitmap plain = Render("/T sh", res, objs);
            Assert.Equal(K.White, K.Cell(plain, 50, 50));
            Assert.Equal(K.White, K.Cell(plain, 2, 2));
            Assert.InRange(R(plain, 70, 50), 118, 136); // radius 20: halfway between the circles
        }

        [Fact]
        public void FunctionBasedShading_IsPaintedFromItsPostScriptFunction()
        {
            string objs = "10 0 obj\n<< /ShadingType 1 /ColorSpace /DeviceGray /Matrix [100 0 0 100 0 0] /Function 11 0 R >>\nendobj\n" +
                "11 0 obj\n<< /FunctionType 4 /Domain [0 1 0 1] /Range [0 1] /Length 7 >>\nstream\n{ pop }\nendstream\nendobj\n";
            DibBitmap bmp = Render("/S sh", "/Shading << /S 10 0 R >>", objs);
            Assert.InRange(R(bmp, 25, 50), 62, 68);
            Assert.InRange(R(bmp, 75, 10), 189, 194);
            Assert.Equal(R(bmp, 40, 5), R(bmp, 40, 95)); // gray depends on x only
        }

        [Fact]
        public void FunctionBasedShading_AppliesTheShadingMatrix()
        {
            // The domain square is mapped to 40..80 x 40..80 only; elsewhere the shading is unpainted.
            string objs = "10 0 obj\n<< /ShadingType 1 /ColorSpace /DeviceGray /Matrix [40 0 0 40 40 40] /Function 11 0 R >>\nendobj\n" +
                "11 0 obj\n<< /FunctionType 4 /Domain [0 1 0 1] /Range [0 1] /Length 7 >>\nstream\n{ pop }\nendstream\nendobj\n";
            DibBitmap bmp = Render("/S sh", "/Shading << /S 10 0 R >>", objs);
            Assert.Equal(K.White, K.Cell(bmp, 20, 60));
            Assert.Equal(K.White, K.Cell(bmp, 60, 20));
            Assert.InRange(R(bmp, 50, 60), 60, 68); // u = 10.5 / 40
        }

        [Fact]
        public void CoonsPatchWithFunction_ColoursComeFromTheFunctionNotFromTheParameter()
        {
            // coons-allflags-withfunction.pdf: parameter t is mapped by a green-to-blue function (0,1-t,t); the reference reads t as red.
            DibBitmap bmp = Render(Corpus.ReadPdf("coons-allflags-withfunction.pdf"));
            int painted = 0;
            for (int y = 0; y < bmp.Height; y++)
            {
                for (int x = 0; x < bmp.Width; x++)
                {
                    uint c = Px(bmp, x, y);
                    if (c == K.White || !Interior(bmp, x, y)) continue;
                    painted++;
                    Assert.True(K.Channel(c, 16) <= 3, "red " + K.Channel(c, 16) + " at " + x + "," + y);
                    Assert.InRange(K.Channel(c, 8) + K.Channel(c, 0), 248, 262);
                }
            }
            Assert.True(painted > 100 * 100, "painted " + painted);
        }

        [Fact]
        public void TensorPatchWithFunction_ColoursComeFromTheFunction()
        {
            DibBitmap bmp = Render(Corpus.ReadPdf("tensor-allflags-withfunction.pdf"));
            int painted = 0;
            for (int y = 0; y < bmp.Height; y++)
            {
                for (int x = 0; x < bmp.Width; x++)
                {
                    uint c = Px(bmp, x, y);
                    if (c == K.White || !Interior(bmp, x, y)) continue;
                    painted++;
                    Assert.True(K.Channel(c, 16) <= 3, "red " + K.Channel(c, 16) + " at " + x + "," + y);
                }
            }
            Assert.True(painted > 100 * 100, "painted " + painted);
        }

        [Fact]
        public void RadialGradients_ConeOfARadiusZeroCircleOutsideTheOtherIsPainted()
        {
            // radial_gradients.pdf page 2, panel "r=0 outside circle (disjoint)": the reference draws a disc only; the cone from the
            // apex (point circle) and the extended blue area on the far side are part of the spec's extend rules.
            PdfFile pdf = PdfFile.Open(Corpus.ReadPdf("radial_gradients.pdf"), null);
            DibBitmap bmp = PageRenderer.Render(pdf, 1, new PageRenderOptions { Dpi = 72, TextOffsetX = 0, TextOffsetY = 0 });
            // Panel at device x 315..565, y 462..780; the apex is at (540, 605).
            uint far = Px(bmp, 330, 600);
            Assert.True(K.Channel(far, 0) > 240 && K.Channel(far, 16) < 10, "far side must be extended blue " + far.ToString("x"));
            // On the apex side the cone narrows to the point: well above the axis it is white.
            Assert.Equal(K.White, Px(bmp, 520, 480));
            Assert.Equal(K.White, Px(bmp, 520, 740));
        }

        [Fact]
        public void AxialShadingPattern_ExtendedFarBeyondTheAxisKeepsTheFirstColourOverTheWholeShape()
        {
            // perf_shadings_axial_radial.pdf: a star about 318 points before the start of a /Extend [true false] axis. The reference
            // cuts the star along a slanted line; the shading extends without a limit, so the star is one flat colour (0.4775 0.7103 0.7556).
            PdfFile pdf = PdfFile.Open(Corpus.ReadPdf("perf_shadings_axial_radial.pdf"), null);
            DibBitmap bmp = PageRenderer.Render(pdf, 0, new PageRenderOptions { Dpi = 72, TextOffsetX = 0, TextOffsetY = 0 });
            foreach (int[] p in new[] { new[] { 345, 162 }, new[] { 345, 150 }, new[] { 333, 163 }, new[] { 358, 163 } })
            {
                uint c = Px(bmp, p[0], p[1]);
                Assert.True(K.Near(0xFF7AB5C1u, c, 3), p[0] + "," + p[1] + " " + c.ToString("x"));
            }
        }

        [Fact]
        public void ShadingPatternText_IsFilledWithTheShadingAndClippedToIt()
        {
            // ShowText-ShadingPattern.pdf: lines 1 and 2 are filled with an axial shading (x 50..470, no extend). The reference paints them black.
            PdfFile pdf = PdfFile.Open(Corpus.ReadPdf("ShowText-ShadingPattern.pdf"), null);
            DibBitmap bmp = PageRenderer.Render(pdf, 0, new PageRenderOptions { Dpi = 72, TextOffsetX = 0, TextOffsetY = 0 });
            int blue = 0, black = 0, beyond = 0;
            for (int y = 368; y < 400; y++)
            {
                for (int x = 48; x < 612; x++)
                {
                    uint c = Px(bmp, x, y);
                    if (c == K.White) continue;
                    if (x > 472) beyond++;
                    int r = K.Channel(c, 16), g = K.Channel(c, 8), b = K.Channel(c, 0);
                    if (r < 30 && g < 30 && b < 30) black++;
                    if (b > r + 60 && x < 120) blue++;
                }
            }
            Assert.True(blue > 20, "blue start of the gradient " + blue);
            Assert.Equal(0, black);
            Assert.Equal(0, beyond);
        }

        [Fact]
        public void TilingPattern_RepeatsTheCellExactlyAtTheStep()
        {
            string objs = Tile("P", "", "[0 0 10 10]", "/XStep 10 /YStep 10", "1 0 0 rg 0 0 5 10 re f 0 0 1 rg 5 0 5 10 re f");
            DibBitmap bmp = Render("/Pattern cs /P scn 0 0 100 100 re f", "/Pattern << /P 10 0 R >>", objs);
            Assert.Equal(0xFFFF0000u, K.Cell(bmp, 2, 50));
            Assert.Equal(0xFF0000FFu, K.Cell(bmp, 7, 50));
            Assert.Equal(0xFFFF0000u, K.Cell(bmp, 12, 33));
            Assert.Equal(0xFF0000FFu, K.Cell(bmp, 97, 99));
        }

        [Fact]
        public void TilingPattern_MatrixScalesTheCell()
        {
            string objs = Tile("P", "/Matrix [2 0 0 2 0 0]", "[0 0 10 10]", "/XStep 10 /YStep 10", "1 0 0 rg 0 0 5 10 re f 0 0 1 rg 5 0 5 10 re f");
            DibBitmap bmp = Render("/Pattern cs /P scn 0 0 100 100 re f", "/Pattern << /P 10 0 R >>", objs);
            Assert.Equal(0xFFFF0000u, K.Cell(bmp, 5, 50));
            Assert.Equal(0xFF0000FFu, K.Cell(bmp, 15, 50));
            Assert.Equal(0xFFFF0000u, K.Cell(bmp, 25, 50));
            Assert.Equal(0xFF0000FFu, K.Cell(bmp, 35, 50));
        }

        [Fact]
        public void TilingPattern_TextIsFilledWithThePatternNotBlack()
        {
            // perf_patterns_tiling_colored.pdf draws "Tiled text" with tiling patterns; the reference paints that text black.
            string objs = Tile("P", "", "[0 0 10 10]", "/XStep 10 /YStep 10", "1 0 0 rg 0 0 10 10 re f") +
                "11 0 obj\n<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>\nendobj\n";
            DibBitmap bmp = Render("BT /F 60 Tf /Pattern cs /P scn 5 20 Td (MMM) Tj ET", "/Pattern << /P 10 0 R >> /Font << /F 11 0 R >>", objs);
            int red = 0, dark = 0;
            for (int y = 0; y < bmp.Height; y++)
            {
                for (int x = 0; x < bmp.Width; x++)
                {
                    uint c = Px(bmp, x, y);
                    if (c == K.White) continue;
                    if (K.Channel(c, 16) > 200 && K.Channel(c, 8) < 40 && K.Channel(c, 0) < 40) red++;
                    if (K.Channel(c, 16) < 120) dark++;
                }
            }
            Assert.True(red > 300, "red " + red);
            Assert.Equal(0, dark);
        }

        [Fact]
        public void ReferenceDefects_FunctionBasedShadingsAreNotBlank()
        {
            foreach (string file in new[] { "function_based_shading_cmyk.pdf", "perf_shadings_function_based.pdf" })
            {
                DibBitmap bmp = Render(Corpus.ReadPdf(file));
                int nonWhite = 0;
                for (int y = 0; y < bmp.Height; y += 2)
                    for (int x = 0; x < bmp.Width; x += 2)
                        if (Px(bmp, x, y) != K.White) nonWhite++;
                Assert.True(nonWhite > (bmp.Width / 2) * (bmp.Height / 2) / 10, file + " non-white " + nonWhite);
            }
        }

        private static DibBitmap Render(byte[] pdfBytes)
        {
            return PageRenderer.Render(PdfFile.Open(pdfBytes, null), 0, new PageRenderOptions { Dpi = 72, TextOffsetX = 0, TextOffsetY = 0 });
        }

        /// <summary>True when the four neighbours are painted (the pixel is no antialiased edge).</summary>
        private static bool Interior(DibBitmap bmp, int x, int y)
        {
            const int d = 3;
            if (x < d || y < d || x >= bmp.Width - d || y >= bmp.Height - d) return false;
            return Px(bmp, x - d, y) != K.White && Px(bmp, x + d, y) != K.White && Px(bmp, x, y - d) != K.White &&
                Px(bmp, x, y + d) != K.White;
        }

        /// <summary>Pixel at device coordinates (y down).</summary>
        private static uint Px(DibBitmap bmp, int x, int y)
        {
            return K.Cell(bmp, x, bmp.Height - 1 - y);
        }
    }
}
