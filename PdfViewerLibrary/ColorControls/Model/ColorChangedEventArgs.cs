// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="ColorChangedEventArgs.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.Drawing;

namespace PdfViewerLibrary.ColorControls.Model
{
    /// <summary>
    /// Provides data for the <c>ColorChanged</c> event.
    /// Implements the <see cref="System.EventArgs" />
    /// </summary>
    /// <seealso cref="System.EventArgs" />
    /// <remarks>The ColorChanged event occurs when a user selects a new color in the
    /// ColorPicker, ColorPanel or CustomColorPicker controls.</remarks>
    public class ColorChangedEventArgs : System.EventArgs
    {
        /// <summary>
        /// Initializes a new instance of the <c>ColorChangedEventArgs</c> class.
        /// </summary>
        /// <param name="color">The selected color.</param>
        public ColorChangedEventArgs(Color color)
        {
            Color = color;
        }

        /// <summary>
        /// Gets the selected color.
        /// </summary>
        /// <value>The color.</value>
        public Color Color { get; }
    }
}