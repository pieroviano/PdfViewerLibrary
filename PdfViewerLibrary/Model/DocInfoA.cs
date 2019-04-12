using System.Runtime.InteropServices;

namespace PdfViewerLibrary.Model
{
    /// <summary>
    ///     Structure and API declaration
    /// </summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    public class DocInfoA
    {
        /// <summary>
        ///     The data type
        /// </summary>
        public string DataType;

        /// <summary>
        ///     The document name
        /// </summary>
        public string DocName;

        /// <summary>
        ///     The output file
        /// </summary>
        public string OutputFile;
    }
}