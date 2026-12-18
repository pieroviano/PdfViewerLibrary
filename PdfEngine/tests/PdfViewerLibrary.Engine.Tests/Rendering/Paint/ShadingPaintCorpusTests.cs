using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Functions;
using PdfViewerLibrary.Engine.Rendering;
using PdfViewerLibrary.Engine.Rendering.Dib;
using PdfViewerLibrary.Engine.Rendering.Paint;
using PdfViewerLibrary.Engine.Shading;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Rendering.Paint.PaintTestUtil;

namespace PdfViewerLibrary.Engine.Tests.Rendering.Paint
{
    /// <summary>
    /// Paints every shading (resource /Shading entries and type 2 patterns on the pages and in form XObjects) of the
    /// corpus files tagged shading-N in corpus/manifest.json into a 200 x 200 bitmap (shading space 0..800 mapped to
    /// the bitmap, y up) and compares a checksum of the pixels. The checksums are those of this port, not of a
    /// reference renderer (the corpus files are Apache-2.0, Copyright Mozilla Foundation).
    /// </summary>
    public class ShadingPaintCorpusTests
    {
        private static readonly Dictionary<string, string> Checksums = new Dictionary<string, string>
        {
            { "issue2948.pdf", "1:C2D2B7DFB2981158" },
            { "issue6231_1.pdf", "1:49FCFF8A4B55FDE5" },
            { "coons-allflags-withfunction.pdf", "1:8BCEBBF44BB6C8FD" },
            { "perf_shadings_mesh_patches.pdf", "2:E61C25CB8534DFEC" },
            { "tiling_shading_ctm.pdf", "1:BA79AC1CDCDB5B40" },
            { "issue8565.pdf", "1:58E04DC75D49CF80" },
            { "axial_shading_many_inputs.pdf", "16:CDBF6C0880CFBEEB" },
            { "ShowText-ShadingPattern.pdf", "1:3BB0C3812062A05F" },
            { "alphatrans.pdf", "1:8148ED0F05DEAAA2" },
            { "tensor-allflags-withfunction.pdf", "1:2CB72BCFC04A0AF1" },
            { "perf_shadings_mesh_triangles.pdf", "2:F7685407D7D50DDC" },
            { "function_based_shading_cmyk.pdf", "9:132A4E6A8610108C" },
            { "radial_gradients.pdf", "24:0EF632FF61E95582" },
            { "perf_shadings_function_based.pdf", "2:A564EB7C0EC2C83B" },
            { "issue18816.pdf", "4:8F0F590141794970" },
            { "perf_transparency_soft_masks.pdf", "0:CDBF6C0880CFBEEB" },
            { "perf_shadings_axial_radial.pdf", "24:464F7BFEBA99895A" },
            { "shading_extend.pdf", "4:8148ED0F05DEAAA2" },
            { "issue6296.pdf", "1:93077D33C54BCB3A" },
        };

        private static void Collect(Dict resources, PdfFile file, PdfFunctionFactory factory, GlobalColorSpaceCache global,
            LocalColorSpaceCache local, HashSet<string> seen, List<ShadingIR> result, int depth)
        {
            if (resources == null || depth > 4) return;
            var shadings = resources.Get("Shading") as Dict;
            if (shadings != null)
            {
                foreach (string key in shadings.GetKeys())
                {
                    Add(shadings.Get(key), resources, file, factory, global, local, seen, result);
                }
            }
            var patterns = resources.Get("Pattern") as Dict;
            if (patterns != null)
            {
                foreach (string key in patterns.GetKeys())
                {
                    object pattern = patterns.Get(key);
                    Dict dict = pattern is BaseStream ? ((BaseStream)pattern).Dict : pattern as Dict;
                    if (dict == null) continue;
                    object type = dict.Get("PatternType");
                    if (PdfNumber.IsNumber(type) && PdfNumber.ToInt(type) == 2)
                    {
                        Add(dict.Get("Shading"), resources, file, factory, global, local, seen, result);
                    }
                }
            }
            var xobjects = resources.Get("XObject") as Dict;
            if (xobjects != null)
            {
                foreach (string key in xobjects.GetKeys())
                {
                    var form = xobjects.Get(key) as BaseStream;
                    if (form == null || form.Dict == null || !Primitives.IsName(form.Dict.Get("Subtype"), "Form")) continue;
                    if (form.Dict.ObjId != null && !seen.Add("form:" + form.Dict.ObjId)) continue;
                    Collect(form.Dict.Get("Resources") as Dict, file, factory, global, local, seen, result, depth + 1);
                }
            }
        }

        private static void Add(object shading, Dict resources, PdfFile file, PdfFunctionFactory factory,
            GlobalColorSpaceCache global, LocalColorSpaceCache local, HashSet<string> seen, List<ShadingIR> result)
        {
            if (shading == null) return;
            var s = shading as BaseStream;
            Dict d = s != null ? s.Dict : shading as Dict;
            if (d != null && d.ObjId != null && !seen.Add("sh:" + d.ObjId)) return;
            BaseShading parsed = Pattern.ParseShading(shading, file.Xref, resources, factory, global, local);
            var fn = parsed as FunctionBasedShading;
            if (fn != null)
            {
                result.Add(fn.GetIR(fn.GetSamplingGrid(new double[] { 0.25, 0, 0, 0.25, 0, 0 })));
            }
            else
            {
                result.Add(parsed.GetIR());
            }
        }

        private static List<ShadingIR> Shadings(string name)
        {
            PdfFile file = PdfFile.Open(Corpus.ReadPdf(name));
            var factory = new PdfFunctionFactory(file.Xref);
            var global = new GlobalColorSpaceCache();
            var local = new LocalColorSpaceCache();
            var seen = new HashSet<string>();
            var result = new List<ShadingIR>();
            for (int i = 0; i < file.Catalog.NumPages; i++)
            {
                Collect(file.Catalog.GetPage(i).Resources, file, factory, global, local, seen, result, 0);
            }
            return result;
        }

        private static void Extend(double[] e, double x, double y)
        {
            e[0] = Math.Min(e[0], x); e[1] = Math.Min(e[1], y); e[2] = Math.Max(e[2], x); e[3] = Math.Max(e[3], y);
        }

        /// <summary>Maps the union of the shadings' extents to the 200 x 200 bitmap (y up).</summary>
        private static CfxMatrix Fit(List<ShadingIR> irs)
        {
            double[] e = { double.MaxValue, double.MaxValue, -double.MaxValue, -double.MaxValue };
            foreach (ShadingIR ir in irs)
            {
                var ra = ir as RadialAxialShadingIR;
                var mesh = ir as MeshShadingIR;
                if (ra != null)
                {
                    double r0 = ra.R0 ?? 0, r1 = ra.R1 ?? 0;
                    Extend(e, ra.P0[0] - r0, ra.P0[1] - r0); Extend(e, ra.P0[0] + r0, ra.P0[1] + r0);
                    Extend(e, ra.P1[0] - r1, ra.P1[1] - r1); Extend(e, ra.P1[0] + r1, ra.P1[1] + r1);
                }
                else if (mesh != null)
                {
                    Extend(e, mesh.Bounds[0], mesh.Bounds[1]); Extend(e, mesh.Bounds[2], mesh.Bounds[3]);
                }
            }
            if (e[0] > e[2]) return CfxMatrix.Identity;
            double w = Math.Max(e[2] - e[0], 1e-3), h = Math.Max(e[3] - e[1], 1e-3);
            double s = 180 / Math.Max(w, h);
            return new CfxMatrix((float)s, 0, 0, (float)-s, (float)(10 - e[0] * s), (float)(190 + e[1] * s));
        }

        private static string Checksum(DibBitmap b)
        {
            using (SHA256 sha = SHA256.Create())
            {
                return BitConverter.ToString(sha.ComputeHash(b.GetBuffer(), 0, b.Height * (int)b.Pitch)).Replace("-", "").Substring(0, 16);
            }
        }

        private static int CountNonWhite(DibBitmap t)
        {
            int n = 0;
            for (int y = 0; y < t.Height; y++)
                for (int x = 0; x < t.Width; x++)
                    if (Px(t, x, y) != White) n++;
            return n;
        }

        public static IEnumerable<object[]> Files
        {
            get
            {
                string[] files =
                {
                    "alphatrans.pdf", "axial_shading_many_inputs.pdf", "coons-allflags-withfunction.pdf",
                    "function_based_shading_cmyk.pdf", "issue18816.pdf", "issue2948.pdf", "issue6231_1.pdf", "issue6296.pdf",
                    "issue8565.pdf", "perf_shadings_axial_radial.pdf", "perf_shadings_function_based.pdf",
                    "perf_shadings_mesh_patches.pdf", "perf_shadings_mesh_triangles.pdf", "perf_transparency_soft_masks.pdf",
                    "radial_gradients.pdf", "shading_extend.pdf", "ShowText-ShadingPattern.pdf",
                    "tensor-allflags-withfunction.pdf", "tiling_shading_ctm.pdf"
                };
                foreach (string f in files) yield return new object[] { f };
            }
        }

        [Theory]
        [MemberData(nameof(Files))]
        public void CorpusShadingsPaintWithTheRecordedChecksum(string name)
        {
            List<ShadingIR> irs = Shadings(name);
            DibBitmap t = Bitmap(200, 200, FxDibFormat.Bgra, White);
            var painter = new ShadingPainter();
            CfxMatrix m = Fit(irs);
            int count = 0;
            foreach (ShadingIR ir in irs)
            {
                painter.PaintShading(t, ir, m, PaintTestUtil.Clip(t), 1, true, true);
                count++;
            }
            if (irs.Exists(ir => !(ir is DummyShadingIR)))
            {
                Assert.True(CountNonWhite(t) > 0, name + ": nothing was painted");
            }
            string sum = name + ":" + count + ":" + Checksum(t);
            string expected;
            if (!Checksums.TryGetValue(name, out expected))
            {
                throw new Xunit.Sdk.XunitException("No recorded checksum: " + sum);
            }
            Assert.Equal(expected, count + ":" + Checksum(t));
        }

        [Theory]
        [InlineData("coons-allflags-withfunction.pdf", "Mesh", 6)]
        [InlineData("tensor-allflags-withfunction.pdf", "Mesh", 7)]
        [InlineData("function_based_shading_cmyk.pdf", "Mesh", 1)]
        [InlineData("perf_shadings_mesh_triangles.pdf", "Mesh", 4)]
        [InlineData("radial_gradients.pdf", "RadialAxial", 0)]
        [InlineData("shading_extend.pdf", "RadialAxial", 0)]
        public void CorpusFilesContainTheExpectedShadingKinds(string name, string kind, int meshType)
        {
            bool found = false;
            foreach (ShadingIR ir in Shadings(name))
            {
                var mesh = ir as MeshShadingIR;
                if (ir.Kind == kind && (mesh == null || mesh.ShadingType == meshType)) found = true;
            }
            Assert.True(found, name + " should contain a " + kind + " shading" + (meshType > 0 ? " of type " + meshType : ""));
        }
    }
}
