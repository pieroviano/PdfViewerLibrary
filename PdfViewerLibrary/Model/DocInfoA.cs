// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="DocInfoA.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System.Runtime.InteropServices;

namespace PdfViewerLibrary.Model
{
    /// <summary>
    /// Structure and API declaration
    /// </summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    public class DocInfoA
    {
        /// <summary>
        /// The data type
        /// </summary>
        public string DataType;

        /// <summary>
        /// The document name
        /// </summary>
        public string DocName;

        /// <summary>
        /// The output file
        /// </summary>
        public string OutputFile;
    }
}