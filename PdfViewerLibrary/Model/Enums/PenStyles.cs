// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="PenStyles.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************

namespace PdfViewerLibrary.Model.Enums
{
    /// <summary>
    /// PenStyles enum
    /// </summary>
    public enum PenStyles
    {
        /// <summary>
        /// The ps solid
        /// </summary>
        PS_SOLID = 0,

        /// <summary>
        /// The ps dash
        /// </summary>
        PS_DASH = 1,

        /// <summary>
        /// The ps dot
        /// </summary>
        PS_DOT = 2,

        /// <summary>
        /// The ps dashdot
        /// </summary>
        PS_DASHDOT = 3,

        /// <summary>
        /// The ps dashdotdot
        /// </summary>
        PS_DASHDOTDOT = 4,

        /// <summary>
        /// The ps null
        /// </summary>
        PS_NULL = 5,

        /// <summary>
        /// The ps insideframe
        /// </summary>
        PS_INSIDEFRAME = 6,

        /// <summary>
        /// The ps userstyle
        /// </summary>
        PS_USERSTYLE = 7,

        /// <summary>
        /// The ps alternate
        /// </summary>
        PS_ALTERNATE = 8,

        /// <summary>
        /// The ps style mask
        /// </summary>
        PS_STYLE_MASK = 0x0000000F,

        /// <summary>
        /// The ps endcap round
        /// </summary>
        PS_ENDCAP_ROUND = 0x00000000,

        /// <summary>
        /// The ps endcap square
        /// </summary>
        PS_ENDCAP_SQUARE = 0x00000100,

        /// <summary>
        /// The ps endcap flat
        /// </summary>
        PS_ENDCAP_FLAT = 0x00000200,

        /// <summary>
        /// The ps endcap mask
        /// </summary>
        PS_ENDCAP_MASK = 0x00000F00,

        /// <summary>
        /// The ps join round
        /// </summary>
        PS_JOIN_ROUND = 0x00000000,

        /// <summary>
        /// The ps join bevel
        /// </summary>
        PS_JOIN_BEVEL = 0x00001000,

        /// <summary>
        /// The ps join miter
        /// </summary>
        PS_JOIN_MITER = 0x00002000,

        /// <summary>
        /// The ps join mask
        /// </summary>
        PS_JOIN_MASK = 0x0000F000,

        /// <summary>
        /// The ps cosmetic
        /// </summary>
        PS_COSMETIC = 0x00000000,

        /// <summary>
        /// The ps geometric
        /// </summary>
        PS_GEOMETRIC = 0x00010000,

        /// <summary>
        /// The ps type mask
        /// </summary>
        PS_TYPE_MASK = 0x000F0000
    }
}