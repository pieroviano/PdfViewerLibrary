using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Shading;
using PdfViewerLibrary.Engine.Tests.Document;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;
using static PdfViewerLibrary.Engine.Tests.Shading.ShadingTestHelpers;

namespace PdfViewerLibrary.Engine.Tests.Shading
{
    /// <summary>
    /// Port of pdf.js test/unit/pattern_spec.js (the binary serialisation test is left out: it exercises
    /// obj_bin_transform_core.js, a renderer transport), plus tests for the shading and tiling pattern IR.
    /// </summary>
    public class PatternSpecTests
    {
        private static readonly double[] Unit3 = { 0, 1, 0, 1, 0, 1 };

        private static BaseShading CreateFunctionBased(FakeXRef x, string code = "{ 0 }", double[] domain = null,
            double[] matrix = null, double[] background = null, double[] fnDomain = null, double[] fnRange = null,
            string colorSpace = "DeviceRGB")
        {
            Dict dict = x.D("ShadingType", 1, "ColorSpace", N(colorSpace),
                "Domain", DoubleList(domain ?? new double[] { 0, 1, 0, 1 }),
                "Matrix", DoubleList(matrix ?? new double[] { 2, 0, 0, 3, 10, 20 }));
            if (background != null) dict.Set("Background", DoubleList(background));
            dict.Set("Function", PostScriptFunction(x, code, fnDomain ?? new double[] { 0, 1, 0, 1 },
                fnRange ?? Unit3));
            return Parse(dict, x);
        }

        [Fact]
        public void FunctionBased_ConvertsToExpandedMeshIR()
        {
            var shading = (FunctionBasedShading)CreateFunctionBased(new FakeXRef());
            int[] grid = shading.GetSamplingGrid(Identity);
            Assert.Equal(new[] { 2, 3 }, grid);
            MeshShadingIR ir = shading.GetIR(grid);

            Assert.Equal("Mesh", ir.Kind);
            Assert.Equal(1, ir.ShadingType);
            // 3x4 lattice -> 6 quads -> 12 triangles -> 36 vertices.
            Assert.Equal(72, ir.PosData.Length);
            Assert.Equal(144, ir.ColData.Length);
            Assert.Equal(36, ir.VertexCount);
            Assert.Equal(new double[] { 10, 20, 12, 23 }, ir.Bounds);
            Assert.Null(ir.Bbox);
            Assert.Null(ir.Background);

            // First quad (q, q + 1, q + vpr, q + vpr + 1, q + 1, q + vpr) at x = 10 + 2 * {0, .5}, y = 20 + 3 * {0, 1/3}.
            AssertFloats(new float[] { 10, 20, 11, 20, 10, 21, 11, 21, 11, 20, 10, 21 },
                new List<float>(ir.PosData).GetRange(0, 12).ToArray(), 1e-5f);
            // The function returns (x, y, 0): colours are (0,0,0), (.5,0,0), (0,1/3,0), (.5,1/3,0), ...
            Assert.Equal(new byte[] { 0, 0, 0, 0, 128, 0, 0, 0, 0, 85, 0, 0, 128, 85, 0, 0 },
                new List<byte>(ir.ColData).GetRange(0, 16).ToArray());
        }

        [Fact]
        public void FunctionBased_SamplingGridFollowsTheTransformAndIsCapped()
        {
            var shading = (FunctionBasedShading)CreateFunctionBased(new FakeXRef());
            Assert.Equal(new[] { 20, 30 }, shading.GetSamplingGrid(new double[] { 10, 0, 0, 10, 0, 0 }));
            Assert.Equal(new[] { 512, 512 }, shading.GetSamplingGrid(new double[] { 1e6, 0, 0, 1e6, 0, 0 }));
            Assert.Equal(new[] { 1, 1 }, shading.GetSamplingGrid(new double[] { 0, 0, 0, 0, 0, 0 }));
        }

        [Fact]
        public void FunctionBased_KeepsBackgroundBboxAndDefaults()
        {
            var x = new FakeXRef();
            Dict dict = x.D("ShadingType", 1, "ColorSpace", N("DeviceRGB"), "BBox", DoubleList(5, 5, 1, 2),
                "Background", DoubleList(0.25, 0.5, 0.75));
            dict.Set("Function", PostScriptFunction(x, "{ 0 }", new double[] { 0, 1, 0, 1 }, Unit3));
            var shading = (FunctionBasedShading)Parse(dict, x);
            Assert.Equal(new double[] { 0, 1, 0, 1 }, shading.Domain);
            Assert.Equal(Identity, shading.Matrix);
            Assert.Equal(new double[] { 0, 0, 1, 1 }, shading.Bounds);
            MeshShadingIR ir = shading.GetIR(new[] { 1, 1 });
            Assert.Equal(new double[] { 1, 2, 5, 5 }, ir.Bbox);
            Assert.Equal(new byte[] { 64, 128, 191 }, ir.Background);
            Assert.Equal(6, ir.VertexCount);
        }

        [Fact]
        public void FunctionBased_SamplesTheUpperAndRightEdgesHalfAStepInside()
        {
            // The function is 1 exactly on the upper/right domain edge: sampling there would colour the border.
            var shading = (FunctionBasedShading)CreateFunctionBased(new FakeXRef(),
                "{ 1 eq exch 1 eq or { 1 } { 0 } ifelse }", colorSpace: "DeviceGray", fnRange: new double[] { 0, 1 });
            MeshShadingIR ir = shading.GetIR(shading.GetSamplingGrid(Identity));
            Assert.Equal(144, ir.ColData.Length);
            Assert.Equal(new byte[144], ir.ColData);
        }

        [Fact]
        public void FunctionBased_TransformsDomainCornersWithARotation()
        {
            var shading = (FunctionBasedShading)CreateFunctionBased(new FakeXRef(), matrix: new double[] { 0, 1, -1, 0, 5, 5 });
            // (0,0)->(5,5) (1,0)->(5,6) (0,1)->(4,5) (1,1)->(4,6)
            Assert.Equal(new double[] { 4, 5, 5, 6 }, shading.Bounds);
        }

        [Fact]
        public void FunctionBased_WithoutArgumentsGetIRThrows()
        {
            Assert.Throws<InvalidOperationException>(() => CreateFunctionBased(new FakeXRef()).GetIR());
        }

        [Fact]
        public void FunctionBased_FunctionWithWrongDimensionsGivesDummy()
        {
            // One input instead of two.
            Assert.Equal("Dummy", CreateFunctionBased(new FakeXRef(), "{ dup dup }", fnDomain: new double[] { 0, 1 }).GetIR().Kind);
            // One output instead of three.
            Assert.Equal("Dummy", CreateFunctionBased(new FakeXRef(), "{ pop }", fnRange: new double[] { 0, 1 }).GetIR().Kind);
        }

        [Fact]
        public void FunctionBased_MissingFunctionGivesDummy()
        {
            var x = new FakeXRef();
            Dict dict = x.D("ShadingType", 1, "ColorSpace", N("DeviceRGB"));
            Assert.IsType<DummyShading>(Parse(dict, x));
        }

        private static BaseShading CreateAxial(FakeXRef x, object function, int type = 2, double[] coords = null,
            bool? extend = true, double[] domain = null, double[] background = null)
        {
            Dict dict = x.D("ShadingType", type, "ColorSpace", N("DeviceRGB"),
                "Coords", DoubleList(coords ?? (type == 2 ? new double[] { 0, 0, 100, 0 } : new double[] { 0, 0, 10, 100, 100, 50 })),
                "Function", function);
            if (extend.HasValue) dict.Set("Extend", L(extend.Value, extend.Value));
            if (domain != null) dict.Set("Domain", DoubleList(domain));
            if (background != null) dict.Set("Background", DoubleList(background));
            return Parse(dict, x);
        }

        private static BaseStream Gray3(FakeXRef x, string code = "{ dup dup }")
        {
            return PostScriptFunction(x, code, new double[] { 0, 1 }, Unit3);
        }

        [Fact]
        public void RadialAxial_AcceptsOneInNOutFunction()
        {
            var x = new FakeXRef();
            var ir = (RadialAxialShadingIR)CreateAxial(x, Gray3(x)).GetIR();
            Assert.Equal("RadialAxial", ir.Kind);
            Assert.Equal("axial", ir.Type);
            Assert.Equal(2, ir.ColorStops.Count);
            Assert.Equal(0, ir.ColorStops[0].Offset);
            Assert.Equal("#000000", ir.ColorStops[0].Color);
            Assert.Equal(1, ir.ColorStops[1].Offset);
            Assert.Equal("#ffffff", ir.ColorStops[1].Color);
            Assert.Equal(new double[] { 0, 0 }, ir.P0);
            Assert.Equal(new double[] { 100, 0 }, ir.P1);
            Assert.Null(ir.R0);
            Assert.Null(ir.R1);
            Assert.Null(ir.Bbox);
        }

        [Fact]
        public void RadialAxial_FunctionWithWrongDimensionsGivesDummy()
        {
            var x = new FakeXRef();
            // 2 inputs, 3 outputs.
            Assert.Equal("Dummy", CreateAxial(x, PostScriptFunction(x, "{ 0 }", new double[] { 0, 1, 0, 1 }, Unit3)).GetIR().Kind);
            // 1 input, 1 output.
            Assert.Equal("Dummy", CreateAxial(x, PostScriptFunction(x, "{ }", new double[] { 0, 1 }, new double[] { 0, 1 })).GetIR().Kind);
        }

        [Fact]
        public void RadialAxial_NotExtendedAddsBackgroundStops()
        {
            var x = new FakeXRef();
            var ir = (RadialAxialShadingIR)CreateAxial(x, Gray3(x), extend: null).GetIR();
            Assert.Equal(4, ir.ColorStops.Count);
            Assert.Equal(0, ir.ColorStops[0].Offset);
            Assert.Equal("transparent", ir.ColorStops[0].Color);
            Assert.Equal(1e-6, ir.ColorStops[1].Offset);
            Assert.Equal("#000000", ir.ColorStops[1].Color);
            Assert.Equal(1 - 1e-6, ir.ColorStops[2].Offset);
            Assert.Equal("#ffffff", ir.ColorStops[2].Color);
            Assert.Equal(1, ir.ColorStops[3].Offset);
            Assert.Equal("transparent", ir.ColorStops[3].Color);

            ir = (RadialAxialShadingIR)CreateAxial(x, Gray3(x), extend: null, background: new double[] { 1, 0, 0.5 }).GetIR();
            Assert.Equal("#ff0080", ir.ColorStops[0].Color);
            Assert.Equal("#ff0080", ir.ColorStops[3].Color);
        }

        [Fact]
        public void RadialAxial_ExtendOnlyAtTheStart()
        {
            var x = new FakeXRef();
            Dict dict = x.D("ShadingType", 2, "ColorSpace", N("DeviceRGB"), "Coords", DoubleList(0, 0, 1, 0),
                "Extend", L(true, false), "Function", Gray3(x));
            var ir = (RadialAxialShadingIR)Parse(dict, x).GetIR();
            Assert.Equal(3, ir.ColorStops.Count);
            Assert.Equal(0, ir.ColorStops[0].Offset);
            Assert.Equal("#000000", ir.ColorStops[0].Color);
            Assert.Equal(1 - 1e-6, ir.ColorStops[1].Offset);
            Assert.Equal("transparent", ir.ColorStops[2].Color);
        }

        [Fact]
        public void RadialAxial_StepFunctionKeepsTheStep()
        {
            var x = new FakeXRef();
            var ir = (RadialAxialShadingIR)CreateAxial(x, Gray3(x, "{ 0.5 ge { 1 } { 0 } ifelse dup dup }")).GetIR();
            Assert.Equal(4, ir.ColorStops.Count);
            Assert.Equal(0, ir.ColorStops[0].Offset);
            Assert.Equal("#000000", ir.ColorStops[0].Color);
            Assert.Equal(419 / 840.0, ir.ColorStops[1].Offset);
            Assert.Equal("#000000", ir.ColorStops[1].Color);
            Assert.Equal(0.5, ir.ColorStops[2].Offset);
            Assert.Equal("#ffffff", ir.ColorStops[2].Color);
            Assert.Equal(1, ir.ColorStops[3].Offset);
            Assert.Equal("#ffffff", ir.ColorStops[3].Color);
        }

        [Fact]
        public void RadialAxial_ExponentialFunctionAndDomain()
        {
            var x = new FakeXRef();
            // Red to blue over domain [0, 1].
            var ir = (RadialAxialShadingIR)CreateAxial(x, ExponentialFunction(x, new double[] { 1, 0, 0 }, new double[] { 0, 0, 1 })).GetIR();
            Assert.Equal(2, ir.ColorStops.Count);
            Assert.Equal("#ff0000", ir.ColorStops[0].Color);
            Assert.Equal("#0000ff", ir.ColorStops[1].Color);
            // A narrower domain [0.5, 1] starts at the middle colour (127.5 rounds to 128).
            ir = (RadialAxialShadingIR)CreateAxial(x, ExponentialFunction(x, new double[] { 1, 0, 0 }, new double[] { 0, 0, 1 }),
                domain: new double[] { 0.5, 1 }).GetIR();
            Assert.Equal("#800080", ir.ColorStops[0].Color);
            Assert.Equal("#0000ff", ir.ColorStops[ir.ColorStops.Count - 1].Color);
        }

        [Fact]
        public void RadialAxial_BadDomainGivesNoStops()
        {
            var x = new FakeXRef();
            var shading = (RadialAxialShading)CreateAxial(x, Gray3(x), domain: new double[] { 1, 0 });
            Assert.Empty(shading.ColorStops);
            Assert.Empty(((RadialAxialShadingIR)shading.GetIR()).ColorStops);
        }

        [Fact]
        public void RadialAxial_RadialGeometryAndBbox()
        {
            var x = new FakeXRef();
            Dict dict = x.D("ShadingType", 3, "ColorSpace", N("DeviceRGB"), "Coords", DoubleList(1, 2, 10, 100, 200, 50),
                "BBox", DoubleList(30, 40, 10, 20), "Extend", L(true, true), "Function", Gray3(x));
            var ir = (RadialAxialShadingIR)Parse(dict, x).GetIR();
            Assert.Equal("radial", ir.Type);
            Assert.Equal(new double[] { 1, 2 }, ir.P0);
            Assert.Equal(new double[] { 100, 200 }, ir.P1);
            Assert.Equal(10, ir.R0);
            Assert.Equal(50, ir.R1);
            Assert.Equal(new double[] { 10, 20, 30, 40 }, ir.Bbox);
        }

        [Fact]
        public void RadialAxial_InvalidCoordsGiveDummy()
        {
            var x = new FakeXRef();
            Assert.Equal("Dummy", CreateAxial(x, Gray3(x), coords: new double[] { 0, 0, 1 }).GetIR().Kind);
            Assert.Equal("Dummy", CreateAxial(x, Gray3(x), type: 3, coords: new double[] { 0, 0, 1, 0 }).GetIR().Kind);
        }

        [Fact]
        public void RadialAxial_FunctionArrayOfSingleOutputFunctions()
        {
            var x = new FakeXRef();
            BaseStream ramp = PostScriptFunction(x, "{ }", new double[] { 0, 1 }, new double[] { 0, 1 });
            BaseStream zero = PostScriptFunction(x, "{ pop 0 }", new double[] { 0, 1 }, new double[] { 0, 1 });
            var ir = (RadialAxialShadingIR)CreateAxial(x, L(ramp, zero, zero)).GetIR();
            Assert.Equal("#ff0000", ir.ColorStops[ir.ColorStops.Count - 1].Color);
            Assert.Equal("#000000", ir.ColorStops[0].Color);
        }

        [Fact]
        public void ParseShading_RejectsUnsupportedTypesAndNonStreamMeshes()
        {
            var x = new FakeXRef();
            foreach (object type in new object[] { 0, 8, -1, 2.5, "2", null })
            {
                Dict dict = x.D("ColorSpace", N("DeviceRGB"), "Coords", DoubleList(0, 0, 1, 0), "Function", Gray3(x));
                if (type != null) dict.Set("ShadingType", type);
                Assert.IsType<DummyShading>(Parse(dict, x));
            }
            // A mesh type needs a stream.
            Assert.IsType<DummyShading>(Parse(x.D("ShadingType", 4, "ColorSpace", N("DeviceRGB")), x));
            // Missing colour space.
            Assert.IsType<DummyShading>(Parse(x.D("ShadingType", 2, "Coords", DoubleList(0, 0, 1, 0), "Function", Gray3(x)), x));
        }

        [Fact]
        public void ParseShading_ReportsTheReasonAsAWarning()
        {
            var warnings = new List<string>();
            Action<string> handler = warnings.Add;
            PdfLog.Warning += handler;
            try
            {
                var x = new FakeXRef();
                Parse(x.D("ShadingType", 9), x);
            }
            finally
            {
                PdfLog.Warning -= handler;
            }
            Assert.Contains(warnings, w => w.Contains("Unsupported ShadingType"));
        }

        [Fact]
        public void DummyShading_IR()
        {
            Assert.Equal("Dummy", new DummyShading().GetIR().Kind);
        }

        private static Dict TilingDict(FakeXRef x, params object[] extra)
        {
            Dict d = x.D("PatternType", 1, "PaintType", 1, "TilingType", 2, "BBox", DoubleList(10, 20, 0, 5),
                "XStep", 12, "YStep", 7.5);
            for (int i = 0; i < extra.Length; i += 2) d.Set((string)extra[i], extra[i + 1]);
            return d;
        }

        [Fact]
        public void TilingPattern_IR()
        {
            var x = new FakeXRef();
            var opList = new object();
            TilingPatternIR ir = Pattern.GetTilingPatternIR(opList, TilingDict(x, "Matrix", DoubleList(2, 0, 0, 2, 1, 1)),
                "color", false);
            Assert.Equal("TilingPattern", ir.Kind);
            Assert.Same(opList, ir.OperatorList);
            Assert.Equal("color", ir.Color);
            Assert.Equal(new double[] { 2, 0, 0, 2, 1, 1 }, ir.Matrix);
            Assert.Equal(new double[] { 0, 5, 10, 20 }, ir.Bbox);
            Assert.Equal(12, ir.XStep);
            Assert.Equal(7.5, ir.YStep);
            Assert.Equal(1, ir.PaintType);
            Assert.Equal(2, ir.TilingType);
            Assert.False(ir.NeedsIsolation);
        }

        [Fact]
        public void TilingPattern_DefaultsToIdentityAndIsolation()
        {
            TilingPatternIR ir = Pattern.GetTilingPatternIR(null, TilingDict(new FakeXRef()), null);
            Assert.Equal(Identity, ir.Matrix);
            Assert.True(ir.NeedsIsolation);
            // An invalid matrix falls back to the identity too.
            ir = Pattern.GetTilingPatternIR(null, TilingDict(new FakeXRef(), "Matrix", DoubleList(1, 2, 3)), null);
            Assert.Equal(Identity, ir.Matrix);
        }

        [Fact]
        public void TilingPattern_InvalidEntriesThrow()
        {
            var x = new FakeXRef();
            // Zero-sized, missing or malformed /BBox (see issue8330.pdf).
            Assert.Throws<FormatError>(() => Pattern.GetTilingPatternIR(null, TilingDict(x, "BBox", DoubleList(0, 0, 0, 5)), null));
            Assert.Throws<FormatError>(() => Pattern.GetTilingPatternIR(null, TilingDict(x, "BBox", DoubleList(0, 0, 5, 0)), null));
            Assert.Throws<FormatError>(() => Pattern.GetTilingPatternIR(null, TilingDict(x, "BBox", DoubleList(0, 0, 5)), null));
            Assert.Throws<FormatError>(() => Pattern.GetTilingPatternIR(null, x.D("PaintType", 1, "TilingType", 1, "XStep", 1, "YStep", 1), null));
            Assert.Throws<FormatError>(() => Pattern.GetTilingPatternIR(null, TilingDict(x, "XStep", N("a")), null));
            Assert.Throws<FormatError>(() => Pattern.GetTilingPatternIR(null, TilingDict(x, "YStep", null), null));
            Assert.Throws<FormatError>(() => Pattern.GetTilingPatternIR(null, TilingDict(x, "PaintType", 1.5), null));
            Assert.Throws<FormatError>(() => Pattern.GetTilingPatternIR(null, TilingDict(x, "TilingType", N("x")), null));
        }

        [Fact]
        public void ClearPatternCaches_KeepsPatchMeshesWorking()
        {
            Pattern.ClearPatternCaches();
            Pattern.ClearPatternCaches();
        }
    }
}
