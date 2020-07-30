// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="ColorSortOrder.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.ColorControls.Model
{
    /// <summary>
    /// Specifies the order the colors contained in the selected palette should be sorted.
    /// </summary>
    /// <remarks><I>If any other useful sort orders are known please let me know.</I></remarks>
    public enum ColorSortOrder
    {
        /// <summary>
        /// Sort by name.
        /// </summary>
        Name,

        /// <summary>
        /// Sort by brightness.
        /// </summary>
        Brightness,

        /// <summary>
        /// Sort by hue.
        /// </summary>
        Hue,

        /// <summary>
        /// Sort by saturation.
        /// </summary>
        Saturation,

        /// <summary>
        /// Sort by linear distance from the origin (0,0,0) of the RGB color space.
        /// </summary>
        Distance,

        /// <summary>
        /// Colors are sorted according to their original order.<br></br>
        /// For System and Web color sets this is the same as sort by name.<br></br>
        /// For custom colors it will be the order of the colors in the array assigned to the CustomColors property
        /// </summary>
        Unsorted
    }
}