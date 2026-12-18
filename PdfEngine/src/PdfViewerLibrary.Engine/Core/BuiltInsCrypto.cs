// Registers the standard security handler (the crypto port).
namespace PdfViewerLibrary.Engine.Core
{
    internal static partial class BuiltIns
    {
        static partial void RegisterSecurityHandler()
        {
            SecurityHandlers.Standard = delegate(Dict encrypt, string fileId, string password)
            {
                return new CipherTransformFactory(encrypt, fileId, password);
            };
        }
    }
}
