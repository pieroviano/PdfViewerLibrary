// Interfaces standing in for pdf.js src/core/xref.js and src/core/crypto.js (CipherTransform) so the parser
// compiles before those are ported. Design: pdf.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
namespace PdfViewerLibrary.Engine.Core
{
    /// <summary>The part of pdf.js <c>XRef</c> the parser and <see cref="Dict"/> rely on.</summary>
    public interface IXRef
    {
        /// <summary>Fetches the object a reference points to (pdf.js <c>fetch</c>).</summary>
        object Fetch(Ref r, bool suppressEncryption = false);

        /// <summary>Returns <paramref name="o"/> resolved when it is a <see cref="Ref"/>, otherwise unchanged.</summary>
        object FetchIfRef(object o);

        /// <summary>Opaque document manager handed to stream decoders (pdf.js <c>xref.pdfManager</c>); may be null.</summary>
        object PdfManager { get; }
    }

    /// <summary>pdf.js <c>CipherTransform</c>: decrypts strings and wraps streams.</summary>
    public interface ICipherTransform
    {
        string DecryptString(string s);

        /// <summary>Encrypts a string (Latin-1 bytes); the inverse of <see cref="DecryptString"/>, with a random IV for AES.</summary>
        string EncryptString(string s);

        /// <summary>Encrypts stream bytes (Latin-1); <paramref name="cryptFilterName"/> overrides the stream default (a /Crypt filter).</summary>
        string EncryptStream(string s, Dict dict, Name cryptFilterName = null);

        BaseStream CreateStream(BaseStream stream, int length, Name cryptName = null);
    }
}
