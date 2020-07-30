// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="PageViewerCursorStatus.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.Model.Enums
{
    /// <summary>
    /// PageViewerCursorStatus enum
    /// </summary>
    public enum PageViewerCursorStatus
    {
        /// <summary>
        /// The select
        /// </summary>
        Select,

        /// <summary>
        /// The move
        /// </summary>
        Move,

        /// <summary>
        /// The zoom
        /// </summary>
        Zoom,

        /// <summary>
        /// The snapshot
        /// </summary>
        Snapshot
    }
}