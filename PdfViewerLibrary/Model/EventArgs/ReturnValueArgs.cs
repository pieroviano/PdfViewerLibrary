// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="ReturnValueArgs.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
namespace PdfViewerLibrary.Model.EventArgs
{
    /// <summary>
    /// Class ReturnValueArgs.
    /// Implements the <see cref="System.EventArgs" />
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <seealso cref="System.EventArgs" />
    public class ReturnValueArgs<T> : System.EventArgs
    {
        /// <summary>
        /// Gets or sets a value indicating whether [return value].
        /// </summary>
        /// <value><c>true</c> if [return value]; otherwise, <c>false</c>.</value>
        public T ReturnValue { get; set; }
    }
}