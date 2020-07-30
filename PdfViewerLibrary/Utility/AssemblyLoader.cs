// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="AssemblyLoader.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System.Reflection;

namespace PdfViewerLibrary.Utility
{
    /// <summary>
    /// AssemblyLoader class
    /// </summary>
    public static class AssemblyLoader
    {
        /// <summary>
        /// Initializes the <see cref="AssemblyLoader" /> class.
        /// </summary>
        static AssemblyLoader()
        {
            if (X64Detector.Is64BitProcess)
            {
                Assembly = Assembly.LoadFrom("PDFLibNet64.dll");
            }
            else
            {
                Assembly = Assembly.LoadFrom("PDFLibNet32.dll");
            }
        }

        /// <summary>
        /// Gets the assembly.
        /// </summary>
        /// <value>The assembly.</value>
        public static Assembly Assembly { get; }
    }
}