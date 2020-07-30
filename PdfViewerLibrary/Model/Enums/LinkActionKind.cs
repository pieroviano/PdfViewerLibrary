// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="LinkActionKind.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.Model.Enums
{
    /// <summary>
    /// LinkActionKind enum
    /// </summary>
    public enum LinkActionKind
    {
        /// <summary>
        /// The action go to
        /// </summary>
        ActionGoTo,

        /// <summary>
        /// The action go to r
        /// </summary>
        ActionGoToR,

        /// <summary>
        /// The action launch
        /// </summary>
        ActionLaunch,

        /// <summary>
        /// The action URI
        /// </summary>
        ActionUri,

        /// <summary>
        /// The action named
        /// </summary>
        ActionNamed,

        /// <summary>
        /// The action movie
        /// </summary>
        ActionMovie,

        /// <summary>
        /// The action unknown
        /// </summary>
        ActionUnknown
    }
}