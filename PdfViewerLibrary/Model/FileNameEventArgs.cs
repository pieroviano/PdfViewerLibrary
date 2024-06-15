using System;

namespace PdfViewerLibrary.Model
{
    /// <summary>
    /// FileNameEventArgs class.
    /// </summary>
    /// <seealso cref="System.EventArgs" />
    public class FileNameEventArgs : EventArgs
    {
        /// <summary>
        /// Gets the name of the file.
        /// </summary>
        /// <value>
        /// The name of the file.
        /// </value>
        public string FileName
        {
            get;
            private set;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="FileNameEventArgs"/> class.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        public FileNameEventArgs(string fileName)
        {
            this.FileName = fileName;
        }
    }
}