// ***********************************************************************

// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 01-02-2020
//
// Last Modified By : Piero Viano
// Last Modified On : 01-02-2020
// ***********************************************************************
// <copyright file="MoveFileFlags.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.Internals
{
    /// <summary>
    /// Enum MoveFileFlags
    /// </summary>
    internal enum MoveFileFlags
    {
        /// <summary>
        /// The movefile replace existing
        /// </summary>
        MOVEFILE_REPLACE_EXISTING = 1,
        /// <summary>
        /// The movefile copy allowed
        /// </summary>
        MOVEFILE_COPY_ALLOWED = 2,
        /// <summary>
        /// The movefile delay until reboot
        /// </summary>
        MOVEFILE_DELAY_UNTIL_REBOOT = 0x00000004,
        /// <summary>
        /// The movefile write through
        /// </summary>
        MOVEFILE_WRITE_THROUGH = 8
    }
}