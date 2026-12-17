namespace PdfViewerLibrary.Wrapping.Managed
{
    /// <summary>Process-wide rendering parameters of the managed engine.</summary>
    public class PdfParam : IPdfParam
    {
        private static string _errorFile;
        private static bool _errorQuiet;
        private static bool _vectorAntiAlias = true;
        private static bool _antiAlias = true;
        private static string _fileName;

        public virtual string ErrorFile
        {
            get => _errorFile;
            set => _errorFile = value;
        }

        public virtual bool ErrorQuiet
        {
            get => _errorQuiet;
            set => _errorQuiet = value;
        }

        public virtual bool VectorAntiAlias
        {
            get => _vectorAntiAlias;
            set => _vectorAntiAlias = value;
        }

        public virtual bool AntiAlias
        {
            get => _antiAlias;
            set => _antiAlias = value;
        }

        public virtual string FileName
        {
            get => _fileName;
            set => _fileName = value;
        }
    }
}
