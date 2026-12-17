// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;
using System.Collections.Generic;
using System.Text;

namespace PdfEngine.ReferenceCompare
{
    public sealed class TextCompareResult
    {
        public bool Equal { get; set; }
        /// <summary>Unified diff (empty when equal).</summary>
        public string UnifiedDiff { get; set; }
        public int AddedLines { get; set; }
        public int RemovedLines { get; set; }
    }

    /// <summary>
    /// Text rules of ACCEPTANCE.md: exact match after line endings are normalised to \n. The normalised mode also
    /// collapses every whitespace run inside a line to one space, trims lines and drops blank lines.
    /// </summary>
    public static class TextComparer
    {
        const int MaxDpCells = 4000000;

        public static string NormalizeLineEndings(string s)
        {
            return (s ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n');
        }

        public static string NormalizeWhitespace(string s)
        {
            var lines = SplitLines(NormalizeLineEndings(s), true);
            return string.Join("\n", lines.ToArray());
        }

        static List<string> SplitLines(string text, bool normalize)
        {
            var result = new List<string>();
            if (text.Length == 0) return result;
            string[] parts = text.Split('\n');
            int count = parts.Length;
            if (!normalize && text.EndsWith("\n")) count--; // a final newline does not start another line
            for (int i = 0; i < count; i++)
            {
                string line = parts[i];
                if (normalize)
                {
                    var sb = new StringBuilder();
                    bool pendingSpace = false;
                    foreach (char c in line)
                    {
                        if (char.IsWhiteSpace(c)) { pendingSpace = sb.Length > 0; }
                        else { if (pendingSpace) { sb.Append(' '); pendingSpace = false; } sb.Append(c); }
                    }
                    line = sb.ToString();
                    if (line.Length == 0) continue;
                }
                result.Add(line);
            }
            return result;
        }

        public static TextCompareResult Compare(string expected, string actual, bool normalizeWhitespace = false,
            string expectedName = "expected", string actualName = "actual", int context = 3)
        {
            string e = NormalizeLineEndings(expected), a = NormalizeLineEndings(actual);
            var el = SplitLines(e, normalizeWhitespace);
            var al = SplitLines(a, normalizeWhitespace);
            bool equal = normalizeWhitespace ? SequenceEqual(el, al) : e == a;
            var result = new TextCompareResult { Equal = equal, UnifiedDiff = string.Empty };
            if (equal) return result;
            if (SequenceEqual(el, al))
            {
                // Same lines, different final newline.
                result.UnifiedDiff = "--- " + expectedName + "\n+++ " + actualName + "\n\\ final newline differs\n";
                return result;
            }
            var ops = BuildEditScript(el, al);
            foreach (var op in ops) { if (op.Kind == '-') result.RemovedLines++; else if (op.Kind == '+') result.AddedLines++; }
            result.UnifiedDiff = FormatUnified(ops, expectedName, actualName, context);
            return result;
        }

        static bool SequenceEqual(List<string> x, List<string> y)
        {
            if (x.Count != y.Count) return false;
            for (int i = 0; i < x.Count; i++) if (x[i] != y[i]) return false;
            return true;
        }

        struct Op
        {
            public char Kind; // ' ', '-', '+'
            public string Text;
            public Op(char k, string t) { Kind = k; Text = t; }
        }

        static List<Op> BuildEditScript(List<string> x, List<string> y)
        {
            int start = 0;
            while (start < x.Count && start < y.Count && x[start] == y[start]) start++;
            int endX = x.Count, endY = y.Count;
            while (endX > start && endY > start && x[endX - 1] == y[endY - 1]) { endX--; endY--; }

            var ops = new List<Op>();
            for (int i = 0; i < start; i++) ops.Add(new Op(' ', x[i]));
            int n = endX - start, m = endY - start;
            if ((long)(n + 1) * (m + 1) > MaxDpCells)
            {
                for (int i = start; i < endX; i++) ops.Add(new Op('-', x[i]));
                for (int j = start; j < endY; j++) ops.Add(new Op('+', y[j]));
            }
            else
            {
                // Longest common subsequence of the differing middle part.
                var lcs = new int[(n + 1) * (m + 1)];
                int w = m + 1;
                for (int i = n - 1; i >= 0; i--)
                    for (int j = m - 1; j >= 0; j--)
                        lcs[i * w + j] = x[start + i] == y[start + j]
                            ? lcs[(i + 1) * w + j + 1] + 1
                            : Math.Max(lcs[(i + 1) * w + j], lcs[i * w + j + 1]);
                int p = 0, q = 0;
                while (p < n && q < m)
                {
                    if (x[start + p] == y[start + q]) { ops.Add(new Op(' ', x[start + p])); p++; q++; }
                    else if (lcs[(p + 1) * w + q] >= lcs[p * w + q + 1]) { ops.Add(new Op('-', x[start + p])); p++; }
                    else { ops.Add(new Op('+', y[start + q])); q++; }
                }
                while (p < n) { ops.Add(new Op('-', x[start + p])); p++; }
                while (q < m) { ops.Add(new Op('+', y[start + q])); q++; }
            }
            for (int i = endX; i < x.Count; i++) ops.Add(new Op(' ', x[i]));
            return ops;
        }

        static string FormatUnified(List<Op> ops, string nameA, string nameB, int context)
        {
            var sb = new StringBuilder();
            sb.Append("--- ").Append(nameA).Append('\n').Append("+++ ").Append(nameB).Append('\n');
            // Line numbers (1-based) of every op in both files.
            int[] lineA = new int[ops.Count + 1], lineB = new int[ops.Count + 1];
            int la = 1, lb = 1;
            for (int i = 0; i < ops.Count; i++)
            {
                lineA[i] = la; lineB[i] = lb;
                if (ops[i].Kind != '+') la++;
                if (ops[i].Kind != '-') lb++;
            }
            int idx = 0;
            while (idx < ops.Count)
            {
                while (idx < ops.Count && ops[idx].Kind == ' ') idx++;
                if (idx >= ops.Count) break;
                int hs = Math.Max(0, idx - context);
                int last = idx; // last changed op of the hunk
                int scan = idx;
                while (scan < ops.Count)
                {
                    if (ops[scan].Kind != ' ') { last = scan; scan++; continue; }
                    int run = 0;
                    while (scan + run < ops.Count && ops[scan + run].Kind == ' ') run++;
                    if (scan + run >= ops.Count || run > 2 * context) break;
                    scan += run;
                }
                int he = Math.Min(ops.Count - 1, last + context);
                int ca = 0, cb = 0;
                for (int i = hs; i <= he; i++) { if (ops[i].Kind != '+') ca++; if (ops[i].Kind != '-') cb++; }
                sb.Append("@@ -").Append(ca == 0 ? lineA[hs] - 1 : lineA[hs]).Append(',').Append(ca)
                  .Append(" +").Append(cb == 0 ? lineB[hs] - 1 : lineB[hs]).Append(',').Append(cb).Append(" @@\n");
                for (int i = hs; i <= he; i++) sb.Append(ops[i].Kind).Append(ops[i].Text).Append('\n');
                idx = he + 1;
            }
            return sb.ToString();
        }
    }
}
