using System;
using System.Drawing;

namespace PdfViewerLibrary.ColorControls.Model
{
    /// <summary>
    ///     Provides data for the <c>ColorChanged</c> event.
    /// </summary>
    /// <remarks>
    ///     The ColorChanged event occurs when a user selects a new color in the
    ///     ColorPicker, ColorPanel or CustomColorPicker controls.
    /// </remarks>
    public class ColorChangedEventArgs : EventArgs
    {
        /// <summary>
        ///     Initializes a new instance of the <c>ColorChangedEventArgs</c> class.
        /// </summary>
        /// <param name="color">
        ///     The selected color.
        /// </param>
        public ColorChangedEventArgs(Color color)
        {
            Color = color;
        }

        /// <summary>
        ///     Gets the selected color.
        /// </summary>
        public Color Color { get; }
    }
}