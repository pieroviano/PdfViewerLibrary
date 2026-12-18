using System;
using System.Collections.Generic;
using System.Text;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Filters;
using PdfViewerLibrary.Engine.Shading;
using PdfViewerLibrary.Engine.Tests.Document;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;
using static PdfViewerLibrary.Engine.Tests.Shading.ShadingTestHelpers;

namespace PdfViewerLibrary.Engine.Tests.Shading
{
    public class MeshShadingTests
    {
        private static Dict MeshDict(FakeXRef x, int type, int bitsCoord, int bitsComp, int? bitsFlag, double[] decode,
            string cs = "DeviceRGB")
        {
            Dict d = x.D("ShadingType", type, "ColorSpace", N(cs), "BitsPerCoordinate", bitsCoord, "BitsPerComponent", bitsComp,
                "Decode", DoubleList(decode));
            if (bitsFlag.HasValue) d.Set("BitsPerFlag", bitsFlag.Value);
            return d;
        }

        private static MeshShading ParseMesh(FakeXRef x, Dict dict, byte[] data)
        {
            BaseShading s = Parse(MeshStream(dict, data), x);
            Assert.IsType<MeshShading>(s);
            return (MeshShading)s;
        }

        private static void AssertClose(double[] expected, double[] actual, double tolerance = 1e-9)
        {
            Assert.Equal(expected.Length, actual.Length);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.True(Math.Abs(expected[i] - actual[i]) <= tolerance, "index " + i + ": " + expected[i] + " vs " + actual[i]);
            }
        }

        private static readonly double[] Decode255 = { 0, 255, 0, 255, 0, 1, 0, 1, 0, 1 };

        // flag, x, y, r, g, b with 8 bits each.
        private static BitWriter Vertex8(BitWriter w, int flag, int px, int py, int r, int g, int b)
        {
            return w.Bits(flag, 8).Bits(px, 8).Bits(py, 8).Bits(r, 8).Bits(g, 8).Bits(b, 8);
        }

        // ---- the bit reader ----

        private static MeshStreamReader Reader(byte[] data)
        {
            var ctx = new MeshDecodeContext { NumComps = 1, ColorSpace = ColorSpaceUtils.Gray };
            return new MeshStreamReader(new Stream(data), ctx);
        }

        private static long Reference(byte[] data, int bitPos, int n)
        {
            long v = 0;
            for (int i = 0; i < n; i++)
            {
                int p = bitPos + i;
                v = (v << 1) | (long)((data[p >> 3] >> (7 - (p & 7))) & 1);
            }
            return v;
        }

        [Fact]
        public void BitReader_ReadsEveryWidthAtEveryAlignment()
        {
            var rnd = new Random(1234);
            var data = new byte[256];
            rnd.NextBytes(data);
            int[] widths = { 1, 2, 4, 8, 12, 16, 24, 32 };
            for (int seed = 0; seed < 40; seed++)
            {
                MeshStreamReader reader = Reader(data);
                var r = new Random(seed);
                int bitPos = 0;
                while (true)
                {
                    int n = widths[r.Next(widths.Length)];
                    if (bitPos + n > data.Length * 8) break;
                    long expected = Reference(data, bitPos, n);
                    Assert.True(expected == reader.ReadBits(n), "seed " + seed + " bit " + bitPos + " width " + n);
                    bitPos += n;
                }
            }
        }

        [Fact]
        public void BitReader_AlignDropsTheRestOfTheByte()
        {
            MeshStreamReader reader = Reader(new byte[] { 0xAB, 0xCD, 0xEF });
            Assert.Equal(0xA, reader.ReadBits(4));
            reader.Align();
            Assert.Equal(0xCD, reader.ReadBits(8));
            Assert.Equal(0xE, reader.ReadBits(4));
        }

        [Fact]
        public void BitReader_ShortReadsGiveTheSameNegativeValuesAsJavaScript()
        {
            // getByte() returns -1 at the end and pdf.js ORs it in.
            MeshStreamReader reader = Reader(new byte[] { 0xFF });
            Assert.Equal(-1, reader.ReadBits(16));
            reader = Reader(new byte[0]);
            Assert.Equal(-1, reader.ReadBits(8));
        }

        [Fact]
        public void BitReader_HasDataUsesTheStreamEndOrTheNextByte()
        {
            MeshStreamReader plain = Reader(new byte[] { 1, 2 });
            Assert.True(plain.HasData);
            plain.ReadBits(8);
            Assert.True(plain.HasData);
            plain.ReadBits(8);
            Assert.False(plain.HasData);

            // A decoded stream has no end: the next byte is read ahead and kept in the bit buffer.
            var hex = new AsciiHexStream(new StringStream("0102>"), 5);
            var reader = new MeshStreamReader(hex, new MeshDecodeContext { NumComps = 1, ColorSpace = ColorSpaceUtils.Gray });
            Assert.True(reader.HasData);
            Assert.Equal(1, reader.ReadBits(8));
            Assert.True(reader.HasData);
            Assert.Equal(2, reader.ReadBits(8));
            Assert.False(reader.HasData);
        }

        // ---- type 4 ----

        [Fact]
        public void Type4_TrianglesWithFlags()
        {
            var x = new FakeXRef();
            var w = new BitWriter();
            Vertex8(w, 0, 10, 20, 255, 0, 0);
            Vertex8(w, 0, 30, 20, 0, 255, 0);
            Vertex8(w, 0, 20, 40, 0, 0, 255);
            Vertex8(w, 1, 40, 40, 255, 255, 0); // new triangle from vb, vc and this vertex
            Vertex8(w, 2, 50, 10, 0, 255, 255); // new triangle from va, vc and this vertex
            Dict dict = MeshDict(x, 4, 8, 8, 8, Decode255);
            dict.Set("BBox", DoubleList(100, 100, 0, 0));
            dict.Set("Background", DoubleList(0, 0, 1));
            MeshShading mesh = ParseMesh(x, dict, w.ToArray());

            Assert.Single(mesh.Figures);
            Assert.Equal(MeshFigureType.Triangles, mesh.Figures[0].Type);
            Assert.Equal(new[] { 0, 1, 2, 1, 2, 3, 1, 3, 4 }, mesh.Figures[0].Coords);
            Assert.Equal(new[] { 0, 1, 2, 1, 2, 3, 1, 3, 4 }, mesh.Figures[0].Colors);
            AssertFloats(new float[] { 10, 20, 30, 20, 20, 40, 40, 40, 50, 10 }, mesh.Coords, 1e-5f);
            Assert.Equal(new byte[] { 255, 0, 0, 0, 0, 255, 0, 0, 0, 0, 255, 0, 255, 255, 0, 0, 0, 255, 255, 0 }, mesh.Colors);
            AssertClose(new double[] { 10, 10, 50, 40 }, mesh.Bounds);

            var ir = (MeshShadingIR)mesh.GetIR();
            Assert.Equal("Mesh", ir.Kind);
            Assert.Equal(4, ir.ShadingType);
            Assert.Equal(9, ir.VertexCount);
            AssertFloats(new float[] { 10, 20, 30, 20, 20, 40, 30, 20, 20, 40, 40, 40, 30, 20, 40, 40, 50, 10 }, ir.PosData, 1e-5f);
            Assert.Equal(new byte[] { 255, 0, 0, 0, 0, 255, 0, 0, 0, 0, 255, 0 }, new List<byte>(ir.ColData).GetRange(0, 12).ToArray());
            Assert.Equal(new byte[] { 0, 255, 0, 0, 0, 0, 255, 0, 255, 255, 0, 0 }, new List<byte>(ir.ColData).GetRange(12, 12).ToArray());
            // Third triangle: vertices 1, 3, 4.
            Assert.Equal(new byte[] { 0, 255, 0, 0, 255, 255, 0, 0, 0, 255, 255, 0 }, new List<byte>(ir.ColData).GetRange(24, 12).ToArray());
            AssertClose(mesh.Bounds, ir.Bounds);
            Assert.Equal(new double[] { 0, 0, 100, 100 }, ir.Bbox);
            Assert.Equal(new byte[] { 0, 0, 255 }, ir.Background);
        }

        [Fact]
        public void Type4_FlagsAreIgnoredInsideATriangleAndEveryVertexIsByteAligned()
        {
            var x = new FakeXRef();
            // flag 2 bits, coordinates 12 bits, gray component 4 bits: 30 bits, padded to 32.
            var w = new BitWriter();
            w.Bits(0, 2).Bits(100, 12).Bits(200, 12).Bits(15, 4).Align();
            w.Bits(3, 2).Bits(4095, 12).Bits(0, 12).Bits(0, 4).Align(); // flag 3 is ignored: inside a triangle
            w.Bits(2, 2).Bits(0, 12).Bits(4095, 12).Bits(8, 4).Align();
            Dict dict = MeshDict(x, 4, 12, 4, 2, new double[] { 0, 4095, 0, 4095, 0, 1 }, "DeviceGray");
            MeshShading mesh = ParseMesh(x, dict, w.ToArray());
            Assert.Equal(new[] { 0, 1, 2 }, mesh.Figures[0].Coords);
            AssertFloats(new float[] { 100, 200, 4095, 0, 0, 4095 }, mesh.Coords, 1e-3f);
            Assert.Equal(new byte[] { 255, 255, 255, 0, 0, 0, 0, 0, 136, 136, 136, 0 }, mesh.Colors);
        }

        [Fact]
        public void Type4_32BitCoordinatesWithAndWithoutBufferedBits()
        {
            var x = new FakeXRef();
            double[] decode = { 0, 1, 0, 1, 0, 1 };
            // 2-bit flags leave 6 buffered bits when the 32-bit values start.
            var w = new BitWriter();
            w.Bits(0, 2).Bits(0x80000000L, 32).Bits(0x40000000L, 32).Bits(255, 8).Align();
            w.Bits(0, 2).Bits(0xFFFFFFFFL, 32).Bits(0, 32).Bits(0, 8).Align();
            w.Bits(0, 2).Bits(0, 32).Bits(0xC0000000L, 32).Bits(51, 8).Align();
            MeshShading mesh = ParseMesh(x, MeshDict(x, 4, 32, 8, 2, decode, "DeviceGray"), w.ToArray());
            AssertFloats(new float[] { 0.5f, 0.25f, 1f, 0f, 0f, 0.75f }, mesh.Coords, 0);
            // 2^-32 is the scale: 0xFFFFFFFF is just below 1.
            AssertClose(new double[] { 0, 0, 1, 0.75 }, mesh.Bounds, 1e-9);
            Assert.True(mesh.Bounds[2] < 1);
            Assert.Equal(new byte[] { 255, 255, 255, 0, 0, 0, 0, 0, 51, 51, 51, 0 }, mesh.Colors);

            // 8-bit flags leave nothing buffered.
            w = new BitWriter();
            for (int i = 0; i < 3; i++) w.Bits(0, 8).Bits(0x80000000L, 32).Bits(0x80000000L, 32).Bits(0, 8).Align();
            mesh = ParseMesh(x, MeshDict(x, 4, 32, 8, 8, decode, "DeviceGray"), w.ToArray());
            AssertFloats(new float[] { 0.5f, 0.5f, 0.5f, 0.5f, 0.5f, 0.5f }, mesh.Coords, 0);
        }

        [Fact]
        public void Type4_UnknownStartFlagGivesDummy()
        {
            var x = new FakeXRef();
            var w = new BitWriter();
            Vertex8(w, 3, 1, 1, 0, 0, 0);
            Assert.IsType<DummyShading>(Parse(MeshStream(MeshDict(x, 4, 8, 8, 8, Decode255), w.ToArray()), x));
        }

        [Fact]
        public void Type4_EdgeFlagWithoutPreviousTriangleReusesIndexZero()
        {
            // pdf.js reads `undefined` from ps.at(-2) and stores it into the Int32Array as 0.
            var x = new FakeXRef();
            var w = new BitWriter();
            Vertex8(w, 1, 5, 5, 255, 0, 0);
            MeshShading mesh = ParseMesh(x, MeshDict(x, 4, 8, 8, 8, Decode255), w.ToArray());
            Assert.Equal(new[] { 0, 0, 0 }, mesh.Figures[0].Coords);
        }

        [Fact]
        public void Type4_EmptyDataGivesAnEmptyMesh()
        {
            var x = new FakeXRef();
            MeshShading mesh = ParseMesh(x, MeshDict(x, 4, 8, 8, 8, Decode255), new byte[0]);
            Assert.Empty(mesh.Coords);
            Assert.Empty(mesh.Colors);
            Assert.Equal(0, ((MeshShadingIR)mesh.GetIR()).VertexCount);
            Assert.Equal(new[] { double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity },
                mesh.Bounds);
        }

        [Fact]
        public void Mesh_InvalidParametersGiveDummy()
        {
            var x = new FakeXRef();
            byte[] data = new byte[12];
            foreach (int bits in new[] { 0, 3, 5, 33 })
            {
                Assert.IsType<DummyShading>(Parse(MeshStream(MeshDict(x, 4, bits, 8, 8, Decode255), data), x));
            }
            foreach (int bits in new[] { 0, 3, 24, 32 })
            {
                Assert.IsType<DummyShading>(Parse(MeshStream(MeshDict(x, 4, 8, bits, 8, Decode255), data), x));
            }
            foreach (int bits in new[] { 0, 1, 3, 16 })
            {
                Assert.IsType<DummyShading>(Parse(MeshStream(MeshDict(x, 4, 8, 8, bits, Decode255), data), x));
            }
            Assert.IsType<DummyShading>(Parse(MeshStream(MeshDict(x, 4, 8, 8, null, Decode255), data), x));
            // A missing /Decode is only noticed once there is data to decode.
            Dict noDecode = MeshDict(x, 4, 8, 8, 8, Decode255);
            noDecode.Set("Decode", null);
            Assert.IsType<DummyShading>(Parse(MeshStream(noDecode, data), x));
            Assert.IsType<MeshShading>(Parse(MeshStream(noDecode, new byte[0]), x));
        }

        // ---- type 5 ----

        private static byte[] LatticeData()
        {
            var w = new BitWriter();
            w.Bits(0, 8).Bits(0, 8).Bits(255, 8).Bits(0, 8).Bits(0, 8);
            w.Bits(255, 8).Bits(0, 8).Bits(0, 8).Bits(255, 8).Bits(0, 8);
            w.Bits(0, 8).Bits(255, 8).Bits(0, 8).Bits(0, 8).Bits(255, 8);
            w.Bits(255, 8).Bits(255, 8).Bits(255, 8).Bits(255, 8).Bits(255, 8);
            return w.ToArray();
        }

        [Fact]
        public void Type5_LatticeOfFourVertices()
        {
            var x = new FakeXRef();
            Dict dict = MeshDict(x, 5, 8, 8, null, new double[] { 0, 100, 0, 100, 0, 1, 0, 1, 0, 1 });
            dict.Set("VerticesPerRow", 2);
            MeshShading mesh = ParseMesh(x, dict, LatticeData());
            Assert.Equal(MeshFigureType.Lattice, mesh.Figures[0].Type);
            Assert.Equal(2, mesh.Figures[0].VerticesPerRow);
            Assert.Equal(new[] { 0, 1, 2, 3 }, mesh.Figures[0].Coords);
            var ir = (MeshShadingIR)mesh.GetIR();
            Assert.Equal(6, ir.VertexCount);
            AssertFloats(new float[] { 0, 0, 100, 0, 0, 100, 100, 100, 100, 0, 0, 100 }, ir.PosData, 1e-4f);
            Assert.Equal(new byte[]
            {
                255, 0, 0, 0, 0, 255, 0, 0, 0, 0, 255, 0, 255, 255, 255, 0, 0, 255, 0, 0, 0, 0, 255, 0
            }, ir.ColData);
            AssertClose(new double[] { 0, 0, 100, 100 }, ir.Bounds, 1e-9);
        }

        [Fact]
        public void Type5_DecodedStreamGivesTheSameMesh()
        {
            var x = new FakeXRef();
            Dict dict = MeshDict(x, 5, 8, 8, null, new double[] { 0, 100, 0, 100, 0, 1, 0, 1, 0, 1 });
            dict.Set("VerticesPerRow", 2);
            string hex = Hex(LatticeData()) + ">";
            BaseStream hexStream = new AsciiHexStream(new StringStream(hex), hex.Length);
            hexStream.Dict = dict;
            var viaHex = (MeshShading)Parse(hexStream, x);
            var raw = ParseMesh(x, dict, LatticeData());
            Assert.Equal(Checksum(raw.GetIR()), Checksum(viaHex.GetIR()));
        }

        [Fact]
        public void Type5_ExtraVerticesDoNotFormARow()
        {
            var x = new FakeXRef();
            Dict dict = MeshDict(x, 5, 8, 8, null, new double[] { 0, 100, 0, 100, 0, 1, 0, 1, 0, 1 });
            dict.Set("VerticesPerRow", 2.9);
            var data = new List<byte>(LatticeData());
            data.AddRange(new byte[] { 1, 1, 1, 1, 1 });
            MeshShading mesh = ParseMesh(x, dict, data.ToArray());
            Assert.Equal(2, mesh.Figures[0].VerticesPerRow);
            Assert.Equal(5, mesh.Figures[0].Coords.Length);
            Assert.Equal(6, ((MeshShadingIR)mesh.GetIR()).VertexCount);
        }

        [Fact]
        public void Type5_InvalidVerticesPerRowGivesDummy()
        {
            var x = new FakeXRef();
            foreach (object vpr in new object[] { null, 0, 1, -3, N("x") })
            {
                Dict dict = MeshDict(x, 5, 8, 8, null, new double[] { 0, 100, 0, 100, 0, 1, 0, 1, 0, 1 });
                if (vpr != null) dict.Set("VerticesPerRow", vpr);
                Assert.IsType<DummyShading>(Parse(MeshStream(dict, LatticeData()), x));
            }
        }

        [Fact]
        public void Type5_FunctionBasedColours()
        {
            var x = new FakeXRef();
            // One parametric value per vertex mapped through a red to blue function.
            Dict dict = MeshDict(x, 5, 8, 8, null, new double[] { 0, 100, 0, 100, 0, 1 });
            dict.Set("VerticesPerRow", 2);
            dict.Set("Function", ExponentialFunction(x, new double[] { 1, 0, 0 }, new double[] { 0, 0, 1 }));
            var w = new BitWriter();
            w.Bits(0, 8).Bits(0, 8).Bits(0, 8);
            w.Bits(255, 8).Bits(0, 8).Bits(255, 8);
            w.Bits(0, 8).Bits(255, 8).Bits(128, 8);
            w.Bits(255, 8).Bits(255, 8).Bits(51, 8);
            MeshShading mesh = ParseMesh(x, dict, w.ToArray());
            Assert.Equal(new byte[] { 255, 0, 0, 0, 0, 0, 255, 0, 127, 0, 128, 0, 204, 0, 51, 0 }, mesh.Colors);
        }

        [Fact]
        public void Type5_FunctionWithWrongArityGivesDummy()
        {
            var x = new FakeXRef();
            Dict dict = MeshDict(x, 5, 8, 8, null, new double[] { 0, 100, 0, 100, 0, 1 });
            dict.Set("VerticesPerRow", 2);
            dict.Set("Function", ExponentialFunction(x, new double[] { 1, 0 }, new double[] { 0, 1 }));
            Assert.IsType<DummyShading>(Parse(MeshStream(dict, new byte[15]), x));
        }

        // ---- types 6 and 7 ----

        private static readonly double[] Decode16 = { 0, 100, 0, 100, 0, 1, 0, 1, 0, 1 };

        private static long Q(double v)
        {
            return (long)Math.Round(v / 100.0 * 65535);
        }

        private static BitWriter Pt(BitWriter w, double px, double py)
        {
            return w.Bits(Q(px), 16).Bits(Q(py), 16);
        }

        private static BitWriter Color3(BitWriter w, int r, int g, int b)
        {
            return w.Bits(r, 8).Bits(g, 8).Bits(b, 8);
        }

        private const double A = 100.0 / 3, B = 200.0 / 3;

        // A square patch with straight edges (a bilinear surface); the boundary points run from p00 along the
        // x = 0 edge, then along y = 100, down x = 100 and back along y = 0.
        private static BitWriter SquareCoons(BitWriter w, int flag)
        {
            w.Bits(flag, 8);
            Pt(w, 0, 0); Pt(w, 0, A); Pt(w, 0, B); Pt(w, 0, 100);
            Pt(w, A, 100); Pt(w, B, 100); Pt(w, 100, 100);
            Pt(w, 100, B); Pt(w, 100, A); Pt(w, 100, 0);
            Pt(w, B, 0); Pt(w, A, 0);
            Color3(w, 0, 0, 0); Color3(w, 0, 255, 0); Color3(w, 0, 0, 255); Color3(w, 255, 0, 0);
            return w;
        }

        private static void AssertSquareGrid(MeshShading mesh, MeshFigure figure)
        {
            int vpr = figure.VerticesPerRow;
            int rows = figure.Coords.Length / vpr;
            Assert.Equal(21, vpr);
            Assert.Equal(21, rows);
            for (int row = 0; row < rows; row++)
            {
                for (int col = 0; col < vpr; col++)
                {
                    int p = figure.Coords[row * vpr + col];
                    Assert.True(Math.Abs(mesh.Coords[p * 2] - 5.0 * col) < 0.01, "x at " + row + "," + col);
                    Assert.True(Math.Abs(mesh.Coords[p * 2 + 1] - 5.0 * row) < 0.01, "y at " + row + "," + col);
                }
            }
        }

        [Fact]
        public void Type6_CoonsPatchIsSubdividedIntoALattice()
        {
            var x = new FakeXRef();
            MeshShading mesh = ParseMesh(x, MeshDict(x, 6, 16, 8, 8, Decode16), SquareCoons(new BitWriter(), 0).ToArray());
            Assert.Single(mesh.Figures);
            MeshFigure figure = mesh.Figures[0];
            Assert.Equal(MeshFigureType.Lattice, figure.Type);
            // 12 boundary points + 4 interior points + 437 subdivision points.
            Assert.Equal(453, mesh.Coords.Length / 2);
            Assert.Equal(441, figure.Coords.Length);
            AssertClose(new double[] { 0, 0, 100, 100 }, mesh.Bounds, 1e-4);
            AssertSquareGrid(mesh, figure);

            // Corner colours are kept and the rest is interpolated bilinearly: (0,0) black, (100,0) red,
            // (0,100) green, (100,100) blue.
            int vpr = 21;
            Func<int, int, byte[]> colorAt = (row, col) =>
            {
                int c = figure.Colors[row * vpr + col];
                return new[] { mesh.Colors[c * 4], mesh.Colors[c * 4 + 1], mesh.Colors[c * 4 + 2], mesh.Colors[c * 4 + 3] };
            };
            Assert.Equal(new byte[] { 0, 0, 0, 0 }, colorAt(0, 0));
            Assert.Equal(new byte[] { 255, 0, 0, 0 }, colorAt(0, 20));
            Assert.Equal(new byte[] { 0, 255, 0, 0 }, colorAt(20, 0));
            Assert.Equal(new byte[] { 0, 0, 255, 0 }, colorAt(20, 20));
            Assert.Equal(new byte[] { 63, 63, 63, 0 }, colorAt(10, 10));
            Assert.Equal(new byte[] { 127, 0, 0, 0 }, colorAt(0, 10));

            var ir = (MeshShadingIR)mesh.GetIR();
            Assert.Equal(6, ir.ShadingType);
            Assert.Equal(20 * 20 * 6, ir.VertexCount);
            Assert.Equal(ir.VertexCount * 2, ir.PosData.Length);
            Assert.Equal(ir.VertexCount * 4, ir.ColData.Length);
        }

        [Fact]
        public void Type7_TensorPatchWithBilinearInteriorMatchesTheCoonsPatch()
        {
            var x = new FakeXRef();
            var w = new BitWriter();
            w.Bits(0, 8);
            Pt(w, 0, 0); Pt(w, 0, A); Pt(w, 0, B); Pt(w, 0, 100);
            Pt(w, A, 100); Pt(w, B, 100); Pt(w, 100, 100);
            Pt(w, 100, B); Pt(w, 100, A); Pt(w, 100, 0);
            Pt(w, B, 0); Pt(w, A, 0);
            // p11, p12, p22, p21 of the stream.
            Pt(w, A, A); Pt(w, A, B); Pt(w, B, B); Pt(w, B, A);
            Color3(w, 0, 0, 0); Color3(w, 0, 255, 0); Color3(w, 0, 0, 255); Color3(w, 255, 0, 0);
            MeshShading mesh = ParseMesh(x, MeshDict(x, 7, 16, 8, 8, Decode16), w.ToArray());
            Assert.Single(mesh.Figures);
            // 16 control points + 437 subdivision points.
            Assert.Equal(453, mesh.Coords.Length / 2);
            AssertSquareGrid(mesh, mesh.Figures[0]);
            Assert.Equal(7, ((MeshShadingIR)mesh.GetIR()).ShadingType);
        }

        [Fact]
        public void Type6_PatchSizeFollowsTheShareOfTheMeshBounds()
        {
            var x = new FakeXRef();
            // A 100x100 patch, and a 10x10 one in a corner: the share of the bounds gives 2 chunks, the absolute size (2 units) about 6.
            var w = SquareCoons(new BitWriter(), 0);
            w.Bits(0, 8);
            Func<double, double> s = v => v / 10;
            Pt(w, 0, 0); Pt(w, 0, s(A)); Pt(w, 0, s(B)); Pt(w, 0, 10);
            Pt(w, s(A), 10); Pt(w, s(B), 10); Pt(w, 10, 10);
            Pt(w, 10, s(B)); Pt(w, 10, s(A)); Pt(w, 10, 0);
            Pt(w, s(B), 0); Pt(w, s(A), 0);
            Color3(w, 0, 0, 0); Color3(w, 0, 0, 0); Color3(w, 0, 0, 0); Color3(w, 0, 0, 0);
            // The flag of the second patch is 0, so it reads all 12 points and 4 colours.
            MeshShading mesh = ParseMesh(x, MeshDict(x, 6, 16, 8, 8, Decode16), w.ToArray());
            Assert.Equal(2, mesh.Figures.Count);
            Assert.Equal(21, mesh.Figures[0].VerticesPerRow);
            // max(ceil(10 * 20 / 100), ceil(10 / 2)) = 6.
            Assert.Equal(7, mesh.Figures[1].VerticesPerRow);
            Assert.Equal(49, mesh.Figures[1].Coords.Length);
        }

        [Fact]
        public void Type6_PatchSizeIsMeasuredInShadingSpaceUnits()
        {
            var x = new FakeXRef();
            // Same shape as above, but coordinates in 0..1 (as if scaled up by a cm): the absolute size is in shading-space units, not
            // device or user units, so the 0.1 x 0.1 patch gets only the minimum of 3 chunks (the share of the bounds gives 2).
            var w = SquareCoons(new BitWriter(), 0);
            w.Bits(0, 8);
            Func<double, double> s = v => v / 10;
            Pt(w, 0, 0); Pt(w, 0, s(A)); Pt(w, 0, s(B)); Pt(w, 0, 10);
            Pt(w, s(A), 10); Pt(w, s(B), 10); Pt(w, 10, 10);
            Pt(w, 10, s(B)); Pt(w, 10, s(A)); Pt(w, 10, 0);
            Pt(w, s(B), 0); Pt(w, s(A), 0);
            Color3(w, 0, 0, 0); Color3(w, 0, 0, 0); Color3(w, 0, 0, 0); Color3(w, 0, 0, 0);
            // The flag of the second patch is 0, so it reads all 12 points and 4 colours.
            MeshShading mesh = ParseMesh(x, MeshDict(x, 6, 16, 8, 8, new double[] { 0, 1, 0, 1, 0, 1, 0, 1, 0, 1 }), w.ToArray());
            Assert.Equal(2, mesh.Figures.Count);
            Assert.Equal(21, mesh.Figures[0].VerticesPerRow);
            // max(ceil(0.1 * 20 / 1), ceil(0.1 / 2)) = 2, clamped to 3.
            Assert.Equal(4, mesh.Figures[1].VerticesPerRow);
            Assert.Equal(16, mesh.Figures[1].Coords.Length);
        }

        public static IEnumerable<object[]> EdgeFlags
        {
            get
            {
                foreach (int type in new[] { 6, 7 })
                {
                    for (int f = 1; f <= 3; f++) yield return new object[] { type, f };
                }
            }
        }

        [Theory]
        [MemberData(nameof(EdgeFlags))]
        public void Patches_WithAnEdgeFlagShareAnEdgeWithThePreviousPatch(int type, int flag)
        {
            var x = new FakeXRef();
            var w = SquareCoons(new BitWriter(), 0);
            if (type == 7)
            {
                // Rebuild with 16 points for the first patch.
                w = new BitWriter();
                w.Bits(0, 8);
                Pt(w, 0, 0); Pt(w, 0, A); Pt(w, 0, B); Pt(w, 0, 100);
                Pt(w, A, 100); Pt(w, B, 100); Pt(w, 100, 100);
                Pt(w, 100, B); Pt(w, 100, A); Pt(w, 100, 0);
                Pt(w, B, 0); Pt(w, A, 0);
                Pt(w, A, A); Pt(w, A, B); Pt(w, B, B); Pt(w, B, A);
                Color3(w, 0, 0, 0); Color3(w, 0, 255, 0); Color3(w, 0, 0, 255); Color3(w, 255, 0, 0);
            }
            // Second patch: 8 (type 6) or 12 (type 7) new points and 2 colours.
            w.Bits(flag, 8);
            int count = type == 6 ? 8 : 12;
            for (int i = 0; i < count; i++) Pt(w, 10 + i, 20 + i);
            Color3(w, 1, 2, 3); Color3(w, 4, 5, 6);
            MeshShading mesh = ParseMesh(x, MeshDict(x, type, 16, 8, 8, Decode16), w.ToArray());
            Assert.Equal(2, mesh.Figures.Count);
            MeshFigure p1 = mesh.Figures[0], p2 = mesh.Figures[1];
            int vpr1 = p1.VerticesPerRow, vpr2 = p2.VerticesPerRow;
            int c00 = 0, c30 = vpr1 - 1, c03 = vpr1 * (p1.Coords.Length / vpr1 - 1), c33 = p1.Coords.Length - 1;
            int n00 = 0, n03 = vpr2 * (p2.Coords.Length / vpr2 - 1);
            // Previous patch corners that become the first corner pair of the new patch (p00 and p03): the
            // shared edge, per flag (ISO 32000-1, table 85).
            int[] sharedFrom = flag == 1 ? new[] { c03, c33 } : flag == 2 ? new[] { c33, c30 } : new[] { c30, c00 };
            Assert.Equal(p1.Coords[sharedFrom[0]], p2.Coords[n00]);
            Assert.Equal(p1.Coords[sharedFrom[1]], p2.Coords[n03]);
            Assert.Equal(p1.Colors[sharedFrom[0]], p2.Colors[n00]);
            Assert.Equal(p1.Colors[sharedFrom[1]], p2.Colors[n03]);
            // The two new colours belong to the other two corners.
            int newColor2 = p2.Colors[vpr2 - 1], newColor1 = p2.Colors[p2.Coords.Length - 1];
            Assert.Equal(new byte[] { 1, 2, 3, 0 }, new List<byte>(mesh.Colors).GetRange(newColor1 * 4, 4).ToArray());
            Assert.Equal(new byte[] { 4, 5, 6, 0 }, new List<byte>(mesh.Colors).GetRange(newColor2 * 4, 4).ToArray());
        }

        [Fact]
        public void Patches_UnknownFlagGivesDummy()
        {
            var x = new FakeXRef();
            var w = new BitWriter();
            w.Bits(4, 8);
            for (int i = 0; i < 12; i++) Pt(w, i, i);
            Color3(w, 0, 0, 0); Color3(w, 0, 0, 0); Color3(w, 0, 0, 0); Color3(w, 0, 0, 0);
            Assert.IsType<DummyShading>(Parse(MeshStream(MeshDict(x, 6, 16, 8, 8, Decode16), w.ToArray()), x));
            Assert.IsType<DummyShading>(Parse(MeshStream(MeshDict(x, 7, 16, 8, 8, Decode16), w.ToArray()), x));
        }

        [Fact]
        public void Patches_FlatPatchWithDegenerateBoundsGivesAnEmptyLattice()
        {
            // All points equal: the bounds have no extent, pdf.js ends up with zero-length arrays.
            var x = new FakeXRef();
            var w = new BitWriter();
            w.Bits(0, 8);
            for (int i = 0; i < 12; i++) Pt(w, 50, 50);
            for (int i = 0; i < 4; i++) Color3(w, 9, 9, 9);
            MeshShading mesh = ParseMesh(x, MeshDict(x, 6, 16, 8, 8, Decode16), w.ToArray());
            Assert.Single(mesh.Figures);
            Assert.Empty(mesh.Figures[0].Coords);
            Assert.Equal(0, ((MeshShadingIR)mesh.GetIR()).VertexCount);
        }

        [Fact]
        public void BernsteinCacheCanBeClearedBetweenParses()
        {
            var x = new FakeXRef();
            byte[] data = SquareCoons(new BitWriter(), 0).ToArray();
            string first = Checksum(ParseMesh(x, MeshDict(x, 6, 16, 8, 8, Decode16), data).GetIR());
            Pattern.ClearPatternCaches();
            Assert.Equal(first, Checksum(ParseMesh(x, MeshDict(x, 6, 16, 8, 8, Decode16), data).GetIR()));
        }
    }
}
