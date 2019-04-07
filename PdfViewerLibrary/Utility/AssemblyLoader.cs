using System.Reflection;

namespace PdfViewerLibrary.Utility
{
    public static class AssemblyLoader
    {
        static AssemblyLoader()
        {
            if (X64Detector.Is64BitProcess)
            {
                Assembly = Assembly.LoadFrom("PDFLibNet64.dll");
            }
            else
            {
                Assembly = Assembly.LoadFrom("PDFLibNet32.dll");
            }
        }

        public static Assembly Assembly { get; }
    }
}