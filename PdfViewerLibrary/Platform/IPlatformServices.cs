using System;
using System.Drawing;
using System.Drawing.Printing;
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
        /// Gets whether window handles and device contexts (the <see cref="IntPtr" /> members of
        /// <see cref="IPdfWrapper" />) can be used. <c>true</c> on Windows; the GTK implementation returns <c>false</c> and
        /// the members throw <see cref="PlatformNotSupportedException" />.
        /// </summary>
        bool SupportsWindowHandles { get; }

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
        /// <remarks>
        /// The two implementations deliberately differ. The Windows one compares the foreground window with the handle
        /// of <paramref name="control" /> itself, which is a child window and never the foreground window, so it has
        /// always answered <c>false</c> and the global mouse hook handlers of <see cref="Controls.PdfViewerControl" />
        /// do nothing there: the viewer works through the mouse events of <see cref="Controls.PageViewer" />. It is kept
        /// as it is because answering correctly would switch those handlers on and make them act together with the
        /// control events. The GTK implementation answers for the form (focus inside the control, or the form being the
        /// active one), because on GTK the same handlers are fed from control-level pointer events, not from a global
        /// hook, and need the answer to ignore pointer events while another window is in front.
        /// </remarks>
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
        /// Called at the end of every paint of <see cref="Controls.PageViewer" />, after the page was rendered, so that an
        /// implementation that cannot draw outside a paint event can draw its overlay (the rubber line) on
        /// <paramref name="graphics" />. The Windows implementation does nothing.
        /// </summary>
        /// <param name="control">The control being painted.</param>
        /// <param name="graphics">The graphics of the paint.</param>
        void PaintOverlay(Control control, Graphics graphics);

        /// <summary>
        /// Ends the rubber line started with <see cref="DrawRubberLine" />: the GTK implementation forgets the line and
        /// invalidates the control. The Windows implementation does nothing.
        /// </summary>
        /// <param name="control">The control the line was drawn on.</param>
        void EndRubberLine(Control control);

        /// <summary>
        /// Prints the whole document. The Windows implementation writes PostScript to a temporary file and sends it to the
        /// spooler; the GTK implementation can use <c>PrintDocument</c>. Printing to a file is handled by the caller.
        /// </summary>
        /// <param name="owner">The control that asked to print.</param>
        /// <param name="document">The document to print.</param>
        /// <param name="settings">The settings chosen in the print dialog.</param>
        /// <returns><c>true</c> if the document was sent to the printer.</returns>
        bool Print(Control owner, IPdfWrapper document, PrinterSettings settings);

        /// <summary>
        /// Masks the characters of a single-line text box that holds a password. Windows sets
        /// <c>UseSystemPasswordChar = true</c>; GTK sets <c>PasswordChar = '\u25CF'</c> because the layer has no system
        /// password character.
        /// </summary>
        /// <param name="box">The text box.</param>
        void MaskPassword(TextBox box);

        /// <summary>
        /// Makes a multi-line text box take the Enter key. Windows sets <c>AcceptsReturn = true</c>; GTK does nothing, because
        /// its multi-line text view always takes Enter.
        /// </summary>
        /// <param name="box">The multi-line text box.</param>
        void AcceptReturnInMultiline(TextBox box);

        /// <summary>
        /// Calls <paramref name="handler" /> when the user commits a choice in <paramref name="combo" />. The caller must
        /// subscribe after it has set the initial selection. Windows uses <c>SelectionChangeCommitted</c>; GTK has no such
        /// event and uses <c>SelectedIndexChanged</c>, which is why the initial selection must come first, and tracks the
        /// drop-down state for <see cref="IsDroppedDown" />.
        /// </summary>
        /// <param name="combo">The combo box.</param>
        /// <param name="handler">The handler.</param>
        void SubscribeSelectionCommitted(ComboBox combo, EventHandler handler);

        /// <summary>
        /// Returns whether the drop-down list of <paramref name="combo" /> is open. Answers only for combo boxes subscribed
        /// through <see cref="SubscribeSelectionCommitted" />.
        /// </summary>
        /// <param name="combo">The combo box.</param>
        bool IsDroppedDown(ComboBox combo);

        /// <summary>
        /// Gets the control whose <c>Resize</c> event carries the new layout of the viewer. Windows returns
        /// <paramref name="viewer" />; GTK returns <paramref name="pageView" />, because it allocates nested controls over
        /// several frames and the viewer's own Resize can be raised before the page view has its new size.
        /// </summary>
        /// <param name="viewer">The viewer control.</param>
        /// <param name="pageView">The page view inside the viewer.</param>
        Control GetResizeSource(Control viewer, Control pageView);

        /// <summary>
        /// Gets whether a form can be shown on a worker thread. <c>true</c> on Windows; GTK returns <c>false</c>, because the
        /// host crashes when a form is shown on a second thread.
        /// </summary>
        bool CanShowFormsOnWorkerThreads { get; }

        /// <summary>
        /// Draws <paramref name="source" /> of <paramref name="image" /> 1:1 into <paramref name="destination" />, in
        /// <see cref="GraphicsUnit.Pixel" />. The GTK implementation first limits the section to the visible clip of
        /// <paramref name="graphics" />, which has no device clip that discards the rest.
        /// </summary>
        /// <param name="graphics">The graphics to draw on.</param>
        /// <param name="image">The image.</param>
        /// <param name="destination">The destination rectangle.</param>
        /// <param name="source">The section of the image.</param>
        void DrawImageSection(Graphics graphics, Image image, Rectangle destination, Rectangle source);
    }
}
