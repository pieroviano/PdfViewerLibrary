using System;
using System.Diagnostics;
using CoreLibrary.Logging;

namespace PdfViewerLibrary
{
    /// <summary>
    /// Opens the URI of a PDF link with the handler that the operating system registered for it (the shell on Windows,
    /// <c>xdg-open</c> on Linux, <c>open</c> on macOS).
    /// </summary>
    internal static class UriLauncher
    {
        private static readonly string[] AllowedSchemes = { "http", "https", "ftp", "ftps", "mailto" };

        /// <summary>
        /// Starts the process; replaced by tests.
        /// </summary>
        internal static Action<ProcessStartInfo> StartProcess = info => { using (Process.Start(info)) { } };

        /// <summary>
        /// Returns whether the link can be opened. A PDF is untrusted input, and the shell would also run programs and
        /// open files, so only the web and mail schemes are opened.
        /// </summary>
        /// <param name="url">The URI of the link.</param>
        internal static bool IsAllowed(string url)
        {
            Uri uri;
            if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri))
            {
                return false;
            }

            return Array.IndexOf(AllowedSchemes, uri.Scheme.ToLowerInvariant()) >= 0;
        }

        /// <summary>
        /// Creates the start information that opens <paramref name="url" /> with its registered handler.
        /// </summary>
        /// <param name="url">The URI of the link.</param>
        internal static ProcessStartInfo CreateStartInfo(string url)
        {
            return new ProcessStartInfo(url) { UseShellExecute = true };
        }

        /// <summary>
        /// Opens the link, if its scheme is allowed. Failures are logged.
        /// </summary>
        /// <param name="url">The URI of the link.</param>
        /// <returns><c>true</c> if a process was started.</returns>
        internal static bool Open(string url)
        {
            if (!IsAllowed(url))
            {
                LoggerFactory.Instance.GetLogger().Info("The link was not opened, its scheme is not allowed: " + url);
                return false;
            }

            try
            {
                StartProcess(CreateStartInfo(new Uri(url.Trim()).AbsoluteUri));
                return true;
            }
            catch (Exception ex)
            {
                LoggerFactory.Instance.GetLogger().Error(ex.Message);
                return false;
            }
        }
    }
}
