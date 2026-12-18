using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Builds a small, fully known PDF so functional tests can assert exact text, metadata,
    /// outline, links and destinations instead of depending on an opaque sample file.
    /// </summary>
    internal static class TestPdfBuilder
    {
        public const string Title = "Coverage Test";
        public const string Author = "Test Author";
        public const string Subject = "Functional tests";
        public const string Keywords = "pdf coverage";
        public const string Creator = "TestPdfBuilder";
        public const string Producer = "PdfViewerLibrary.Tests";

        public const string Page1Line1 = "Hello Alpha World";
        public const string Page1Line2 = "Second line beta";
        public const string Page2Line1 = "Chapter Two gamma";
        public const string Page2Line2 = "Alpha again";

        public const string Uri = "https://example.com/";
        public const string NamedDestination = "chapter2";

        public const string OutlineIntroduction = "Introduction";
        public const string OutlineDetails = "Details";
        public const string OutlineChapterTwo = "Chapter Two";

        /// <summary>Page 1 is US Letter, page 2 is A4 rotated by 90 degrees.</summary>
        public const int Page1Width = 612;
        public const int Page1Height = 792;
        public const int Page2Width = 595;
        public const int Page2Height = 842;
        public const int Page2Rotation = 90;

        public const string RemoteFile = "other.pdf";
        public const string LaunchFile = "run.exe";
        public const string SchemeLessUri = "www.example.com";

        /// <summary>
        /// One page with a GoToR link, a Launch link and a URI link without scheme (in that order), and an outline
        /// with one GoToR item.
        /// </summary>
        public static byte[] BuildActions(bool linkPageLast = false, string goToRAction = null, string launchAction = null)
        {
            var objects = new List<string>
            {
                "<< /Type /Catalog /Pages 2 0 R /Outlines 6 0 R >>",
                "<< /Type /Pages /Kids " + (linkPageLast ? "[11 0 R 3 0 R]" : "[3 0 R 11 0 R]") + " /Count 2 >>",
                "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 10 0 R >> >> /Contents 9 0 R /Annots [4 0 R 5 0 R 8 0 R] >>",
                "<< /Type /Annot /Subtype /Link /Rect [72 600 300 630] /Border [0 0 0] /A " +
                (goToRAction ?? "<< /S /GoToR /F (" + RemoteFile + ") /D [1 /Fit] >>") + " >>",
                "<< /Type /Annot /Subtype /Link /Rect [72 550 300 580] /Border [0 0 0] /A " +
                (launchAction ?? "<< /S /Launch /F (" + LaunchFile + ") >>") + " >>",
                "<< /Type /Outlines /First 7 0 R /Last 7 0 R /Count 1 >>",
                "<< /Title (Remote) /Parent 6 0 R /A << /S /GoToR /F (" + RemoteFile + ") /D [1 /Fit] >> >>",
                "<< /Type /Annot /Subtype /Link /Rect [72 500 300 530] /Border [0 0 0] /A << /S /URI /URI (" +
                SchemeLessUri + ") >> >>",
                Stream("BT /F1 24 Tf 72 700 Td (Actions) Tj ET"),
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
                "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 10 0 R >> >> /Contents 9 0 R >>"
            };

            return Serialize(objects, 0);
        }

        public static byte[] Build()
        {
            var page1Content = "BT /F1 24 Tf 72 700 Td (" + Page1Line1 + ") Tj 0 -40 Td (" + Page1Line2 + ") Tj ET";
            var page2Content = "BT /F1 24 Tf 72 700 Td (" + Page2Line1 + ") Tj 0 -40 Td (" + Page2Line2 + ") Tj ET";

            var objects = new List<string>
            {
                // 1 catalog
                "<< /Type /Catalog /Pages 2 0 R /Outlines 10 0 R /PageMode /UseOutlines /Dests << /" +
                NamedDestination + " [4 0 R /XYZ 0 800 0] >> >>",
                // 2 page tree
                "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 >>",
                // 3 page 1
                "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + Page1Width + " " + Page1Height +
                "] /Resources << /Font << /F1 5 0 R >> >> /Contents 6 0 R /Annots [7 0 R 8 0 R] >>",
                // 4 page 2
                "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + Page2Width + " " + Page2Height + "] /Rotate " +
                Page2Rotation + " /Resources << /Font << /F1 5 0 R >> >> /Contents 9 0 R >>",
                // 5 font
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
                // 6 page 1 content
                Stream(page1Content),
                // 7 URI link
                "<< /Type /Annot /Subtype /Link /Rect [72 600 300 630] /Border [0 0 0] /A << /S /URI /URI (" + Uri +
                ") >> >>",
                // 8 GoTo link through a named destination
                "<< /Type /Annot /Subtype /Link /Rect [72 550 300 580] /Border [0 0 0] /A << /S /GoTo /D (" +
                NamedDestination + ") >> >>",
                // 9 page 2 content
                Stream(page2Content),
                // 10 outline root
                "<< /Type /Outlines /First 11 0 R /Last 12 0 R /Count 2 >>",
                // 11 first top-level item, with one child
                "<< /Title (" + OutlineIntroduction +
                ") /Parent 10 0 R /Next 12 0 R /First 13 0 R /Last 13 0 R /Count 1 /Dest [3 0 R /XYZ 0 792 0] >>",
                // 12 second top-level item, pointing at the named destination
                "<< /Title (" + OutlineChapterTwo + ") /Parent 10 0 R /Prev 11 0 R /Dest (" + NamedDestination + ") >>",
                // 13 child of item 11
                "<< /Title (" + OutlineDetails + ") /Parent 11 0 R /Dest [3 0 R /Fit] >>",
                // 14 document information
                "<< /Title (" + Title + ") /Author (" + Author + ") /Subject (" + Subject + ") /Keywords (" + Keywords +
                ") /Creator (" + Creator + ") /Producer (" + Producer +
                ") /CreationDate (D:20240102030405Z) /ModDate (D:20240607080910Z) >>"
            };

            return Serialize(objects, 14);
        }

        /// <summary>One page that draws a 2x2 RGB image (red, green, blue, white) <paramref name="draws"/> times.</summary>
        public static byte[] BuildWithImage(int draws)
        {
            var content = new StringBuilder();
            for (var i = 0; i < draws; i++)
            {
                content.Append("q 100 0 0 100 " + (50 + i * 120) + " 600 cm /Im1 Do Q ");
            }

            content.Append("BT /F1 24 Tf 72 500 Td (Images) Tj ET");
            var objects = new List<string>
            {
                "<< /Type /Catalog /Pages 2 0 R >>",
                "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
                "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> /XObject << /Im1 5 0 R >> >> /Contents 6 0 R >>",
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
                "<< /Type /XObject /Subtype /Image /Width 2 /Height 2 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /ASCIIHexDecode /Length 28 >>\nstream\nFF0000 00FF00 0000FF FFFFFF>\nendstream",
                Stream(content.ToString())
            };

            return Serialize(objects, 0);
        }

        public static string WriteToTempFile()
        {
            var path = Path.Combine(Path.GetTempPath(), "PdfViewerLibraryTests_" + System.Guid.NewGuid().ToString("N") + ".pdf");
            File.WriteAllBytes(path, Build());
            return path;
        }

        private static string Stream(string content)
        {
            return "<< /Length " + Encoding.ASCII.GetByteCount(content).ToString(CultureInfo.InvariantCulture) +
                   " >>\nstream\n" + content + "\nendstream";
        }

        private static byte[] Serialize(IList<string> objects, int infoObject)
        {
            var builder = new StringBuilder();
            builder.Append("%PDF-1.4\n");
            var offsets = new List<int>();
            for (var i = 0; i < objects.Count; i++)
            {
                offsets.Add(Encoding.ASCII.GetByteCount(builder.ToString()));
                builder.Append(i + 1).Append(" 0 obj\n").Append(objects[i]).Append("\nendobj\n");
            }

            var xrefOffset = Encoding.ASCII.GetByteCount(builder.ToString());
            builder.Append("xref\n0 ").Append(objects.Count + 1).Append('\n');
            // Each xref entry must be exactly 20 bytes: 10 + 1 + 5 + 1 + 1 + "\r\n".
            builder.Append("0000000000 65535 f\r\n");
            foreach (var offset in offsets)
            {
                builder.Append(offset.ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n\r\n");
            }

            builder.Append("trailer\n<< /Size ").Append(objects.Count + 1).Append(" /Root 1 0 R")
                .Append(infoObject > 0 ? " /Info " + infoObject + " 0 R" : "").Append(" >>\nstartxref\n").Append(xrefOffset).Append("\n%%EOF\n");
            return Encoding.ASCII.GetBytes(builder.ToString());
        }
    }
}
