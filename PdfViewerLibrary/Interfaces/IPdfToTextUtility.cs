// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 12-07-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 07-28-2020
// ***********************************************************************
// <copyright file="IPdfToTextUtility.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System.Threading.Tasks;

namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    /// Interface IPdfToTextUtility
    /// </summary>
    public interface IPdfToTextUtility
    {
        /// <summary>
        /// Recognizes the file.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <returns>System.String.</returns>
        string RecognizeFile(string fileName);
        /// <summary>
        /// Recognizes the files.
        /// </summary>
        /// <param name="fileNames">The file names.</param>
        /// <returns>System.String[].</returns>
        string[] RecognizeFiles(string[] fileNames);
        /// <summary>
        /// Recognizes the file.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <param name="timeOut">The time out.</param>
        /// <returns>System.String.</returns>
        string RecognizeFile(string fileName, int timeOut);
        /// <summary>
        /// Recognizes the files.
        /// </summary>
        /// <param name="fileNames">The file names.</param>
        /// <param name="timeOut">The time out.</param>
        /// <returns>System.String[].</returns>
        string[] RecognizeFiles(string[] fileNames, int timeOut);
        /// <summary>
        /// Recognizes the file asynchronous.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <returns>Task&lt;System.String&gt;.</returns>
        Task<string> RecognizeFileAsync(string fileName);
        /// <summary>
        /// Recognizes the files asynchronous.
        /// </summary>
        /// <param name="fileNames">The file names.</param>
        /// <returns>Task&lt;System.String[]&gt;.</returns>
        Task<string[]> RecognizeFilesAsync(string[] fileNames);
        /// <summary>
        /// Recognizes the file asynchronous.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <param name="timeOut">The time out.</param>
        /// <returns>Task&lt;System.String&gt;.</returns>
        Task<string> RecognizeFileAsync(string fileName, int timeOut);
        /// <summary>
        /// Recognizes the files asynchronous.
        /// </summary>
        /// <param name="fileNames">The file names.</param>
        /// <param name="timeOut">The time out.</param>
        /// <returns>Task&lt;System.String[]&gt;.</returns>
        Task<string[]> RecognizeFilesAsync(string[] fileNames, int timeOut);
    }
}