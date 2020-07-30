// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-07-2019
// ***********************************************************************
// <copyright file="ColorSet.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.ColorControls.Model
{
    /// <summary>
    /// Specifies the set of colors to be displayed in the color palette.
    /// </summary>
    /// <remarks><I>If any other useful sets of colors are known please let me know.</I></remarks>
    public enum ColorSet
    {
        /// <summary>
        /// Show the system color palette.
        /// </summary>
        System,

        /// <summary>
        /// Show the web color palette.
        /// </summary>
        Web,

        /// <summary>
        /// Show user defined color palette.
        /// </summary>
        Custom
    }
}