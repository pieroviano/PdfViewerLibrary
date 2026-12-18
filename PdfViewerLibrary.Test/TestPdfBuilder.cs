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

        public const string FormTextField = "text";
        public const string FormCheckField = "check";
        public const string FormRadioField = "radio";
        public const string FormPushField = "push";
        public const string FormComboField = "combo";
        public const string FormListField = "list";
        public const string FormSignatureField = "signature";
        public const string FormTextValue = "Hello form";
        public const string FormCheckOnState = "Yes";
        public const string FormRadioOnState = "Second";
        public const string FormComboValue = "two";
        public const string FormListValue = "green";

        /// <summary>
        /// One page with an AcroForm that has one field of each kind: a text field, a check box (on), a radio group
        /// with two widgets (Second on), a push button, a combo box, a list box and an unsigned signature field.
        /// All but the push button and the signature field have a value and an appearance.
        /// </summary>
        public static byte[] BuildForm()
        {
            return Serialize(FormObjects((objectNumber, text) => "(" + EscapeString(text) + ")", (objectNumber, content) => Stream(content)), 0);
        }

        /// <summary>
        /// <see cref="BuildForm()" /> after <paramref name="customize" /> changed its objects (the object number n is the
        /// list index n - 1), for tests that need other flags, actions or fields. The list may grow.
        /// </summary>
        public static byte[] BuildForm(System.Action<IList<string>> customize)
        {
            var objects = FormObjects((objectNumber, text) => "(" + EscapeString(text) + ")", (objectNumber, content) => Stream(content));
            customize(objects);
            return Serialize(objects, 0);
        }

        /// <summary>
        /// The objects of <see cref="BuildForm()" />. The delegates write a string or a stream of the given object, so
        /// that an encrypted variant can encrypt them with the key of that object.
        /// </summary>
        internal static IList<string> FormObjects(System.Func<int, string, string> writeString, System.Func<int, string, string> writeStream)
        {
            const string da = "/Helv 12 Tf 0 g";
            const string resources = "/Resources << /Font << /Helv 4 0 R /ZaDb 6 0 R >> >>";

            string Appearance(int objectNumber, string content, int width, int height)
            {
                // Insert the form entries after the leading "<< " of the stream dictionary.
                return writeStream(objectNumber, content).Insert(3, "/Type /XObject /Subtype /Form /BBox [0 0 " + width + " " + height + "] " + resources + " ");
            }

            string Widget(string rect, string extra)
            {
                return "<< /Type /Annot /Subtype /Widget /Rect [" + rect + "] /F 4 /P 3 0 R " + extra + " >>";
            }

            return new List<string>
            {
                // 1 catalog
                "<< /Type /Catalog /Pages 2 0 R /AcroForm 5 0 R >>",
                // 2 page tree
                "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
                // 3 page
                "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> >> /Contents 7 0 R /Annots [8 0 R 9 0 R 11 0 R 12 0 R 13 0 R 14 0 R 15 0 R 16 0 R] >>",
                // 4 Helvetica
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>",
                // 5 AcroForm
                "<< /Fields [8 0 R 9 0 R 10 0 R 13 0 R 14 0 R 15 0 R 16 0 R] /DA " + writeString(5, "/Helv 0 Tf 0 g") + " /DR << /Font << /Helv 4 0 R /ZaDb 6 0 R >> >> >>",
                // 6 ZapfDingbats
                "<< /Type /Font /Subtype /Type1 /BaseFont /ZapfDingbats >>",
                // 7 page content
                writeStream(7, "BT /F1 18 Tf 72 740 Td (Form) Tj ET"),
                // 8 text field
                Widget("72 680 272 704", "/FT /Tx /T " + writeString(8, FormTextField) + " /V " + writeString(8, FormTextValue) + " /DA " + writeString(8, da) + " /AP << /N 17 0 R >>"),
                // 9 check box, on
                Widget("72 640 92 660", "/FT /Btn /T " + writeString(9, FormCheckField) + " /V /" + FormCheckOnState + " /AS /" + FormCheckOnState + " /DA " + writeString(9, "/ZaDb 0 Tf 0 g") + " /AP << /N << /" + FormCheckOnState + " 18 0 R /Off 19 0 R >> >>"),
                // 10 radio group (parent of 11 and 12): radio + no-toggle-to-off
                "<< /FT /Btn /Ff 49152 /T " + writeString(10, FormRadioField) + " /V /" + FormRadioOnState + " /Kids [11 0 R 12 0 R] >>",
                // 11 first radio widget, off
                Widget("72 600 92 620", "/Parent 10 0 R /AS /Off /AP << /N << /First 18 0 R /Off 19 0 R >> >>"),
                // 12 second radio widget, on
                Widget("112 600 132 620", "/Parent 10 0 R /AS /" + FormRadioOnState + " /AP << /N << /" + FormRadioOnState + " 18 0 R /Off 19 0 R >> >>"),
                // 13 push button
                Widget("72 560 172 584", "/FT /Btn /Ff 65536 /T " + writeString(13, FormPushField) + " /MK << /CA " + writeString(13, "Push") + " >>"),
                // 14 combo box
                Widget("72 520 272 544", "/FT /Ch /Ff 131072 /T " + writeString(14, FormComboField) + " /Opt [" + writeString(14, "one") + " " + writeString(14, "two") + " " + writeString(14, "three") + "] /V " + writeString(14, FormComboValue) + " /DA " + writeString(14, da) + " /AP << /N 20 0 R >>"),
                // 15 list box
                Widget("72 440 272 500", "/FT /Ch /T " + writeString(15, FormListField) + " /Opt [" + writeString(15, "red") + " " + writeString(15, "green") + " " + writeString(15, "blue") + "] /V " + writeString(15, FormListValue) + " /DA " + writeString(15, da) + " /AP << /N 21 0 R >>"),
                // 16 signature field, unsigned
                Widget("72 380 272 420", "/FT /Sig /T " + writeString(16, FormSignatureField)),
                // 17 text appearance
                Appearance(17, "/Tx BMC q BT /Helv 12 Tf 0 g 2 6 Td (" + FormTextValue + ") Tj ET Q EMC", 200, 24),
                // 18 check mark appearance
                Appearance(18, "q BT /ZaDb 12 Tf 0 g 2 4 Td (4) Tj ET Q", 20, 20),
                // 19 empty (off) appearance
                Appearance(19, "q Q", 20, 20),
                // 20 combo appearance
                Appearance(20, "/Tx BMC q BT /Helv 12 Tf 0 g 2 6 Td (" + FormComboValue + ") Tj ET Q EMC", 200, 24),
                // 21 list appearance
                Appearance(21, "/Tx BMC q BT /Helv 12 Tf 0 g 2 46 Td (" + FormListValue + ") Tj ET Q EMC", 200, 60)
            };
        }

        private static string EscapeString(string text)
        {
            return text.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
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
