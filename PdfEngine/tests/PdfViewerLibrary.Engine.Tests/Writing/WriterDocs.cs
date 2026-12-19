// Test helpers: small hand-built PDF files with every xref flavour the incremental writer has to extend.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Tests.Writing
{
    public enum XRefKind
    {
        Table,
        Stream,
        ObjectStream,
        Hybrid,
    }

    internal static class WriterDocs
    {
        public const string Id = "0123456789abcdef";
        private const string Catalog = "<< /Type /Catalog /Pages 2 0 R >>";
        private const string Pages = "<< /Type /Pages /Kids [3 0 R] /Count 1 >>";
        private const string Page = "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] >>";
        private const string Info = "<< /Title (Original) /Producer (WriterTests) >>";

        private sealed class Builder
        {
            public readonly StringBuilder Sb = new StringBuilder();
            public readonly Dictionary<int, int> Offsets = new Dictionary<int, int>();

            public void Obj(int num, string body)
            {
                Offsets[num] = Sb.Length;
                Sb.Append(num).Append(" 0 obj\n").Append(body).Append("\nendobj\n");
            }

            public void StreamObj(int num, string dictEntries, string data)
            {
                Obj(num, "<< " + dictEntries + " /Length " + data.Length + " >>\nstream\n" + data + "\nendstream");
            }
        }

        private static string Entry(int type, int field2, int field3)
        {
            return new string((char)type, 1) + (char)(field2 >> 8) + (char)(field2 & 0xff) + (char)field3;
        }

        private static string IdEntry()
        {
            return "/ID [(" + Id + ") (" + Id + ")]";
        }

        public static byte[] Build(XRefKind kind, string prefix = "", string suffix = "")
        {
            var b = new Builder();
            b.Sb.Append("%PDF-1.5\n%\xE2\xE3\xCF\xD3\n");
            int startxref;
            switch (kind)
            {
                case XRefKind.Table:
                    b.Obj(1, Catalog); b.Obj(2, Pages); b.Obj(3, Page); b.Obj(4, Info);
                    startxref = b.Sb.Length;
                    b.Sb.Append("xref\n0 5\n0000000000 65535 f \n");
                    for (int i = 1; i <= 4; i++) b.Sb.Append(b.Offsets[i].ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
                    b.Sb.Append("trailer\n<< /Size 5 /Root 1 0 R /Info 4 0 R " + IdEntry() + " >>\n");
                    break;
                case XRefKind.Stream:
                {
                    b.Obj(1, Catalog); b.Obj(2, Pages); b.Obj(3, Page); b.Obj(4, Info);
                    startxref = b.Sb.Length;
                    string data = Entry(0, 0, 255);
                    for (int i = 1; i <= 4; i++) data += Entry(1, b.Offsets[i], 0);
                    data += Entry(1, startxref, 0);
                    b.StreamObj(5, "/Type /XRef /Size 6 /W [1 2 1] /Root 1 0 R /Info 4 0 R " + IdEntry(), data);
                    break;
                }
                case XRefKind.ObjectStream:
                {
                    // Catalog (1) and info (4) live in object stream 5; xref stream is 6.
                    b.Obj(2, Pages); b.Obj(3, Page);
                    string header = "1 0 4 " + (Catalog.Length + 1) + " ";
                    string content = header + Catalog + "\n" + Info;
                    b.StreamObj(5, "/Type /ObjStm /N 2 /First " + header.Length, content);
                    startxref = b.Sb.Length;
                    string data = Entry(0, 0, 255) + Entry(2, 5, 0) + Entry(1, b.Offsets[2], 0) + Entry(1, b.Offsets[3], 0) +
                        Entry(2, 5, 1) + Entry(1, b.Offsets[5], 0) + Entry(1, startxref, 0);
                    b.StreamObj(6, "/Type /XRef /Size 7 /W [1 2 1] /Root 1 0 R /Info 4 0 R " + IdEntry(), data);
                    break;
                }
                case XRefKind.Hybrid:
                {
                    // Table for 1..3, 5 and 6; the info (4, inside object stream 5) is only listed by the /XRefStm stream.
                    b.Obj(1, Catalog); b.Obj(2, Pages); b.Obj(3, Page);
                    string content = "4 0 " + Info;
                    b.StreamObj(5, "/Type /ObjStm /N 1 /First 4", content);
                    int xrefStm = b.Sb.Length;
                    b.StreamObj(6, "/Type /XRef /Size 7 /W [1 2 1] /Index [4 1]", Entry(2, 5, 0));
                    startxref = b.Sb.Length;
                    b.Sb.Append("xref\n0 4\n0000000000 65535 f \n");
                    for (int i = 1; i <= 3; i++) b.Sb.Append(b.Offsets[i].ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
                    b.Sb.Append("5 2\n");
                    b.Sb.Append(b.Offsets[5].ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
                    b.Sb.Append(b.Offsets[6].ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
                    b.Sb.Append("trailer\n<< /Size 7 /Root 1 0 R /Info 4 0 R /XRefStm " + xrefStm + " " + IdEntry() + " >>\n");
                    break;
                }
                default:
                    throw new ArgumentOutOfRangeException("kind");
            }
            b.Sb.Append("startxref\n").Append(startxref).Append("\n%%EOF\n");
            return CoreUtils.StringToBytes(prefix + b.Sb + suffix);
        }
    }
}
