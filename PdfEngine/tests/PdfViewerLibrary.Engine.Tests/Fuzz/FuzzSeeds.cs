// Seed corpus of the fuzzer: the corpus PDFs as they are, normalised copies (simple filters removed), focused
// per-object documents (a font, an image, a shading, ... with everything it references; once decoded, once with the
// original filters so the decoders get real encoded input), a few synthetic documents, the built-in binary CMaps and the
// form documents (every fixture variant, corpus forms, and filled and saved outputs of them).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PdfViewerLibrary.Engine.Fonts;

namespace PdfViewerLibrary.Engine.Tests.Fuzz
{
    internal enum SeedKind
    {
        Raw,
        Normalized,
        FocusedDecoded,
        FocusedRaw,
        Synthetic,
        BinaryCMap,
        Form,
    }

    internal sealed class FuzzSeed
    {
        public string Name;
        public SeedKind Kind;
        public byte[] Data;
    }

    internal sealed class SeedSet
    {
        public readonly Dictionary<SeedKind, List<FuzzSeed>> ByKind = new Dictionary<SeedKind, List<FuzzSeed>>();

        // Percentage weight of each kind when a case picks its seed.
        private static readonly KeyValuePair<SeedKind, int>[] Weights =
        {
            new KeyValuePair<SeedKind, int>(SeedKind.Raw, 8),
            new KeyValuePair<SeedKind, int>(SeedKind.Normalized, 18),
            new KeyValuePair<SeedKind, int>(SeedKind.FocusedDecoded, 28),
            new KeyValuePair<SeedKind, int>(SeedKind.FocusedRaw, 22),
            new KeyValuePair<SeedKind, int>(SeedKind.Synthetic, 8),
            new KeyValuePair<SeedKind, int>(SeedKind.BinaryCMap, 4),
            new KeyValuePair<SeedKind, int>(SeedKind.Form, 12),
        };

        /// <summary>The PDFs of the PDFENGINE_FUZZ_CORPUS folder, or else the corpus of the manifest.</summary>
        public static string[] DefaultCorpusFiles()
        {
            string dir = Environment.GetEnvironmentVariable("PDFENGINE_FUZZ_CORPUS");
            if (!string.IsNullOrEmpty(dir)) return Directory.Exists(dir) ? Directory.GetFiles(dir, "*.pdf") : new string[0];
            return Corpus.CorpusPdfs();
        }

        public int Count
        {
            get
            {
                int n = 0;
                foreach (var l in ByKind.Values) n += l.Count;
                return n;
            }
        }

        private void Add(SeedKind kind, string name, byte[] data)
        {
            List<FuzzSeed> list;
            if (!ByKind.TryGetValue(kind, out list)) ByKind[kind] = list = new List<FuzzSeed>();
            list.Add(new FuzzSeed { Name = name, Kind = kind, Data = data });
        }

        public static SeedSet Load(string corpusDir)
        {
            return Load(Directory.Exists(corpusDir) ? Directory.GetFiles(corpusDir, "*.pdf") : new string[0]);
        }

        public static SeedSet Load(string[] corpusFiles)
        {
            var set = new SeedSet();
            string[] files = (string[])corpusFiles.Clone();
            Array.Sort(files, (a, b) => StringComparer.OrdinalIgnoreCase.Compare(Path.GetFileName(a), Path.GetFileName(b)));
            foreach (string f in files)
            {
                byte[] data = File.ReadAllBytes(f);
                string name = Path.GetFileName(f);
                if (data.Length <= 3 * 1024 * 1024) set.Add(SeedKind.Raw, name, data);
                byte[] norm = SafeNormalize(data);
                if (norm != null) set.Add(SeedKind.Normalized, name, norm);
                if (data.Length <= 8 * 1024 * 1024)
                {
                    int i = 0;
                    foreach (byte[] d in PdfNormalizer.ExtractFocused(data, true, 14, 300 * 1024)) set.Add(SeedKind.FocusedDecoded, name + "#" + i++, d);
                    i = 0;
                    foreach (byte[] d in PdfNormalizer.ExtractFocused(data, false, 14, 300 * 1024)) set.Add(SeedKind.FocusedRaw, name + "#" + i++, d);
                }
            }
            foreach (KeyValuePair<string, byte[]> s in Synthetic()) set.Add(SeedKind.Synthetic, s.Key, s.Value);
            foreach (KeyValuePair<string, byte[]> s in FormFuzzSeeds.Build()) set.Add(SeedKind.Form, s.Key, s.Value);
            try
            {
                foreach (string name in BuiltInCMaps.Names)
                {
                    CMapData d = BuiltInCMaps.Fetch(name);
                    if (d != null && d.Packed && d.Data.Length < 200000) set.Add(SeedKind.BinaryCMap, name, d.Data);
                }
            }
            catch (Exception)
            {
            }
            return set;
        }

        private static byte[] SafeNormalize(byte[] data)
        {
            try
            {
                return PdfNormalizer.Normalize(data);
            }
            catch (Exception)
            {
                return null;
            }
        }

        public FuzzSeed Pick(FuzzRng rng)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                int roll = rng.Next(100);
                SeedKind kind = SeedKind.Raw;
                int acc = 0;
                foreach (var w in Weights)
                {
                    acc += w.Value;
                    if (roll < acc) { kind = w.Key; break; }
                }
                List<FuzzSeed> list;
                if (ByKind.TryGetValue(kind, out list) && list.Count > 0) return list[rng.Next(list.Count)];
            }
            foreach (var l in ByKind.Values) if (l.Count > 0) return l[0];
            throw new InvalidOperationException("No fuzz seeds were found.");
        }

        // ---- synthetic documents exercising the parsers with plausible content ----

        private static byte[] A(string s) { return Encoding.GetEncoding(28591).GetBytes(s); }

        private static List<KeyValuePair<string, byte[]>> Synthetic()
        {
            var list = new List<KeyValuePair<string, byte[]>>();
            list.Add(new KeyValuePair<string, byte[]>("type0-widths", Doc(p =>
            {
                p.Add(10, "<< /Type /Font /Subtype /Type0 /BaseFont /Foo /Encoding /Identity-H /DescendantFonts [ 11 0 R ] /ToUnicode 14 0 R >>");
                p.Add(11, "<< /Type /Font /Subtype /CIDFontType2 /BaseFont /Foo /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> /FontDescriptor 12 0 R /DW 1000 /W [ 0 [ 500 600 ] 10 20 700 30 [ 400 ] ] /CIDToGIDMap /Identity >>");
                p.Add(12, "<< /Type /FontDescriptor /FontName /Foo /Flags 4 /FontBBox [ 0 0 1000 1000 ] /ItalicAngle 0 /Ascent 800 /Descent -200 /CapHeight 700 /StemV 80 >>");
                p.AddStream(14, "", A("/CIDInit /ProcSet findresource begin 12 dict begin begincmap /CMapName /Adobe-Identity-UCS def /CMapType 2 def\n1 begincodespacerange <0000> <FFFF> endcodespacerange\n2 beginbfrange <0000> <0005> <0041> <0010> <0012> [ <0061> <0062> <0063> ] endbfrange\n1 beginbfchar <0020> <0020> endbfchar endcmap end end"));
            })));
            list.Add(new KeyValuePair<string, byte[]>("simple-widths", Doc(p =>
            {
                p.Add(10, "<< /Type /Font /Subtype /TrueType /BaseFont /Bar /FirstChar 32 /LastChar 40 /Widths [ 250 300 350 400 450 500 550 600 650 ] /Encoding << /Type /Encoding /BaseEncoding /WinAnsiEncoding /Differences [ 32 /space /A /B 65 /uni0041 /g12 ] >> /FontDescriptor 12 0 R >>");
                p.Add(12, "<< /Type /FontDescriptor /FontName /Bar /Flags 32 /FontBBox [ -100 -200 1000 900 ] /ItalicAngle 0 /Ascent 800 /Descent -200 /CapHeight 700 /StemV 80 /MissingWidth 300 >>");
            })));
            list.Add(new KeyValuePair<string, byte[]>("functions", Doc(p =>
            {
                p.Add(10, "<< /FunctionType 2 /Domain [ 0 1 ] /C0 [ 0 0 0 ] /C1 [ 1 0.5 0.2 ] /N 1.5 >>");
                p.Add(11, "<< /FunctionType 3 /Domain [ 0 1 ] /Functions [ 10 0 R 10 0 R ] /Bounds [ 0.5 ] /Encode [ 0 1 1 0 ] >>");
                p.AddStream(12, "/FunctionType 4 /Domain [ 0 1 ] /Range [ 0 1 0 1 ]", A("{ dup 0.5 gt { 2 mul 1 exch sub } { 3 1 roll pop 0.25 } ifelse exch sin 360 div abs }"));
                p.AddStream(13, "/FunctionType 0 /Domain [ 0 1 0 1 ] /Range [ 0 1 0 1 0 1 ] /Size [ 3 3 ] /BitsPerSample 8 /Order 1 /Encode [ 0 2 0 2 ] /Decode [ 0 1 0 1 0 1 ]",
                    A("\x00\x10\x20\x30\x40\x50\x60\x70\x80\x90\xa0\xb0\xc0\xd0\xe0\xf0\xff\x01\x02\x03\x04\x05\x06\x07\x08\x09\x0a"));
            })));
            list.Add(new KeyValuePair<string, byte[]>("shadings", Doc(p =>
            {
                p.Add(10, "<< /FunctionType 2 /Domain [ 0 1 ] /C0 [ 1 0 0 ] /C1 [ 0 0 1 ] /N 1 >>");
                p.Add(11, "<< /ShadingType 2 /ColorSpace /DeviceRGB /Coords [ 0 0 100 100 ] /Function 10 0 R /Extend [ true false ] >>");
                p.Add(12, "<< /ShadingType 3 /ColorSpace /DeviceRGB /Coords [ 50 50 0 60 60 40 ] /Function 10 0 R /Extend [ true true ] /Domain [ 0 1 ] >>");
                p.AddStream(13, "/ShadingType 4 /ColorSpace /DeviceRGB /BitsPerCoordinate 8 /BitsPerComponent 8 /BitsPerFlag 8 /Decode [ 0 100 0 100 0 1 0 1 0 1 ]",
                    A("\x00\x00\x00\xff\x00\x00\x00\xff\x00\x00\xff\x00\x00\x80\xff\x00\x00\xff"));
                p.AddStream(14, "/ShadingType 5 /ColorSpace /DeviceGray /BitsPerCoordinate 8 /BitsPerComponent 8 /VerticesPerRow 2 /Decode [ 0 100 0 100 0 1 ]",
                    A("\x00\x00\x00\xff\x00\x80\x00\xff\x40\xff\xff\xff"));
                p.AddStream(15, "/ShadingType 6 /ColorSpace /DeviceGray /BitsPerCoordinate 8 /BitsPerComponent 8 /BitsPerFlag 8 /Decode [ 0 100 0 100 0 1 ]",
                    A("\x00\x00\x00\x00\x40\x00\x80\x00\xc0\x40\xc0\x80\xc0\xc0\xc0\xc0\x80\xc0\x40\xc0\x00\x80\x00\x40\x00\x10\x20\x30\x40"));
                p.Add(16, "<< /ShadingType 1 /ColorSpace /DeviceRGB /Domain [ 0 1 0 1 ] /Matrix [ 100 0 0 100 0 0 ] /Function 17 0 R >>");
                p.AddStream(17, "/FunctionType 4 /Domain [ 0 1 0 1 ] /Range [ 0 1 0 1 0 1 ]", A("{ 2 copy mul }"));
            })));
            list.Add(new KeyValuePair<string, byte[]>("colorspaces", Doc(p =>
            {
                p.Add(10, "[ /Indexed /DeviceRGB 3 <000000ff000000ff000000ff> ]");
                p.Add(11, "[ /Separation /Spot /DeviceCMYK 12 0 R ]");
                p.Add(12, "<< /FunctionType 2 /Domain [ 0 1 ] /C0 [ 0 0 0 0 ] /C1 [ 0 1 1 0 ] /N 1 >>");
                p.Add(13, "[ /Lab << /WhitePoint [ 0.95 1 1.09 ] /Range [ -100 100 -100 100 ] >> ]");
                p.Add(14, "[ /CalRGB << /WhitePoint [ 0.95 1 1.09 ] /Gamma [ 2.2 2.2 2.2 ] /Matrix [ 0.4 0.2 0.02 0.35 0.7 0.1 0.18 0.07 0.95 ] >> ]");
                p.Add(15, "[ /DeviceN [ /A /B ] /DeviceRGB 16 0 R << >> ]");
                p.AddStream(16, "/FunctionType 4 /Domain [ 0 1 0 1 ] /Range [ 0 1 0 1 0 1 ]", A("{ 2 copy add 2 div }"));
                p.AddStream(17, "/N 3 /Alternate /DeviceRGB", A("not really an icc profile at all, but longer than the header size to get past the first check ........................."));
            })));
            list.Add(new KeyValuePair<string, byte[]>("images", Doc(p =>
            {
                p.AddStream(10, "/Type /XObject /Subtype /Image /Width 4 /Height 4 /BitsPerComponent 8 /ColorSpace /DeviceRGB /Decode [ 1 0 1 0 1 0 ] /Mask [ 0 10 0 10 0 10 ]",
                    new byte[48]);
                p.AddStream(11, "/Type /XObject /Subtype /Image /Width 8 /Height 2 /BitsPerComponent 1 /ImageMask true /Decode [ 1 0 ]", new byte[] { 0xaa, 0x55 });
                p.AddStream(12, "/Type /XObject /Subtype /Image /Width 2 /Height 2 /BitsPerComponent 4 /ColorSpace [ /Indexed /DeviceGray 15 <00112233445566778899aabbccddeeff> ] /SMask 13 0 R",
                    new byte[] { 0x01, 0x23 });
                p.AddStream(13, "/Type /XObject /Subtype /Image /Width 2 /Height 2 /BitsPerComponent 8 /ColorSpace /DeviceGray", new byte[] { 1, 2, 3, 4 });
            })));
            return list;
        }

        private static byte[] Doc(Action<MiniPdf> fill)
        {
            var p = new MiniPdf();
            fill(p);
            p.Add(1, "<< /Type /Catalog /Pages 2 0 R >>");
            p.Add(2, "<< /Type /Pages /Kids [ 3 0 R ] /Count 1 >>");
            p.Add(3, "<< /Type /Page /Parent 2 0 R /MediaBox [ 0 0 200 200 ] /Resources << /Font << /F1 10 0 R >> >> >>");
            return p.Build("/Root 1 0 R");
        }
    }
}
