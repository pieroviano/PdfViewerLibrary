using System.Collections.Generic;
using System.Text;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Tests.Annotations
{
    /// <summary>
    /// A one-page PDF (MediaBox 0 0 100 100) whose /Annots are the given annotation dictionary bodies; the objects from
    /// number 10 on are given as extra objects. The reader rebuilds the xref table, as for the other synthetic test PDFs.
    /// </summary>
    internal static class AnnotationTestPdf
    {
        public static byte[] Build(string pageContent, string catalogEntries, string[] annotationBodies, params string[] extraObjects)
        {
            var sb = new StringBuilder("%PDF-1.7\n");
            sb.Append("1 0 obj\n<< /Type /Catalog /Pages 2 0 R " + catalogEntries + " >>\nendobj\n");
            sb.Append("2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n");
            var refs = new StringBuilder();
            for (int i = 0; i < annotationBodies.Length; i++) refs.Append(20 + i).Append(" 0 R ");
            sb.Append("3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] /Contents 4 0 R /Resources << >> /Annots [")
                .Append(refs).Append("] >>\nendobj\n");
            sb.Append(Stream(4, "", pageContent));
            for (int i = 0; i < annotationBodies.Length; i++)
            {
                sb.Append(20 + i).Append(" 0 obj\n<< /Type /Annot ").Append(annotationBodies[i]).Append(" >>\nendobj\n");
            }
            for (int i = 0; i < extraObjects.Length; i++) sb.Append(10 + i).Append(" 0 obj\n").Append(extraObjects[i]).Append("\nendobj\n");
            sb.Append("trailer\n<< /Root 1 0 R /Size 40 >>\n%%EOF\n");
            return Encoding.GetEncoding(28591).GetBytes(sb.ToString());
        }

        /// <summary>An object body of a form XObject stream.</summary>
        public static string Form(string dictEntries, string content)
        {
            return "<< /Type /XObject /Subtype /Form " + dictEntries + " /Length " + content.Length + " >>\nstream\n" + content + "\nendstream";
        }

        private static string Stream(int num, string dictEntries, string content)
        {
            return num + " 0 obj\n<< " + dictEntries + " /Length " + content.Length + " >>\nstream\n" + content + "\nendstream\nendobj\n";
        }
    }
}
