// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="DoubleBufferMethod.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.Model.Enums
{
    /// <summary>
    /// DoubleBufferMethod enum
    /// </summary>
    public enum DoubleBufferMethod
    {
        /// <summary>
        /// The no double buffer
        /// </summary>
        NoDoubleBuffer,

        /// <summary>
        /// The built in double buffer
        /// </summary>
        BuiltInDoubleBuffer,

        /// <summary>
        /// The built in optimized double buffer
        /// </summary>
        BuiltInOptimizedDoubleBuffer,

        /// <summary>
        /// The manual double buffer11
        /// </summary>
        ManualDoubleBuffer11,

        /// <summary>
        /// The manual double buffer20
        /// </summary>
        ManualDoubleBuffer20
    }
}