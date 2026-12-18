namespace PdfViewerLibrary.Platform
{
    /// <summary>
    /// Gives access to the <see cref="IPlatformServices" /> of the running platform.
    /// </summary>
    internal static class PlatformServices
    {
        private static readonly object Lock = new object();
        private static IPlatformServices _current;

        /// <summary>
        /// Gets or sets the services in use. The default is the implementation of the platform the library was built for;
        /// the setter lets tests replace it. Setting <c>null</c> restores the default.
        /// </summary>
        public static IPlatformServices Current
        {
            get
            {
                lock (Lock)
                {
                    return _current ?? (_current = Create());
                }
            }

            set
            {
                lock (Lock)
                {
                    _current = value;
                }
            }
        }

        private static IPlatformServices Create()
        {
#if GTK
            // Provided by the GTK build: Platform/Gtk/GtkPlatformServices.cs.
            return new Gtk.GtkPlatformServices();
#else
            return new Windows.WindowsPlatformServices();
#endif
        }
    }
}
