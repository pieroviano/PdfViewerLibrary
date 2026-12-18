// Original tests (shading-fix task): exact pixels of shadings and patterns through PageRenderer, the path of the
// ReferenceCompare runner. They pin the output where the recorded reference (the native engine) is wrong:
// see "Shading and pattern fidelity" in corpus/ACCEPTANCE.md.
using System;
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
        private static DibBitmap Render(string content, string resources, string extraObjects = "", int dpi = 72, bool antiAlias = true)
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
            return PageRenderer.Render(pdf, 0, new PageRenderOptions { Dpi = dpi, AntiAlias = antiAlias, TextOffsetX = 0, TextOffsetY = 0 });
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
                    Assert.InRange(K.Channel(c, 8) + K.Channel(c, 0), 248, 262);
                }
            }
            Assert.True(painted > 100 * 100, "painted " + painted);
        }

        [Fact]
        public void TilingShadingCtm_SinTakesDegreesGivingTwoPeriodsPerCell()
        {
            // g = 0.5 + 0.5 sin(720u) sin(720v) in degrees: 1 at (1/8,1/8), 0 at (3/8,1/8), 1 at (5/8,1/8), 1 at (3/8,3/8).
            // The same function is shown by the tiling cell (x 0..100), the form (100..200) and the direct shading (200..300).
            DibBitmap bmp = Render(Corpus.ReadPdf("tiling_shading_ctm.pdf"));
            foreach (int ox in new[] { 0, 200 })
            {
                Assert.InRange(K.Channel(Px(bmp, ox + 12, 87), 16), 235, 255);
                Assert.InRange(K.Channel(Px(bmp, ox + 37, 87), 16), 0, 20);
                Assert.InRange(K.Channel(Px(bmp, ox + 62, 87), 16), 235, 255);
                Assert.InRange(K.Channel(Px(bmp, ox + 37, 62), 16), 235, 255);
            }
        }

        [Fact]
        public void RotatedTilingCell_KeepsTheCellAlphaWithoutAntiAliasing()
        {
            foreach (var c in new[] { new { Ca = "0.3", Min = 0 }, new { Ca = "0.2", Min = 0 } })
            {
                string body = "/G gs 1 0 0 rg 0 0 40 40 re f";
                string objs = "10 0 obj\n<< /Type /Pattern /PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 40 40] /XStep 40 /YStep 40 " +
                    "/Matrix [0.866 0.5 -0.5 0.866 0 0] /Resources << /ExtGState << /G << /ca " + c.Ca + " >> >> >> /Length " + body.Length +
                    " >>\nstream\n" + body + "\nendstream\nendobj\n";
                DibBitmap bmp = Render("/Pattern cs /P scn 0 0 100 100 re f", "/Pattern << /P 10 0 R >>", objs, 150, false);
                uint px = Px(bmp, 100, 100);
                if (c.Ca == "0.3")
                {
                    // 0.3 red over white: 255, 178, 178 (the cell is not made opaque).
                    Assert.InRange(K.Channel(px, 16), 253, 255);
                    Assert.InRange(K.Channel(px, 8), 176, 180);
                    Assert.InRange(K.Channel(px, 0), 176, 180);
                }
                else
                {
                    Assert.NotEqual(K.White, px);
                    Assert.InRange(K.Channel(px, 8), 196, 214); // 0.2 red over white: 204
                }
            }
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
        public void FunctionBasedShadingCmyk_CornersFollowTheSamples()
        {
            // Sh20 (10..140 square, page 290 high): 2 x 2 CMYK samples white, cyan (right), magenta (top), yellow with K = 0.25.
            DibBitmap bmp = Render(Corpus.ReadPdf("function_based_shading_cmyk.pdf"));
            int bottom = 290 - 13, top = 290 - 137;
            uint bl = Px(bmp, 13, bottom), br = Px(bmp, 137, bottom), tl = Px(bmp, 13, top), tr = Px(bmp, 137, top);
            Assert.True(K.Channel(bl, 16) > 235 && K.Channel(bl, 8) > 235 && K.Channel(bl, 0) > 235, "white " + bl.ToString("X"));
            Assert.True(K.Channel(br, 16) < 90 && K.Channel(br, 0) > 170, "cyan " + br.ToString("X"));
            Assert.True(K.Channel(tl, 8) < 90 && K.Channel(tl, 16) > 190, "magenta " + tl.ToString("X"));
            Assert.True(K.Channel(tr, 0) < 90 && K.Channel(tr, 16) > 150 && K.Channel(tr, 8) > 150 && K.Channel(tr, 16) < 240, "yellow " + tr.ToString("X"));
        }

        [Fact]
        public void PerfFunctionBasedShading_FollowsThePostScriptFunction()
        {
            DibBitmap bmp = Render(Corpus.ReadPdf("perf_shadings_function_based.pdf"));
            foreach (int[] pt in new[] { new[] { 100, 100 }, new[] { 300, 200 }, new[] { 500, 350 }, new[] { 450, 60 } })
            {
                double u = (pt[0] + 0.5) / 612, v = (792 - pt[1] - 0.5 - 396) / 396;
                double a = 0.5 + 0.5 * Math.Sin(360 * u * v * Math.PI / 180);
                double bb = 0.5 + 0.5 * Math.Cos(720 * u * Math.PI / 180);
                double c = 0.5 + 0.5 * Math.Sin(540 * v * Math.PI / 180);
                uint px = Px(bmp, pt[0], pt[1]);
                Assert.InRange(K.Channel(px, 16), a * 255 - 14, a * 255 + 14);
                Assert.InRange(K.Channel(px, 8), bb * 255 - 14, bb * 255 + 14);
                Assert.InRange(K.Channel(px, 0), c * 255 - 14, c * 255 + 14);
            }
        }

        [Fact]
        public void CoonsPatch_BowedEdgeFollowsTheBezierCurve()
        {
            // A 10 x 10 pt patch inside a 100 pt wide shading (pdf.js would split it 3 x 3): the bottom edge bows 30 pt down
            // and its midpoint must be on the curve (y = 10 pt, device row 187.5 at 150 dpi) within 1 px.
            var hex = new StringBuilder();
            Action<int, int> pt = (x, y) => hex.Append(x.ToString("X4")).Append(y.ToString("X4"));
            Action<int[]> patch = f =>
            {
                hex.Append("00");
                for (int i = 0; i < f.Length; i += 2) pt(f[i], f[i + 1]);
                hex.Append("FF0000FF0000FF0000FF0000");
            };
            patch(new[] { 100, 400, 100, 433, 100, 466, 100, 500, 133, 500, 166, 500, 200, 500, 200, 466, 200, 433, 200, 400, 170, 0, 130, 0 });
            patch(new[] { 990, 990, 990, 993, 990, 997, 990, 1000, 993, 1000, 997, 1000, 1000, 1000, 1000, 997, 1000, 993, 1000, 990, 997, 990, 993, 990 });
            hex.Append('>');
            string data = hex.ToString();
            string objs = "10 0 obj\n<< /ShadingType 6 /ColorSpace /DeviceRGB /BitsPerCoordinate 16 /BitsPerComponent 8 /BitsPerFlag 8 " +
                "/Decode [0 65535 0 65535 0 1 0 1 0 1] /Filter /ASCIIHexDecode /Length " + data.Length + " >>\nstream\n" + data + "\nendstream\nendobj\n";
            DibBitmap bmp = Render("0.1 0 0 0.1 0 0 cm /S sh", "/Shading << /S 10 0 R >>", objs, 150);
            int x = (int)(15 * 150 / 72.0), lowest = -1;
            for (int y = 0; y < bmp.Height; y++)
            {
                if (Px(bmp, x, y) != K.White) lowest = y;
            }
            Assert.InRange(lowest, 186, 188);
        }

        [Fact]
        public void RotatedTilingCell_ThinDiagonalLineIsNotBrokenWithoutAntiAliasing()
        {
            string objs = Tile("P", "/Matrix [0.866 0.5 -0.5 0.866 0 0]", "[0 0 40 40]", "/XStep 40 /YStep 40", "0 0 0 RG 0.5 w 0 0 m 40 40 l S");
            string content = "/Pattern cs /P scn 0 0 100 100 re f";
            DibBitmap bmp = Render(content, "/Pattern << /P 10 0 R >>", objs, 150, false);
            // The cell diagonal is at 75 degrees: it crosses every row of a 20 .. 180 device band.
            for (int y = 20; y < 180; y++)
            {
                bool any = false;
                for (int x = 0; x < bmp.Width && !any; x++) any = Px(bmp, x, y) != K.White;
                Assert.True(any, "row " + y);
            }
            int total = 0;
            for (int y = 0; y < bmp.Height; y++) for (int x = 0; x < bmp.Width; x++) if (Px(bmp, x, y) != K.White) total++;
            // 0.5 pt lines of about 6 cells at 150 dpi: about 900 pixels when continuous, about 515 with nearest sampling.
            Assert.True(total > 750, "painted " + total);
            // Thin line stays thin: dark pixels on one row do not form a wide run.
            int dark = 0;
            for (int x = 0; x < bmp.Width; x++) if (K.Channel(Px(bmp, x, 100), 16) < 128) dark++;
            Assert.InRange(dark, 1, 20);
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
