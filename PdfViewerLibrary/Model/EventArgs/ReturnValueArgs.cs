namespace PdfViewerLibrary.Model.EventArgs
{
    public class ReturnValueArgs<T> : System.EventArgs
    {
        /// <summary>
        /// Gets or sets a value indicating whether [return value].
        /// </summary>
        /// <value>
        ///   <c>true</c> if [return value]; otherwise, <c>false</c>.
        /// </value>
        public T ReturnValue { get; set; }
    }
}