using System.Reflection;

namespace PdfViewerLibrary.Utility
{
    /// <summary>
    ///     AssemblyLoader class
    /// </summary>
    public static class AssemblyLoader
    {
        /// <summary>
        ///     Initializes the <see cref="AssemblyLoader" /> class.
        /// </summary>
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

        /// <summary>
        ///     Gets the assembly.
        /// </summary>
        /// <value>
        ///     The assembly.
        /// </value>
        public static Assembly Assembly { get; }
    }
}