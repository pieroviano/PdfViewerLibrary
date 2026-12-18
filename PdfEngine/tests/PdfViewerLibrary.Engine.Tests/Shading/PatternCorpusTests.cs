using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Functions;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Shading;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Shading.ShadingTestHelpers;

namespace PdfViewerLibrary.Engine.Tests.Shading
{
    /// <summary>
    /// Parses every shading (resource /Shading entries and type 2 patterns, reached through pages, form XObjects
    /// and tiling patterns) of the corpus files tagged shading-N in corpus/manifest.json. The recorded checksums
    /// are those of this port (the corpus files are Apache-2.0, Copyright Mozilla Foundation).
    /// </summary>
    public class PatternCorpusTests
    {
        private sealed class Found
        {
            public string Where;
            public BaseShading Shading;
        }

        private static List<Found> ParseAll(string name)
        {
            PdfFile file = PdfFile.Open(Corpus.ReadPdf(name));
            var factory = new PdfFunctionFactory(file.Xref);
            var global = new GlobalColorSpaceCache();
            var local = new LocalColorSpaceCache();
            var seen = new HashSet<string>();
            var result = new List<Found>();
            int pages = file.Catalog.NumPages;
            for (int i = 0; i < pages; i++)
            {
                Dict resources = file.Catalog.GetPage(i).Resources;
                Walk(resources, "p" + (i + 1), file, factory, global, local, seen, result, 0);
            }
            return result;
        }

        private static string KeyOf(object o, string fallback)
        {
            var d = o as Dict;
            var s = o as BaseStream;
            string id = d != null ? d.ObjId : s != null && s.Dict != null ? s.Dict.ObjId : null;
            return id ?? fallback;
        }

        private static void Walk(Dict resources, string where, PdfFile file, PdfFunctionFactory factory,
            GlobalColorSpaceCache global, LocalColorSpaceCache local, HashSet<string> seen, List<Found> result, int depth)
        {
            if (resources == null || depth > 6) return;
            var shadings = resources.Get("Shading") as Dict;
            if (shadings != null)
            {
                foreach (string key in shadings.GetKeys())
                {
                    AddShading(shadings.Get(key), where + "/Sh/" + key, resources, file, factory, global, local, seen, result);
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
                        AddShading(dict.Get("Shading"), where + "/Pat/" + key, resources, file, factory, global, local, seen, result);
                    }
                    else if (pattern is BaseStream && seen.Add(KeyOf(pattern, where + "/Pat/" + key)))
                    {
                        Walk(dict.Get("Resources") as Dict, where + "/Pat/" + key, file, factory, global, local, seen, result, depth + 1);
                    }
                }
            }
            var gstates = resources.Get("ExtGState") as Dict;
            if (gstates != null)
            {
                foreach (string key in gstates.GetKeys())
                {
                    var gs = gstates.Get(key) as Dict;
                    var smask = gs != null ? gs.Get("SMask") as Dict : null;
                    var group = smask != null ? smask.Get("G") as BaseStream : null;
                    if (group == null || group.Dict == null || !seen.Add(KeyOf(group, where + "/GS/" + key))) continue;
                    Walk(group.Dict.Get("Resources") as Dict, where + "/GS/" + key, file, factory, global, local, seen, result, depth + 1);
                }
            }
            var xobjects = resources.Get("XObject") as Dict;
            if (xobjects != null)
            {
                foreach (string key in xobjects.GetKeys())
                {
                    var form = xobjects.Get(key) as BaseStream;
                    if (form == null || form.Dict == null) continue;
                    if (!Primitives.IsName(form.Dict.Get("Subtype"), "Form")) continue;
                    if (!seen.Add(KeyOf(form, where + "/X/" + key))) continue;
                    Walk(form.Dict.Get("Resources") as Dict, where + "/X/" + key, file, factory, global, local, seen, result, depth + 1);
                }
            }
        }

        private static void AddShading(object shading, string where, Dict resources, PdfFile file, PdfFunctionFactory factory,
            GlobalColorSpaceCache global, LocalColorSpaceCache local, HashSet<string> seen, List<Found> result)
        {
            if (shading == null) return;
            if (!seen.Add("sh:" + KeyOf(shading, where))) return;
            result.Add(new Found
            {
                Where = where,
                Shading = Pattern.ParseShading(shading, file.Xref, resources, factory, global, local)
            });
        }

        private static string Describe(BaseShading s)
        {
            return s is RadialAxialShading ? "axial/radial" : s is MeshShading ? "mesh" + ((MeshShading)s).ShadingTypeValue :
                s is FunctionBasedShading ? "function" : "dummy";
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
                return files.Select(f => new object[] { f });
            }
        }

        // file -> the kinds of its shadings and a checksum over all their IRs (this port's output, net48 = net8).
        private static readonly Dictionary<string, string> Expected = new Dictionary<string, string>
        {
            { "ShowText-ShadingPattern.pdf", "axial/radial=1 65d23b647a75116c" },
            { "alphatrans.pdf", "axial/radial=1 e17dafc75b455531" },
            { "axial_shading_many_inputs.pdf", "dummy=16 bfd97571eee01078" },
            { "coons-allflags-withfunction.pdf", "mesh6=1 730707483e3610d8" },
            { "function_based_shading_cmyk.pdf", "function=9 f23fdd61e7a00c39" },
            { "issue18816.pdf", "axial/radial=2,mesh6=1,mesh7=1 51a38c5397b84d4b" },
            { "issue2948.pdf", "mesh4=1 c950ba1e5f3289b2" },
            { "issue6231_1.pdf", "mesh5=1 6a3b5ea09dca823f" },
            { "issue6296.pdf", "axial/radial=1 64c6c09da441d2e0" },
            { "issue8565.pdf", "axial/radial=2 3c6eb1d0ee925b5a" },
            { "perf_shadings_axial_radial.pdf", "axial/radial=24 ab29f9f086309073" },
            { "perf_shadings_function_based.pdf", "function=2 d63073c93d7506aa" },
            { "perf_shadings_mesh_patches.pdf", "mesh6=1,mesh7=1 4a350bf917e717dd" },
            { "perf_shadings_mesh_triangles.pdf", "mesh4=1,mesh5=1 e05fe25c675c811e" },
            { "perf_transparency_soft_masks.pdf", "axial/radial=1 b76e6b4979329464" },
            { "radial_gradients.pdf", "axial/radial=24 b599164e20e687a6" },
            { "shading_extend.pdf", "axial/radial=4 8f6f1073891aadc5" },
            { "tensor-allflags-withfunction.pdf", "mesh7=1 c180121737e5f12f" },
            { "tiling_shading_ctm.pdf", "function=1 84c1d2743c523778" },
        };

        /// <summary>The shadings of a file are described by their kinds and one checksum over all their IRs.</summary>
        private static string Summary(List<Found> found)
        {
            var kinds = found.GroupBy(f => Describe(f.Shading)).OrderBy(g => g.Key).Select(g => g.Key + "=" + g.Count());
            var sb = new StringBuilder();
            foreach (Found f in found.OrderBy(f => f.Where, StringComparer.Ordinal))
            {
                sb.Append(IR(f.Shading).Let(Checksum));
            }
            return string.Join(",", kinds) + " " + Sha(sb.ToString());
        }

        private static ShadingIR IR(BaseShading s)
        {
            var fb = s as FunctionBasedShading;
            return fb != null ? fb.GetIR(fb.GetSamplingGrid(Identity)) : s.GetIR();
        }

        private static string Sha(string s)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                return Hex(sha.ComputeHash(Encoding.ASCII.GetBytes(s))).Substring(0, 16);
            }
        }

        [Theory]
        [MemberData(nameof(Files))]
        public void ShadingsParseToTheRecordedIR(string name)
        {
            List<Found> found = ParseAll(name);
            string summary = Summary(found);
            string probeDir = Environment.GetEnvironmentVariable("PATTERN_PROBE_DIR");
            if (!string.IsNullOrEmpty(probeDir))
            {
                File.AppendAllText(Path.Combine(probeDir, "probe-" + Environment.Version.Major + ".txt"),
                    "            { \"" + name + "\", \"" + summary + "\" },\r\n");
            }
            else
            {
                Assert.Equal(Expected[name], summary);
            }
        }

        [Theory]
        [MemberData(nameof(Files))]
        public void ShadingsHavePlausibleFiguresBoundsAndStops(string name)
        {
            List<Found> found = ParseAll(name);
            int dummies = found.Count(f => f.Shading is DummyShading);
            // axial_shading_many_inputs.pdf is the file whose 18-input functions pdf.js rejects.
            Assert.Equal(name == "axial_shading_many_inputs.pdf" ? 16 : 0, dummies);
            foreach (Found f in found)
            {
                ShadingIR ir = IR(f.Shading);
                var ra = ir as RadialAxialShadingIR;
                var mesh = ir as MeshShadingIR;
                if (ra != null)
                {
                    Assert.True(ra.ColorStops.Count >= 2, f.Where);
                    double previous = 0;
                    foreach (ColorStop stop in ra.ColorStops)
                    {
                        Assert.InRange(stop.Offset, 0, 1);
                        Assert.True(stop.Offset >= previous, f.Where + ": stops out of order");
                        previous = stop.Offset;
                        Assert.Matches("^(#[0-9a-f]{6}|transparent)$", stop.Color);
                    }
                    Assert.Equal(0, ra.ColorStops[0].Offset);
                    Assert.Equal(1, ra.ColorStops[ra.ColorStops.Count - 1].Offset);
                    Assert.Equal(ra.Type == "radial", ra.R0.HasValue);
                    Assert.Equal(2, ra.P0.Length);
                }
                else if (mesh != null)
                {
                    Assert.True(mesh.VertexCount > 0 && mesh.VertexCount % 3 == 0, f.Where);
                    Assert.Equal(mesh.VertexCount * 2, mesh.PosData.Length);
                    Assert.Equal(mesh.VertexCount * 4, mesh.ColData.Length);
                    double[] b = mesh.Bounds;
                    Assert.True(b[0] < b[2] && b[1] < b[3] && !double.IsInfinity(b[0]) && !double.IsInfinity(b[3]), f.Where);
                    for (int i = 0; i < mesh.VertexCount; i++)
                    {
                        Assert.InRange((double)mesh.PosData[i * 2], b[0] - 1e-3 * Math.Abs(b[0]) - 1e-3, b[2] + 1e-3 * Math.Abs(b[2]) + 1e-3);
                        Assert.InRange((double)mesh.PosData[i * 2 + 1], b[1] - 1e-3 * Math.Abs(b[1]) - 1e-3, b[3] + 1e-3 * Math.Abs(b[3]) + 1e-3);
                        Assert.Equal(0, mesh.ColData[i * 4 + 3]);
                    }
                    var ms = f.Shading as MeshShading;
                    if (ms != null)
                    {
                        int nCoords = ms.Coords.Length / 2, nColors = ms.Colors.Length / 4;
                        foreach (MeshFigure fig in ms.Figures)
                        {
                            Assert.All(fig.Coords, c => Assert.InRange(c, 0, nCoords - 1));
                            Assert.All(fig.Colors, c => Assert.InRange(c, 0, nColors - 1));
                            if (fig.Type == MeshFigureType.Lattice) Assert.True(fig.VerticesPerRow >= 2);
                            // Patches were turned into lattices.
                            Assert.NotEqual(MeshFigureType.Patch, fig.Type);
                        }
                    }
                }
            }
        }

        [Fact]
        public void TheCorpusHasAllSevenShadingTypes()
        {
            var kinds = new HashSet<string>();
            foreach (object[] f in Files)
            {
                foreach (Found x in ParseAll((string)f[0])) kinds.Add(Describe(x.Shading));
            }
            Assert.Equal(new[] { "axial/radial", "dummy", "function", "mesh4", "mesh5", "mesh6", "mesh7" }, kinds.OrderBy(k => k).ToArray());
        }
    }

    internal static class LetExtension
    {
        public static TResult Let<T, TResult>(this T value, Func<T, TResult> f)
        {
            return f(value);
        }
    }
}
