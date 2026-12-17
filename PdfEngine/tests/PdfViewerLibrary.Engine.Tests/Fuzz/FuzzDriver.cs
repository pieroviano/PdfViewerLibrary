// Drives a (possibly malformed) PDF through every parsing layer in scope of the hardening phase: PdfFile.Open, the
// catalog / outline / links / document info, every stream's filter chain, fonts (CFF, Type 1, TrueType, CMaps),
// functions, colour spaces, images and shadings. Every step is guarded on its own so a failure does not hide the next.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Fonts;
using PdfViewerLibrary.Engine.Functions;
using PdfViewerLibrary.Engine.Images;
using PdfViewerLibrary.Engine.Shading;

namespace PdfViewerLibrary.Engine.Tests.Fuzz
{
    internal sealed class FuzzDriver
    {
        private const int MaxObjects = 3000;
        private const int MaxPages = 6;
        private const int MaxTokens = 200000;

        private readonly List<FuzzFailure> _failures = new List<FuzzFailure>();
        private PdfFile _file;
        private IXRef _xref;
        private PdfFunctionFactory _factory;
        private GlobalColorSpaceCache _global;
        private LocalColorSpaceCache _local;
        private FontLoader _fonts;

        public static List<FuzzFailure> Run(byte[] data)
        {
            var d = new FuzzDriver();
            d.RunAll(data);
            return d._failures;
        }

        /// <summary>The failures that are bugs (everything but the engine's own exception types).</summary>
        public static List<FuzzFailure> Bugs(List<FuzzFailure> all)
        {
            var bugs = new List<FuzzFailure>();
            foreach (FuzzFailure f in all) if (!FuzzClassifier.IsAcceptable(f.Exception)) bugs.Add(f);
            return bugs;
        }

        private void Guard(string step, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                _failures.Add(new FuzzFailure { Step = step, Exception = ex });
            }
        }

        private void RunAll(byte[] data)
        {
            Guard("open", () => _file = PdfFile.Open(data));
            if (_file == null) return;
            _xref = _file.Xref;
            Guard("setup", () =>
            {
                _factory = new PdfFunctionFactory(_xref);
                _global = new GlobalColorSpaceCache();
                _local = new LocalColorSpaceCache();
                _fonts = new FontLoader(_xref);
            });
            if (_fonts == null) return;

            Guard("info", () =>
            {
                string v = _file.Version;
                string[] fp = _file.Fingerprints;
                DocumentInfo info = _file.DocumentInfo;
                bool lin = _file.IsLinearized;
                GC.KeepAlive(new object[] { v, fp, info, lin });
            });
            Catalog cat = null;
            int numPages = 0;
            Guard("catalog", () =>
            {
                cat = _file.Catalog;
                numPages = cat.NumPages;
            });
            if (cat != null) CatalogSteps(cat, numPages);
            ScanObjects();
        }

        private void CatalogSteps(Catalog cat, int numPages)
        {
            Guard("outline", () => WalkOutline(cat.DocumentOutline, 0));
            Guard("destinations", () =>
            {
                Dictionary<string, object> dests = cat.Destinations;
                int n = 0;
                foreach (string k in dests.Keys)
                {
                    cat.GetDestination(k);
                    if (++n > 50) break;
                }
            });
            Guard("pagelabels", () => GC.KeepAlive(cat.PageLabels));
            Guard("metadata", () => GC.KeepAlive(cat.Metadata));
            Guard("baseurl", () => GC.KeepAlive(cat.BaseUrl));
            var indexes = new List<int>();
            for (int i = 0; i < Math.Min(numPages, MaxPages); i++) indexes.Add(i);
            if (numPages > MaxPages) indexes.Add(numPages - 1);
            foreach (int index in indexes)
            {
                int idx = index;
                Page page = null;
                Guard("page " + idx, () => page = cat.GetPage(idx));
                if (page == null) continue;
                Guard("page-links " + idx, () => page.GetLinks());
                Guard("page-geometry " + idx, () => GC.KeepAlive(new object[] { page.MediaBox, page.CropBox, page.View, page.Rotate, page.UserUnit }));
                Guard("page-annots " + idx, () => GC.KeepAlive(page.Annotations));
                Guard("page-content " + idx, () =>
                {
                    var content = page.Content as BaseStream;
                    if (content != null) DecodeAndTokenize(content);
                    var list = page.Content as List<object>;
                    if (list != null)
                    {
                        foreach (object o in list)
                        {
                            var s = _xref.FetchIfRef(o) as BaseStream;
                            if (s != null) DecodeAndTokenize(s);
                        }
                    }
                });
                Guard("page-resources " + idx, () => WalkResources(page.Resources, 0));
                Guard("page-ref " + idx, () =>
                {
                    if (page.Ref != null) cat.GetPageIndex(page.Ref);
                });
            }
        }

        private void WalkOutline(List<OutlineItem> items, int depth)
        {
            if (items == null || depth > 200) return;
            int n = 0;
            foreach (OutlineItem item in items)
            {
                GC.KeepAlive(item);
                if (++n > 2000) break;
            }
        }

        private byte[] DecodeAndTokenize(BaseStream stream)
        {
            stream.Reset();
            byte[] bytes = stream.GetBytes();
            Tokenize(bytes);
            return bytes;
        }

        // Runs the lexer/parser over arbitrary bytes, like a content stream reader would.
        private void Tokenize(byte[] bytes)
        {
            if (bytes.Length > 2 * 1024 * 1024) return;
            Guard("tokenize", () =>
            {
                var parser = new Parser(new Lexer(new PdfViewerLibrary.Engine.Core.Stream(bytes)), _xref);
                for (int i = 0; i < MaxTokens; i++)
                {
                    object o;
                    try
                    {
                        o = parser.GetObj();
                    }
                    catch (PdfException)
                    {
                        continue;
                    }
                    if (ReferenceEquals(o, Primitives.EOF)) break;
                }
            });
        }

        // ---- the object scan: every object of the file is fetched, decoded and, by its shape, constructed ----

        private void ScanObjects()
        {
            int count = 0;
            Guard("entrycount", () => count = Math.Min(_file.Xref.EntryCount, MaxObjects));
            for (int i = 1; i < count; i++)
            {
                int num = i;
                XRefEntry entry = null;
                Guard("entry " + num, () => entry = _file.Xref.GetEntry(num));
                if (entry == null) continue;
                int gen = entry.Gen;
                Guard("object " + num, () =>
                {
                    object obj = _xref.Fetch(Ref.Get(num, gen));
                    Inspect(obj, 0, "object " + num);
                });
            }
        }

        private static readonly HashSet<string> ColorSpaceNames = new HashSet<string>
        {
            "ICCBased", "Indexed", "Separation", "DeviceN", "CalRGB", "CalGray", "Lab", "Pattern", "I", "DeviceRGB", "DeviceCMYK", "DeviceGray",
        };

        private void Inspect(object obj, int depth, string where)
        {
            if (depth > 8) return;
            var stream = obj as BaseStream;
            var dict = obj as Dict ?? (stream != null ? stream.Dict : null);
            if (stream != null) InspectStream(stream, dict, where);
            if (dict != null) InspectDict(dict, depth, where);
            var list = obj as List<object>;
            if (list != null)
            {
                Guard(where + " array", () =>
                {
                    if (list.Count > 0 && list.Count < 64)
                    {
                        var first = _xref.FetchIfRef(list[0]) as Name;
                        if (first != null && ColorSpaceNames.Contains(first.Value)) TryColorSpace(list, null, where);
                    }
                    for (int i = 0; i < Math.Min(list.Count, 40); i++)
                    {
                        object e = list[i];
                        if (!(e is Ref)) Inspect(e, depth + 1, where);
                    }
                });
            }
        }

        private void InspectStream(BaseStream stream, Dict dict, string where)
        {
            byte[] decoded = null;
            Guard(where + " decode", () => decoded = DecodeAndTokenizeIfSmall(stream));
            if (dict == null) return;
            var subtype = dict.Get("Subtype") as Name;
            var type = dict.Get("Type") as Name;
            if (subtype != null && subtype.Value == "Image")
            {
                Guard(where + " image", () => BuildImage(stream, new Dict(_xref)));
            }
            if (dict.Has("CMapName") || (type != null && type.Value == "CMap"))
            {
                Guard(where + " cmap", () =>
                {
                    stream.Reset();
                    CMapFactory.Create(stream);
                });
            }
            if (dict.Has("FunctionType"))
            {
                Guard(where + " function", () => UseFunction(_factory.Create(stream)));
            }
            if (dict.Has("ShadingType"))
            {
                Guard(where + " shading", () => UseShading(stream, new Dict(_xref)));
            }
        }

        private byte[] DecodeAndTokenizeIfSmall(BaseStream stream)
        {
            stream.Reset();
            byte[] bytes = stream.GetBytes();
            if (bytes.Length <= 512 * 1024) Tokenize(bytes);
            return bytes;
        }

        private void InspectDict(Dict dict, int depth, string where)
        {
            var type = dict.Get("Type") as Name;
            string t = type != null ? type.Value : null;
            if (dict.Has("FunctionType"))
            {
                Guard(where + " function-dict", () => UseFunction(_factory.Create(dict)));
            }
            if (dict.Has("ShadingType")) Guard(where + " shading-dict", () => UseShading(dict, new Dict(_xref)));
            if (t == "Font" || (dict.Has("BaseFont") && dict.Has("Subtype")))
            {
                Guard(where + " font", () => UseFont("F1", dict, new Dict(_xref)));
            }
            if (t == "FontDescriptor") Guard(where + " fontdescriptor", () => UseFontFiles(dict));
            if (dict.Has("Font") || dict.Has("XObject") || (dict.Has("ColorSpace") && dict.Get("ColorSpace") is Dict)
                || (dict.Has("Shading") && dict.Get("Shading") is Dict) || (dict.Has("Pattern") && dict.Get("Pattern") is Dict))
            {
                Guard(where + " resources", () => WalkResources(dict, 0));
            }
            else if (dict.Has("ColorSpace"))
            {
                Guard(where + " colorspace", () => TryColorSpace(dict.Get("ColorSpace"), null, where));
            }
            if (depth < 6)
            {
                Guard(where + " children", () =>
                {
                    int n = 0;
                    foreach (KeyValuePair<string, object> kv in dict.GetRawEntries())
                    {
                        if (kv.Value is Ref) continue;
                        if (kv.Value is Dict || kv.Value is List<object>) Inspect(kv.Value, depth + 1, where + "/" + kv.Key);
                        if (++n > 60) break;
                    }
                });
            }
        }

        // ---- resource dictionaries ----

        private void WalkResources(Dict res, int depth)
        {
            if (res == null || depth > 4) return;
            var fonts = res.Get("Font") as Dict;
            if (fonts != null)
            {
                int n = 0;
                foreach (string key in fonts.GetKeys())
                {
                    string k = key;
                    Guard("res-font " + k, () => UseFont(k, null, res));
                    if (++n > 40) break;
                }
            }
            var spaces = res.Get("ColorSpace") as Dict;
            if (spaces != null)
            {
                int n = 0;
                foreach (string key in spaces.GetKeys())
                {
                    string k = key;
                    Guard("res-colorspace " + k, () => TryColorSpace(Name.Get(k), res, "res-colorspace " + k));
                    if (++n > 40) break;
                }
            }
            var shadings = res.Get("Shading") as Dict;
            if (shadings != null)
            {
                int n = 0;
                foreach (string key in shadings.GetKeys())
                {
                    string k = key;
                    Guard("res-shading " + k, () => UseShading(shadings.GetRaw(k), res));
                    if (++n > 40) break;
                }
            }
            var patterns = res.Get("Pattern") as Dict;
            if (patterns != null)
            {
                int n = 0;
                foreach (string key in patterns.GetKeys())
                {
                    string k = key;
                    Guard("res-pattern " + k, () =>
                    {
                        object p = patterns.Get(k);
                        var pd = p as Dict ?? (p is BaseStream ? ((BaseStream)p).Dict : null);
                        if (pd != null && pd.Get("Shading") != null) UseShading(pd.GetRaw("Shading"), res);
                    });
                    if (++n > 40) break;
                }
            }
            var xobjects = res.Get("XObject") as Dict;
            if (xobjects != null)
            {
                int n = 0;
                foreach (string key in xobjects.GetKeys())
                {
                    string k = key;
                    Guard("res-xobject " + k, () =>
                    {
                        var s = xobjects.Get(k) as BaseStream;
                        if (s == null || s.Dict == null) return;
                        var sub = s.Dict.Get("Subtype") as Name;
                        if (sub == null) return;
                        if (sub.Value == "Image") BuildImage(s, res);
                        else if (sub.Value == "Form")
                        {
                            DecodeAndTokenizeIfSmall(s);
                            WalkResources(s.Dict.Get("Resources") as Dict, depth + 1);
                        }
                    });
                    if (++n > 40) break;
                }
            }
        }

        // ---- constructors ----

        private void UseFont(string name, object font, Dict resources)
        {
            TranslatedFont translated = _fonts.LoadFont(name, font, resources);
            if (translated == null) return;
            var f = translated.Font as Font;
            if (f != null)
            {
                var sb = new System.Text.StringBuilder();
                for (int c = 0; c < 256; c++) sb.Append((char)c);
                sb.Append("\u0100\u0200\u0300\u1234\uffff");
                f.CharsToGlyphs(sb.ToString());
            }
        }

        private void UseFontFiles(Dict descriptor)
        {
            foreach (string key in new[] { "FontFile", "FontFile2", "FontFile3" })
            {
                var s = descriptor.Get(key) as BaseStream;
                if (s == null) continue;
                string k = key;
                Guard("fontfile " + k, () =>
                {
                    s.Reset();
                    byte[] data = s.GetBytes();
                    if (data.Length > 4 * 1024 * 1024) return;
                    CompiledFont cf = FontRendererFactory.Create(data, null, true);
                    if (cf != null && cf.Glyphs != null)
                    {
                        int n = Math.Min(cf.Glyphs.Count, 300);
                        for (int g = 0; g < n; g++)
                        {
                            try
                            {
                                cf.CompileGlyph(cf.Glyphs[g], g);
                            }
                            catch (PdfException)
                            {
                            }
                        }
                    }
                });
            }
        }

        private void TryColorSpace(object cs, Dict res, string where)
        {
            ColorSpace space = ColorSpaceUtils.Parse(cs, _xref, res ?? new Dict(_xref), _factory, _global, _local);
            if (space == null) return;
            UseColorSpace(space);
        }

        private static void UseColorSpace(ColorSpace cs)
        {
            int comps = cs.NumComps;
            if (comps < 1 || comps > 64) return;
            double[][] samples =
            {
                new double[comps], Fill(comps, 0.5), Fill(comps, 1), Fill(comps, -1), Fill(comps, 300), Fill(comps, double.NaN),
            };
            foreach (double[] s in samples) cs.GetRgb(s, 0);
            var src = new byte[comps * 5];
            for (int i = 0; i < src.Length; i++) src[i] = (byte)(i * 53);
            var dest = new byte[5 * 4];
            cs.GetRgbBuffer(src, 0, 5, dest, 0, 8, 1);
            cs.GetColorMap(1);
        }

        private static double[] Fill(int n, double v)
        {
            var a = new double[n];
            for (int i = 0; i < n; i++) a[i] = v;
            return a;
        }

        private void UseFunction(PdfFunction fn)
        {
            if (fn == null) return;
            int n = fn.NumInputs;
            if (n < 1 || n > 32) return;
            foreach (double v in new[] { 0.0, 0.5, 1.0, -1.0, 1e9, double.NaN })
            {
                fn.Evaluate(Fill(n, v));
            }
        }

        private void UseShading(object shading, Dict res)
        {
            BaseShading s = Pattern.ParseShading(shading, _xref, res, _factory, _global, _local);
            if (s == null) return;
            var fb = s as FunctionBasedShading;
            ShadingIR ir = fb != null ? (ShadingIR)fb.GetIR(new[] { 8, 8 }) : s.GetIR();
            GC.KeepAlive(ir);
        }

        private void BuildImage(BaseStream image, Dict res)
        {
            PdfImage img = PdfImage.BuildImage(new PdfImageOptions
            {
                Xref = _xref,
                Res = res ?? new Dict(_xref),
                Image = image,
                IsInline = false,
                PdfFunctionFactory = _factory,
                GlobalColorSpaceCache = _global,
                LocalColorSpaceCache = _local,
            });
            if (img == null) return;
            ImageData data = img.CreateImageData();
            GC.KeepAlive(data);
        }
    }
}
