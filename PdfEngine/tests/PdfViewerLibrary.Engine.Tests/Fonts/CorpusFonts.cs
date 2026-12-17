// Finds embedded font programs (FontFile, FontFile3 /Type1C and /CIDFontType0C) in corpus PDFs through the
// engine's PdfFile/Catalog: page /Resources /Font dictionaries, their /FontDescriptor and the font file streams.
using System;
using System.Collections.Generic;
using System.IO;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Fonts;

namespace PdfViewerLibrary.Engine.Tests.Fonts
{
    internal enum FontProgramKind
    {
        Type1,
        Type1C,
        CIDFontType0C,
    }

    internal sealed class CorpusFont
    {
        public string File;
        public string ResourceName;
        public int PageIndex;
        public FontProgramKind Kind;

        /// <summary>The simple font dict, or the Type0 font dict.</summary>
        public Dict FontDict;

        /// <summary>The simple font dict, or the CIDFont descendant.</summary>
        public Dict Font;

        public Dict Descriptor;
        public byte[] Program;
        public int Length1;
        public int Length2;

        public bool Composite { get { return Kind == FontProgramKind.CIDFontType0C || FontDict != Font; } }

        public BaseStream NewStream()
        {
            return new PdfViewerLibrary.Engine.Core.Stream(Program);
        }

        /// <summary>Font properties as pdf.js' <c>translateFont</c> would prepare them for these data structures.</summary>
        public FontProperties NewProperties()
        {
            var p = new FontProperties { LoadedName = File + "/" + ResourceName, Composite = Composite, Length1 = Length1, Length2 = Length2 };
            object flags = Descriptor.Get("Flags");
            if (flags is int) p.Flags = (int)flags;
            var bbox = Descriptor.Get("FontBBox") as List<object>;
            if (bbox != null && bbox.Count == 4)
            {
                p.Bbox = new double[4];
                for (int i = 0; i < 4; i++) p.Bbox[i] = PdfNumber.ToDouble(Resolve(bbox[i]));
            }
            if (!Composite)
            {
                object fc = FontDict.Get("FirstChar");
                object lc = FontDict.Get("LastChar");
                p.FirstChar = fc is int ? (int)fc : 0;
                p.LastChar = lc is int ? (int)lc : 255;
                var widths = FontDict.Get("Widths") as List<object>;
                if (widths != null)
                {
                    for (int i = 0; i < widths.Count; i++)
                    {
                        object w = Resolve(widths[i]);
                        if (PdfNumber.IsNumber(w)) p.Widths[p.FirstChar + i] = PdfNumber.ToDouble(w);
                    }
                }
                object enc = FontDict.Get("Encoding");
                var encName = enc as Name;
                if (encName != null) p.BaseEncodingName = encName.Value;
                var encDict = enc as Dict;
                if (encDict != null)
                {
                    var baseName = encDict.Get("BaseEncoding") as Name;
                    if (baseName != null) p.BaseEncodingName = baseName.Value;
                    var diffs = encDict.Get("Differences") as List<object>;
                    if (diffs != null)
                    {
                        p.Differences = new Dictionary<int, string>();
                        int code = 0;
                        foreach (object d in diffs)
                        {
                            object v = Resolve(d);
                            if (v is int) code = (int)v;
                            else if (v is Name) p.Differences[code++] = ((Name)v).Value;
                        }
                    }
                }
            }
            return p;
        }

        private object Resolve(object o)
        {
            var r = o as Ref;
            return r != null ? Descriptor.Xref.Fetch(r) : o;
        }
    }

    internal static class CorpusFonts
    {
        public static List<CorpusFont> Find(string fileName, int maxPages = 2)
        {
            var result = new List<CorpusFont>();
            PdfFile file = PdfFile.Open(Corpus.ReadPdf(fileName), null);
            int n = Math.Min(file.Catalog.NumPages, maxPages);
            var seen = new HashSet<string>();
            for (int i = 0; i < n; i++)
            {
                Dict resources = file.Catalog.GetPage(i).Resources;
                Dict fonts = resources != null ? resources.Get("Font") as Dict : null;
                if (fonts == null) continue;
                foreach (string key in fonts.GetKeys())
                {
                    Dict fontDict = fonts.Get(key) as Dict;
                    if (fontDict == null) continue;
                    Dict font = fontDict;
                    var subtype = fontDict.Get("Subtype") as Name;
                    if (subtype != null && subtype.Value == "Type0")
                    {
                        var descendants = fontDict.Get("DescendantFonts") as List<object>;
                        if (descendants == null || descendants.Count == 0) continue;
                        var r = descendants[0] as Ref;
                        font = (r != null ? file.Xref.Fetch(r) : descendants[0]) as Dict;
                        if (font == null) continue;
                    }
                    Dict descriptor = font.Get("FontDescriptor") as Dict;
                    if (descriptor == null) continue;

                    FontProgramKind kind;
                    BaseStream stream;
                    if (descriptor.GetRaw("FontFile") != null)
                    {
                        stream = descriptor.Get("FontFile") as BaseStream;
                        kind = FontProgramKind.Type1;
                    }
                    else if (descriptor.GetRaw("FontFile3") != null)
                    {
                        stream = descriptor.Get("FontFile3") as BaseStream;
                        if (stream == null || stream.Dict == null) continue;
                        var sub = stream.Dict.Get("Subtype") as Name;
                        if (sub == null) continue;
                        if (sub.Value == "Type1C") kind = FontProgramKind.Type1C;
                        else if (sub.Value == "CIDFontType0C") kind = FontProgramKind.CIDFontType0C;
                        else continue;
                    }
                    else
                    {
                        continue;
                    }
                    if (stream == null) continue;

                    string id = descriptor.ObjId ?? (fileName + key);
                    if (!seen.Add(id + "/" + kind)) continue;
                    object l1 = stream.Dict != null ? stream.Dict.Get("Length1") : null;
                    object l2 = stream.Dict != null ? stream.Dict.Get("Length2") : null;
                    result.Add(new CorpusFont
                    {
                        File = fileName,
                        ResourceName = key,
                        PageIndex = i,
                        Kind = kind,
                        FontDict = fontDict,
                        Font = font,
                        Descriptor = descriptor,
                        Program = stream.GetBytes(),
                        Length1 = l1 is int ? (int)l1 : 0,
                        Length2 = l2 is int ? (int)l2 : 0,
                    });
                }
            }
            return result;
        }

        public static IEnumerable<string> AllFiles()
        {
            foreach (string path in Directory.GetFiles(Corpus.PdfsDir(), "*.pdf")) yield return Path.GetFileName(path);
        }
    }
}
