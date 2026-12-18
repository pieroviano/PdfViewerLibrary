// Test helpers: builds small PDF files whose byte offsets are computed, so xref tables are exact.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Tests.Xref
{
    /// <summary>Accumulates a PDF as a Latin-1 string (one char per byte) and records object offsets.</summary>
    internal sealed class SyntheticPdf
    {
        private readonly StringBuilder _sb = new StringBuilder();
        private readonly Dictionary<int, int> _offsets = new Dictionary<int, int>();

        public int Position { get { return _sb.Length; } }

        public SyntheticPdf Raw(string s)
        {
            _sb.Append(s);
            return this;
        }

        /// <summary>Writes "num 0 obj body endobj" and records its offset.</summary>
        public SyntheticPdf Obj(int num, string body)
        {
            _offsets[num] = _sb.Length;
            _sb.Append(num).Append(" 0 obj\n").Append(body).Append("\nendobj\n");
            return this;
        }

        public int OffsetOf(int num) { return _offsets[num]; }

        /// <summary>Writes a stream object (no filter) with the right /Length.</summary>
        public SyntheticPdf StreamObj(int num, string dictEntries, string data)
        {
            return Obj(num, "<< " + dictEntries + " /Length " + data.Length + " >>\nstream\n" + data + "\nendstream");
        }

        /// <summary>Writes a classic table for <paramref name="first"/>..first+count-1 using the recorded offsets; returns its offset.</summary>
        public int XrefTable(int first, int count, int shiftOffsets = 0, bool includeFreeHead = true)
        {
            int start = _sb.Length;
            _sb.Append("xref\n").Append(first).Append(' ').Append(count).Append('\n');
            for (int i = first; i < first + count; i++)
            {
                if (i == 0 && includeFreeHead)
                {
                    _sb.Append("0000000000 65535 f \n");
                }
                else
                {
                    _sb.Append((_offsets[i] + shiftOffsets).ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
                }
            }
            return start;
        }

        public SyntheticPdf Trailer(string dictBody)
        {
            _sb.Append("trailer\n<< ").Append(dictBody).Append(" >>\n");
            return this;
        }

        public SyntheticPdf StartXref(int offset)
        {
            _sb.Append("startxref\n").Append(offset).Append("\n%%EOF\n");
            return this;
        }

        public override string ToString() { return _sb.ToString(); }
        public byte[] ToBytes() { return CoreUtils.StringToBytes(_sb.ToString()); }

        public const string Catalog = "<< /Type /Catalog /Pages 2 0 R >>";
        public const string Pages = "<< /Type /Pages /Kids [3 0 R] /Count 1 >>";
        public const string Page = "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] >>";

        /// <summary>Header plus catalog, pages and one page as objects 1..3.</summary>
        public static SyntheticPdf Basic(string version = "1.4")
        {
            return new SyntheticPdf().Raw("%PDF-" + version + "\n%\xE2\xE3\xCF\xD3\n")
                .Obj(1, Catalog).Obj(2, Pages).Obj(3, Page);
        }

        /// <summary>A complete classic-table file with objects 1..3.</summary>
        public static SyntheticPdf Classic(int shiftOffsets = 0)
        {
            SyntheticPdf pdf = Basic();
            int xref = pdf.XrefTable(0, 4, shiftOffsets);
            pdf.Trailer("/Size 4 /Root 1 0 R").StartXref(xref);
            return pdf;
        }
    }
}
