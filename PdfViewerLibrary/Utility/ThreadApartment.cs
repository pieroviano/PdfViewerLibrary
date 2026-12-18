using System;
using System.Threading;

namespace PdfViewerLibrary
{
    /// <summary>
    /// Thread helpers that depend on the operating system.
    /// </summary>
    internal static class ThreadApartment
    {
        /// <summary>
        /// Makes the thread single-threaded apartment (the model of COM and of the Windows UI). Apartments exist on Windows
        /// only; elsewhere <see cref="Thread.SetApartmentState" /> throws <see cref="PlatformNotSupportedException" />, so the
        /// call is skipped.
        /// </summary>
        public static void SetStaIfSupported(Thread thread)
        {
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                thread.SetApartmentState(ApartmentState.STA);
            }
        }
    }
}
