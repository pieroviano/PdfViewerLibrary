namespace PdfViewerLibrary.Engine.Core
{
    /// <summary>
    /// Registers the built-in stream decoders and the standard security handler. Each partial method is implemented
    /// in the file that ports that decoder, so parallel work never edits this list; an unimplemented one compiles to
    /// nothing.
    /// </summary>
    internal static partial class BuiltIns
    {
        private static readonly object Sync = new object();
        private static bool _registered;

        internal static void EnsureRegistered()
        {
            lock (Sync)
            {
                if (_registered)
                {
                    return;
                }

                _registered = true;
                RegisterFlate();
                RegisterLzw();
                RegisterAscii85();
                RegisterAsciiHex();
                RegisterRunLength();
                RegisterCcitt();
                RegisterDct();
                RegisterJbig2();
                RegisterJpx();
                RegisterSecurityHandler();
            }
        }

        static partial void RegisterFlate();
        static partial void RegisterLzw();
        static partial void RegisterAscii85();
        static partial void RegisterAsciiHex();
        static partial void RegisterRunLength();
        static partial void RegisterCcitt();
        static partial void RegisterDct();
        static partial void RegisterJbig2();
        static partial void RegisterJpx();
        static partial void RegisterSecurityHandler();
    }
}
