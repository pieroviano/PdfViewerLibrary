using System;
using System.Collections.Generic;
using System.Drawing;
using PdfViewerLibrary.Enums;

namespace PdfViewerLibrary.Controls
{
    /// <summary>
    /// A form widget of the displayed page with what the viewer needs to know about it, read once: reading it again for
    /// every mouse move would take the document lock for every widget.
    /// </summary>
    internal sealed class FormWidgetInfo
    {
        public FormWidgetInfo(IPdfFormWidget widget)
        {
            Widget = widget;
            Field = widget.Field;
            Kind = Field.Kind;
            Flags = Field.Flags;
            UserRectangle = widget.Rectangle;
            Hidden = widget.IsHidden;
            ReadOnly = Field.IsReadOnly;
            AlternateName = Field.AlternateName;
        }

        public IPdfFormWidget Widget { get; }

        public IPdfFormField Field { get; }

        public PdfFormFieldKind Kind { get; }

        public PdfFormFieldFlags Flags { get; }

        /// <summary>The rectangle in PDF user space (lower-left origin, unrotated).</summary>
        public RectangleF UserRectangle { get; }

        public bool Hidden { get; }

        public bool ReadOnly { get; }

        public string AlternateName { get; }

        /// <summary>Whether the widget can be seen and hit: not hidden and not empty.</summary>
        public bool IsVisible => !Hidden && UserRectangle.Width > 0 && UserRectangle.Height > 0;

        /// <summary>A text, combo box or list box that opens the editor.</summary>
        public bool IsEditable =>
            IsVisible && !ReadOnly && (Kind == PdfFormFieldKind.Text || Kind == PdfFormFieldKind.ComboBox || Kind == PdfFormFieldKind.ListBox);

        /// <summary>A check box or radio button that toggles on click.</summary>
        public bool IsToggle => IsVisible && !ReadOnly && (Kind == PdfFormFieldKind.CheckBox || Kind == PdfFormFieldKind.RadioGroup);

        /// <summary>A push button that activates on click.</summary>
        public bool IsPushButton => IsVisible && !ReadOnly && Kind == PdfFormFieldKind.PushButton;

        /// <summary>Whether a click or Tab does something with the widget.</summary>
        public bool IsInteractive => IsEditable || IsToggle || IsPushButton;

        /// <summary>Whether the user can fill it in: what the optional highlight marks.</summary>
        public bool IsFillable => IsEditable || IsToggle;

        public bool Is(IPdfFormWidget other)
        {
            return ReferenceEquals(Widget, other);
        }
    }

    /// <summary>
    /// Maps points of the displayed page to form widgets, and widgets to rectangles of the displayed page. It works in the
    /// device space of the page: pixels at the current zoom, origin at the top left of the rotated page, which is what
    /// <see cref="IPdfWrapper.PointUserToDev" /> returns. <see cref="PageViewer" /> maps its client space to that.
    /// </summary>
    internal sealed class FormHitTester
    {
        private readonly Func<PointF, PointF> _userToDevice;

        /// <param name="userToDevice">The user to device transform of the displayed page, normally <see cref="IPdfWrapper.PointUserToDev" />.</param>
        public FormHitTester(Func<PointF, PointF> userToDevice)
        {
            if (userToDevice == null)
            {
                throw new ArgumentNullException(nameof(userToDevice));
            }

            _userToDevice = userToDevice;
        }

        /// <summary>
        /// The device rectangle of a rectangle in user space: the bounding box of its four corners, so that it is upright
        /// for every page rotation.
        /// </summary>
        public RectangleF ToDevice(RectangleF user)
        {
            var a = _userToDevice(new PointF(user.Left, user.Bottom));
            var b = _userToDevice(new PointF(user.Right, user.Bottom));
            var c = _userToDevice(new PointF(user.Right, user.Top));
            var d = _userToDevice(new PointF(user.Left, user.Top));
            var left = Math.Min(Math.Min(a.X, b.X), Math.Min(c.X, d.X));
            var right = Math.Max(Math.Max(a.X, b.X), Math.Max(c.X, d.X));
            var top = Math.Min(Math.Min(a.Y, b.Y), Math.Min(c.Y, d.Y));
            var bottom = Math.Max(Math.Max(a.Y, b.Y), Math.Max(c.Y, d.Y));
            return RectangleF.FromLTRB(left, top, right, bottom);
        }

        /// <summary>The device rectangle of a widget.</summary>
        public RectangleF ToDevice(FormWidgetInfo widget)
        {
            return ToDevice(widget.UserRectangle);
        }

        /// <summary>
        /// The topmost visible widget at a device point. <paramref name="widgets" /> is in /Annots order, so the last one
        /// that contains the point is drawn on top. <c>null</c> when none does.
        /// </summary>
        public FormWidgetInfo HitTest(IList<FormWidgetInfo> widgets, PointF device)
        {
            if (widgets == null)
            {
                return null;
            }

            for (var i = widgets.Count - 1; i >= 0; i--)
            {
                var widget = widgets[i];
                if (widget.IsVisible && ToDevice(widget).Contains(device))
                {
                    return widget;
                }
            }

            return null;
        }

        /// <summary>The device point of a point of the client area of the page viewer.</summary>
        public static PointF ClientToDevice(PageViewer viewer, Point client)
        {
            return viewer.PointUserToPage(client);
        }

        /// <summary>
        /// The client rectangle of the page viewer for a device rectangle: the inverse of
        /// <see cref="ClientToDevice" />, using the same offsets.
        /// </summary>
        public static RectangleF DeviceToClient(PageViewer viewer, RectangleF device)
        {
            var view = viewer.CurrentView;
            var page = viewer.PageBounds;
            return new RectangleF(device.X - view.X + page.X, device.Y - view.Y + page.Y, device.Width, device.Height);
        }
    }
}
