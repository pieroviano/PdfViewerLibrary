using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace PdfViewerLibrary.Platform
{
    /// <summary>
    /// The operations of the viewer that depend on the operating system or on the UI toolkit backend. The Windows
    /// implementation is <c>Platform/Windows/WindowsPlatformServices</c>; the GTK build must provide its own implementation
    /// in <c>Platform/Gtk/GtkPlatformServices</c>. The shared sources call these members and contain no platform conditions.
    /// </summary>
    internal interface IPlatformServices
    {
        /// <summary>
        /// Gets or sets the module handle that the global mouse hooks are installed with. Windows only; the GTK
        /// implementation keeps the value and ignores it.
        /// </summary>
        IntPtr Hinstance { get; set; }

        /// <summary>
        /// Gets or sets the assembly whose module handle is used by the global mouse hooks. Windows only; the GTK
        /// implementation keeps the value and ignores it.
        /// </summary>
        Assembly EntryAssembly { get; set; }

        /// <summary>
        /// Starts delivering the mouse events of the whole desktop (the Windows implementation: low level mouse hooks).
        /// The coordinates of the events are screen coordinates. The GTK implementation, which has no global hooks, has
        /// to raise the handlers from the mouse events of <paramref name="owner" /> and of its descendants, converted to
        /// screen coordinates.
        /// </summary>
        /// <param name="owner">The control the events are for.</param>
        /// <param name="mouseDown">Called when a mouse button goes down.</param>
        /// <param name="mouseUp">Called when a mouse button goes up.</param>
        /// <param name="mouseMove">Called when the mouse moves.</param>
        void SubscribeMouseEvents(Control owner, MouseEventHandler mouseDown, MouseEventHandler mouseUp, MouseEventHandler mouseMove);

        /// <summary>
        /// Stops delivering the events requested by <see cref="SubscribeMouseEvents" />. Handlers that are not subscribed
        /// are ignored.
        /// </summary>
        /// <param name="owner">The control the events are for.</param>
        /// <param name="mouseDown">The handler for the mouse down events.</param>
        /// <param name="mouseUp">The handler for the mouse up events.</param>
        /// <param name="mouseMove">The handler for the mouse move events.</param>
        void UnsubscribeMouseEvents(Control owner, MouseEventHandler mouseDown, MouseEventHandler mouseUp, MouseEventHandler mouseMove);

        /// <summary>
        /// Returns whether the window that contains <paramref name="control" /> is the foreground window of the user.
        /// </summary>
        /// <param name="control">The control to check.</param>
        bool IsActive(Control control);

        /// <summary>
        /// Draws the line of the zoom selection frame between two client points of <paramref name="control" />, directly on
        /// the control. The Windows implementation draws it with an XOR raster operation, so that drawing it again erases it.
        /// The GTK implementation cannot draw outside a paint event: it has to remember the line, invalidate the control
        /// and draw the line in the next paint (see <see cref="Controls.PageViewer" />).
        /// </summary>
        /// <param name="control">The control to draw on.</param>
        /// <param name="color">The color of the line.</param>
        /// <param name="start">The start point, in client coordinates.</param>
        /// <param name="end">The end point, in client coordinates.</param>
        void DrawRubberLine(Control control, Color color, Point start, Point end);

        /// <summary>
        /// Sends the content of a file, as it is, to a printer. The file holds PostScript produced by the engine.
        /// </summary>
        /// <param name="printerName">The name of the printer or queue.</param>
        /// <param name="fileName">The file to send.</param>
        /// <returns><c>true</c> if the file was sent to the printer.</returns>
        bool SendFileToPrinter(string printerName, string fileName);
    }
}
