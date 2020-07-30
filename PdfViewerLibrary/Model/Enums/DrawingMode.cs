// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="DrawingMode.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************

namespace PdfViewerLibrary.Model.Enums
{
    /// <summary>
    /// DrawingMode enum
    /// </summary>
    public enum DrawingMode
    {
        /// <summary>
        /// The r2 black
        /// </summary>
        R2_BLACK = 1 /*  0       */,

        /// <summary>
        /// The r2 notmergepen
        /// </summary>
        R2_NOTMERGEPEN = 2 /* DPon     */,

        /// <summary>
        /// The r2 masknotpen
        /// </summary>
        R2_MASKNOTPEN = 3 /* DPna     */,

        /// <summary>
        /// The r2 notcopypen
        /// </summary>
        R2_NOTCOPYPEN = 4 /* PN       */,

        /// <summary>
        /// The r2 maskpennot
        /// </summary>
        R2_MASKPENNOT = 5 /* PDna     */,

        /// <summary>
        /// The r2 not
        /// </summary>
        R2_NOT = 6 /* Dn       */,

        /// <summary>
        /// The r2 xorpen
        /// </summary>
        R2_XORPEN = 7 /* DPx      */,

        /// <summary>
        /// The r2 notmaskpen
        /// </summary>
        R2_NOTMASKPEN = 8 /* DPan     */,

        /// <summary>
        /// The r2 maskpen
        /// </summary>
        R2_MASKPEN = 9 /* DPa      */,

        /// <summary>
        /// The r2 notxorpen
        /// </summary>
        R2_NOTXORPEN = 10 /* DPxn     */,

        /// <summary>
        /// The r2 nop
        /// </summary>
        R2_NOP = 11 /* D        */,

        /// <summary>
        /// The r2 mergenotpen
        /// </summary>
        R2_MERGENOTPEN = 12 /* DPno     */,

        /// <summary>
        /// The r2 copypen
        /// </summary>
        R2_COPYPEN = 13 /* P        */,

        /// <summary>
        /// The r2 mergepennot
        /// </summary>
        R2_MERGEPENNOT = 14 /* PDno     */,

        /// <summary>
        /// The r2 mergepen
        /// </summary>
        R2_MERGEPEN = 15 /* DPo      */,

        /// <summary>
        /// The r2 white
        /// </summary>
        R2_WHITE = 16 /*  1       */,

        /// <summary>
        /// The r2 last
        /// </summary>
        R2_LAST = 16
    }
}