using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using PdfViewerLibrary.Engine.Text;

namespace PdfViewerLibrary.Engine.Tests.Text
{
    /// <summary>A recorded word of the reference engine (words-NNN.json).</summary>
    internal sealed class RefWord
    {
        public string Text;
        public int X, Y, Width, Height;
        public string FontName;
        public double FontSize;
        public int Color;
        public int Length;
    }

    /// <summary>One recorded page: the words and the page text.</summary>
    internal sealed class RefPage
    {
        public string Doc;
        public int Number;
        public List<RefWord> Words;
        public string Text;
        public bool FirstWordRepaired;
        public TextPageGeometry Geometry;
    }

    /// <summary>Reads the recorded text outputs and rebuilds a character level input from the recorded words.</summary>
    internal static class ReferenceText
    {
        public static string[] Documents()
        {
            string dir = Corpus.ReferenceDir();
            List<string> docs = new List<string>();
            foreach (string d in Directory.GetDirectories(dir))
            {
                string[] pages = Directory.GetFiles(d, "page-*.txt");
                if (pages.Length > 0) docs.Add(Path.GetFileName(d));
            }
            docs.Sort(StringComparer.Ordinal);
            return docs.ToArray();
        }

        public static List<RefPage> Pages(string doc)
        {
            string dir = Path.Combine(Corpus.ReferenceDir(), doc);
            List<RefPage> list = new List<RefPage>();
            Dictionary<int, TextPageGeometry> geometries = new Dictionary<int, TextPageGeometry>();
            string docJson = Path.Combine(dir, "document.json");
            if (File.Exists(docJson))
            {
                JObject docObj = JObject.Parse(File.ReadAllText(docJson, new UTF8Encoding(false)));
                JArray pg = docObj["pages"] as JArray;
                if (pg != null)
                {
                    foreach (JToken t in pg)
                    {
                        if (t["widthPoints"] == null) continue;
                        geometries[(int)t["index"]] = new TextPageGeometry((double)t["widthPoints"], (double)t["heightPoints"], (int)t["rotation"]);
                    }
                }
            }
            string[] files = Directory.GetFiles(dir, "page-*.txt");
            Array.Sort(files, StringComparer.Ordinal);
            foreach (string f in files)
            {
                string name = Path.GetFileNameWithoutExtension(f);
                int n = int.Parse(name.Substring(5), CultureInfo.InvariantCulture);
                string wf = Path.Combine(dir, "words-" + name.Substring(5) + ".json");
                if (!File.Exists(wf)) continue;
                RefPage p = new RefPage();
                p.Doc = doc;
                p.Number = n;
                p.Text = File.ReadAllText(f, new UTF8Encoding(false));
                p.Geometry = geometries.ContainsKey(n) ? geometries[n] : default(TextPageGeometry);
                p.Words = new List<RefWord>();
                JArray arr = JArray.Parse(File.ReadAllText(wf, new UTF8Encoding(false)));
                foreach (JToken t in arr)
                {
                    string text = (string)t["text"];
                    if (string.IsNullOrEmpty(text)) continue;
                    JToken b = t["bounds"];
                    RefWord w = new RefWord();
                    w.Text = text;
                    w.X = (int)b["x"];
                    w.Y = (int)b["y"];
                    w.Width = (int)b["width"];
                    w.Height = (int)b["height"];
                    w.FontName = (string)t["fontName"];
                    w.FontSize = (double)t["fontSize"];
                    w.Length = (int)t["length"];
                    string col = (string)t["color"];
                    w.Color = col != null && col.Length == 7 ? int.Parse(col.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture) : 0;
                    p.Words.Add(w);
                }
                list.Add(p);
            }
            return list;
        }

        public static string ReadExport(string doc, bool phys)
        {
            string f = Path.Combine(Corpus.ReferenceDir(), doc, phys ? "export-text-physlayout.txt" : "export-text.txt");
            return File.Exists(f) ? File.ReadAllText(f, new UTF8Encoding(false)) : null;
        }

        private static int Indent(string l)
        {
            int i = 0;
            while (i < l.Length && l[i] == ' ') i++;
            return i;
        }

        // The reference WordList omits the first word of the page (known defect). Put it back, taking its text and
        // indentation from the page text and placing it left of (or above) the first remaining word.
        public static void RepairFirstWord(RefPage p)
        {
            if (p.Words.Count == 0) return;
            // Repair in the frame where the main text direction runs left to right.
            int turn = MainDirection(p) * 90;
            double dw = p.Geometry.Width, dh = p.Geometry.Height;
            if (p.Geometry.Rotation % 180 != 0) { dw = p.Geometry.Height; dh = p.Geometry.Width; }
            TextPageGeometry g = turn % 180 == 0 ? new TextPageGeometry(dw, dh, turn) : new TextPageGeometry(dh, dw, turn);
            List<RefWord> words = p.Words;
            if (g.Rotation != 0)
            {
                words = new List<RefWord>();
                foreach (RefWord w in p.Words) words.Add(ToFrame(w, g));
            }
            RefWord nw = RepairCore(p.Text, words);
            if (nw == null) return;
            if (g.Rotation != 0) nw = FromFrame(nw, g);
            p.Words.Insert(0, nw);
            p.FirstWordRepaired = true;
        }

        private static RefWord ToFrame(RefWord w, TextPageGeometry g)
        {
            double u0, v0, u1, v1;
            g.ToUnrotated(w.X, w.Y, out u0, out v0);
            g.ToUnrotated(w.X + w.Width, w.Y + w.Height, out u1, out v1);
            RefWord r = new RefWord();
            r.Text = w.Text; r.FontName = w.FontName; r.FontSize = w.FontSize; r.Length = w.Length; r.Color = w.Color;
            r.X = (int)Math.Floor(Math.Min(u0, u1));
            r.Y = (int)Math.Floor(Math.Min(v0, v1));
            r.Width = (int)Math.Abs(u1 - u0);
            r.Height = (int)Math.Abs(v1 - v0);
            return r;
        }

        private static RefWord FromFrame(RefWord f, TextPageGeometry g)
        {
            double wd = g.Rotation % 180 == 0 ? g.Width : g.Height, hd = g.Rotation % 180 == 0 ? g.Height : g.Width;
            RefWord r = new RefWord();
            r.Text = f.Text; r.FontName = f.FontName; r.FontSize = f.FontSize; r.Length = f.Length; r.Color = f.Color;
            double u0 = f.X, v0 = f.Y, fw = f.Width, fh = f.Height;
            switch (g.Rotation)
            {
                case 90: r.X = (int)(wd - (v0 + fh)); r.Y = (int)u0; r.Width = (int)fh; r.Height = (int)fw; break;
                case 180: r.X = (int)(wd - (u0 + fw)); r.Y = (int)(hd - (v0 + fh)); r.Width = (int)fw; r.Height = (int)fh; break;
                default: r.X = (int)v0; r.Y = (int)(hd - (u0 + fw)); r.Width = (int)fh; r.Height = (int)fw; break;
            }
            return r;
        }

        // x of the first word of another text line with the same indentation as the first one, or -1.
        private static int SameIndentX(string[] lines, List<int> text, int indent, List<RefWord> words)
        {
            for (int k = 1; k < text.Count; k++)
            {
                if (Indent(lines[text[k]]) != indent) continue;
                string tok = lines[text[k]].Trim().Split(' ')[0];
                int x = -1;
                foreach (RefWord w in words)
                {
                    if (w.Text != tok) continue;
                    if (x >= 0 && x != w.X) return -1;
                    x = w.X;
                }
                if (x >= 0) return x;
            }
            return -1;
        }

        private static RefWord RepairCore(string pageText, List<RefWord> words)
        {
            RefPage p = new RefPage();
            p.Text = pageText;
            p.Words = words;
            if (p.Words.Count == 0) return null;
            string[] lines = p.Text.Split(new[] { "\r\n" }, StringSplitOptions.None);
            List<int> text = new List<int>();
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Trim().Length > 0 && lines[i] != "\f") text.Add(i);
            }
            if (text.Count == 0) return null;
            string first = lines[text[0]];
            string[] toks = first.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int indent = Indent(first);
            int minOther = int.MaxValue;
            for (int k = 1; k < text.Count; k++) minOther = Math.Min(minOther, Indent(lines[text[k]]));
            int minX = int.MaxValue;
            foreach (RefWord w in p.Words) minX = Math.Min(minX, w.X);
            // Top row of the remaining words.
            int top = 0;
            for (int i = 1; i < p.Words.Count; i++)
            {
                if (p.Words[i].Y + p.Words[i].Height < p.Words[top].Y + p.Words[top].Height - 2) top = i;
            }
            double baseTop = p.Words[top].Y + p.Words[top].Height;
            List<RefWord> row = new List<RefWord>();
            foreach (RefWord w in p.Words)
            {
                if (Math.Abs(w.Y + w.Height - baseTop) <= 2) row.Add(w);
            }
            row.Sort(delegate (RefWord a, RefWord b) { return a.X.CompareTo(b.X); });
            RefWord a0 = row[0];
            RefWord nw = new RefWord();
            nw.FontName = a0.FontName;
            nw.FontSize = a0.FontSize;
            nw.Height = a0.Height;
            double cw = (a0.Width + 0.5) / Math.Max(1, a0.Text.Length);
            double sumW = 0; int sumN = 0;
            foreach (RefWord w in words) { sumW += w.Width + 0.5; sumN += Math.Max(1, w.Text.Length); }
            double pitchGuess = 0.95 * sumW / Math.Max(1, sumN);
            // Case 1: the missing word is the first word of the first line, which has other words.
            bool sameLine = toks.Length == row.Count + 1;
            if (sameLine)
            {
                for (int i = 0; i < row.Count; i++)
                {
                    if (toks[i + 1] != row[i].Text) sameLine = false;
                }
            }
            double gapPt = 0.25 * a0.FontSize;
            if (sameLine)
            {
                nw.Text = toks[0];
                nw.Y = a0.Y;
                int gapCols = 1;
                int afterFirst = first.IndexOf(toks[1], indent + toks[0].Length, StringComparison.Ordinal);
                if (afterFirst > 0) gapCols = afterFirst - indent - toks[0].Length;
                if (gapCols != 1) gapPt = gapCols * pitchGuess;
                nw.Width = (int)(cw * toks[0].Length);
                double natural = a0.X - gapPt - nw.Width;
                nw.X = minOther == int.MaxValue ? (int)natural : (int)(minX + (indent - minOther) * pitchGuess);
                if (nw.X >= a0.X - gapPt - 1) nw.X = (int)natural;
                int sameIndentX = SameIndentX(lines, text, indent, words);
                if (sameIndentX >= 0 && sameIndentX < a0.X - gapPt - 1) nw.X = sameIndentX;
                if (minOther != int.MaxValue || nw.X + nw.Width > a0.X - gapPt) nw.Width = Math.Max(1, (int)(a0.X - gapPt - nw.X));
            }
            else
            {
                // Case 2: the whole first line is the missing word; the second line must be the top row.
                if (toks.Length != 1 || text.Count < 2) return null;
                string[] second = lines[text[1]].Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (second.Length != row.Count) return null;
                for (int i = 0; i < row.Count; i++)
                {
                    if (second[i] != row[i].Text) return null;
                }
                int blanks = text[1] - text[0] - 1;
                nw.Text = toks[0];
                nw.Width = (int)(cw * toks[0].Length);
                nw.Y = a0.Y - (int)((1.6 + 0.9 * blanks) * a0.FontSize);
                nw.X = (int)(minX + (indent - minOther) * pitchGuess);
            }
            nw.Length = nw.Text.Length;
            return nw;
        }

        // Direction of a recorded word in the displayed page, guessed from its box: the shape of the multi-glyph
        // words gives the main direction of the page, the others are the exception.
        private static int MainDirection(RefPage p)
        {
            int vertical = 0, horizontal = 0;
            foreach (RefWord w in p.Words)
            {
                if (w.Text.Length < 2) continue;
                if (w.Height > 1.3 * w.Width) vertical += w.Text.Length;
                else if (w.Width > 1.3 * w.Height) horizontal += w.Text.Length;
            }
            if (vertical > horizontal) return p.Geometry.Rotation == 90 ? 1 : 3;
            return p.Geometry.Rotation == 180 ? 2 : 0;
        }

        private static int Direction(RefWord w, int main)
        {
            bool vertical = w.Text.Length > 1 && w.Height > 1.3 * w.Width;
            bool horizontal = w.Text.Length > 1 && w.Width > 1.3 * w.Height;
            bool mainVertical = main % 2 == 1;
            if (mainVertical) return horizontal ? 0 : main;
            return vertical ? 3 : main;
        }

        // Characters from words: equal widths per word, a space between words of a row closer than 0.7 em.
        public static List<TextChar> ToChars(RefPage p)
        {
            List<TextChar> chars = new List<TextChar>();
            int ordinary = MainDirection(p);
            RefWord prev = null;
            int prevDir = 0;
            foreach (RefWord w0 in p.Words)
            {
                RefWord w = w0;
                double fs = w.FontSize;
                if (fs < 2 && prev != null && prev.FontSize < 2 && Math.Abs(prev.Y - w.Y) <= 1)
                {
                    // Sub-pixel text: the integer bounds cannot place it, lay the words out one after the other.
                    w = new RefWord { Text = w0.Text, X = (int)Math.Ceiling(prev.X + prev.Width + 0.28 * fs), Y = w0.Y, Width = w0.Width, Height = w0.Height, FontName = w0.FontName, FontSize = w0.FontSize, Length = w0.Length, Color = w0.Color };
                }
                int dir = Direction(w, ordinary);
                double bx = w.X + 0.5, by = w.Y + 0.5, bw = w.Width + 0.5, bh = w.Height + 0.5;
                double baseline;
                switch (dir)
                {
                    case 1: baseline = bx + 0.2 * fs; break;
                    case 3: baseline = bx + bw - 0.2 * fs; break;
                    case 2: baseline = by + 0.2 * fs; break;
                    default: baseline = by + bh - 0.2 * fs; break;
                }
                bool vert = dir == 1 || dir == 3;
                double along = vert ? bh : bw;
                if (prev != null && prevDir == dir)
                {
                    double pbx = prev.X + 0.5, pby = prev.Y + 0.5, pbw = prev.Width + 0.5, pbh = prev.Height + 0.5;
                    double pbase;
                    switch (dir)
                    {
                        case 1: pbase = pbx + 0.2 * prev.FontSize; break;
                        case 3: pbase = pbx + pbw - 0.2 * prev.FontSize; break;
                        case 2: pbase = pby + 0.2 * prev.FontSize; break;
                        default: pbase = pby + pbh - 0.2 * prev.FontSize; break;
                    }
                    double gap, sx, sy, sw, sh;
                    switch (dir)
                    {
                        case 1: gap = by - (pby + pbh); sx = bx; sy = pby + pbh; sw = bw; sh = gap; break;
                        case 3: gap = pby - (by + bh); sx = bx; sy = by + bh; sw = bw; sh = gap; break;
                        case 2: gap = pbx - (bx + bw); sx = bx + bw; sy = by; sw = gap; sh = bh; break;
                        default: gap = bx - (pbx + pbw); sx = pbx + pbw; sy = by; sw = gap; sh = bh; break;
                    }
                    if (Math.Abs(pbase - baseline) <= 0.3 * Math.Min(fs, prev.FontSize) && gap <= 0.7 * prev.FontSize)
                    {
                        if (gap < 0.01) { gap = 0.01; sw = vert ? sw : gap; sh = vert ? gap : sh; }
                        TextChar sp = new TextChar(" ", sx, sy, Math.Max(sw, 0.01), Math.Max(sh, 0.01), fs);
                        sp.IsSpace = true;
                        sp.Rotation = dir;
                        sp.FontName = w.FontName;
                        sp.FontAverageWidth = TextFontMetrics.AverageWidth(w.FontName);
                        sp.Baseline = baseline;
                        chars.Add(sp);
                    }
                }
                List<string> elements = new List<string>();
                for (int k = 0; k < w.Text.Length; k++)
                {
                    string e = w.Text[k].ToString();
                    if (char.IsHighSurrogate(w.Text[k]) && k + 1 < w.Text.Length) { e += w.Text[k + 1]; k++; }
                    elements.Add(e);
                }
                int n = Math.Max(1, elements.Count);
                double step = along / n;
                for (int i = 0; i < elements.Count; i++)
                {
                    string s = elements[i];
                    double cx, cy, cwid, chei;
                    switch (dir)
                    {
                        case 1: cx = bx; cy = by + i * step; cwid = bw; chei = step; break;
                        case 3: cx = bx; cy = by + bh - (i + 1) * step; cwid = bw; chei = step; break;
                        case 2: cx = bx + bw - (i + 1) * step; cy = by; cwid = step; chei = bh; break;
                        default: cx = bx + i * step; cy = by; cwid = step; chei = bh; break;
                    }
                    TextChar c = new TextChar(s, cx, cy, cwid, chei, fs);
                    c.FontName = w.FontName;
                    c.FontAverageWidth = TextFontMetrics.AverageWidth(w.FontName);
                    c.Color = w.Color;
                    c.Rotation = dir;
                    c.Baseline = baseline;
                    chars.Add(c);
                }
                prev = w;
                prevDir = dir;
            }
            return chars;
        }
    }
}
