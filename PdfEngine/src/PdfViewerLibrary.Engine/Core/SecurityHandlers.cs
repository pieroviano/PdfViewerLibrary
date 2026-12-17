namespace PdfViewerLibrary.Engine.Core
{
    /// <summary>Creates the cipher transform of one object (pdf.js <c>CipherTransformFactory</c>).</summary>
    public interface ICipherTransformFactory
    {
        ICipherTransform CreateCipherTransform(int num, int gen);
    }

    /// <summary>Creates the factory of an encrypted document from its /Encrypt dictionary.</summary>
    /// <param name="encrypt">The trailer's /Encrypt dictionary.</param>
    /// <param name="fileId">The first element of the trailer's /ID, as a byte string.</param>
    /// <param name="password">The password supplied by the caller, or null.</param>
    /// <exception cref="PasswordException">The password is missing or wrong.</exception>
    public delegate ICipherTransformFactory SecurityHandlerFactory(Dict encrypt, string fileId, string password);

    /// <summary>Hook through which the crypto port provides the standard security handler.</summary>
    public static class SecurityHandlers
    {
        static SecurityHandlers()
        {
            BuiltIns.EnsureRegistered();
        }

        /// <summary>The standard security handler, or null if none is registered.</summary>
        public static SecurityHandlerFactory Standard { get; set; }
    }

    /// <summary>Why a password was rejected (pdf.js <c>PasswordResponses</c>).</summary>
    public enum PasswordReason
    {
        NeedPassword = 1,
        IncorrectPassword = 2,
    }

    /// <summary>The document needs a password, or the one given is wrong (pdf.js <c>PasswordException</c>).</summary>
    public class PasswordException : PdfException
    {
        public PasswordException(string message, PasswordReason reason) : base(message)
        {
            Reason = reason;
        }

        public PasswordReason Reason { get; }
    }
}
