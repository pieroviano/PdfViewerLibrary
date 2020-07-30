// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="IPdfPage.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using PdfViewerLibrary.Model.EventArgs;

namespace PdfViewerLibrary.Interfaces
{
    /// <summary>
    /// IPdfPage interface
    /// </summary>
    /// <seealso cref="System.IDisposable" />
    public interface IPdfPage : IDisposable
    {
        /// <summary>
        /// Gets the text.
        /// </summary>
        /// <value>The text.</value>
        string Text { get; }

        /// <summary>
        /// Gets the text stream.
        /// </summary>
        /// <value>The text stream.</value>
        StreamWriter TextStream { get; }

        /// <summary>
        /// Gets the height.
        /// </summary>
        /// <value>The height.</value>
        double Height { get; }

        /// <summary>
        /// Gets the width.
        /// </summary>
        /// <value>The width.</value>
        double Width { get; }

        /// <summary>
        /// Gets the rotation.
        /// </summary>
        /// <value>The rotation.</value>
        int Rotation { get; }

        /// <summary>
        /// Gets the name of the isoa.
        /// </summary>
        /// <value>The name of the isoa.</value>
        string IsoaName { get; }

        /// <summary>
        /// Gets the word list.
        /// </summary>
        /// <value>The word list.</value>
        IEnumerable<IPdfTextWord> WordList { get; }

        /// <summary>
        /// Gets the images count.
        /// </summary>
        /// <value>The images count.</value>
        int ImagesCount { get; }

        /// <summary>
        /// Extracts the text.
        /// </summary>
        /// <param name="rect">The rect.</param>
        /// <returns>System.String.</returns>
        string ExtractText(Rectangle rect);

        /// <summary>
        /// Gets the bitmap.
        /// </summary>
        /// <param name="dpi">The dpi.</param>
        /// <returns>Bitmap.</returns>
        Bitmap GetBitmap(double dpi);

        /// <summary>
        /// Gets the bitmap.
        /// </summary>
        /// <param name="dpi">The dpi.</param>
        /// <param name="antialias">if set to <c>true</c> [antialias].</param>
        /// <returns>Bitmap.</returns>
        Bitmap GetBitmap(double dpi, bool antialias);

        /// <summary>
        /// Gets the bitmap.
        /// </summary>
        /// <param name="width">The width.</param>
        /// <param name="height">The height.</param>
        /// <returns>Bitmap.</returns>
        Bitmap GetBitmap(int width, int height);

        /// <summary>
        /// Gets the bitmap.
        /// </summary>
        /// <param name="width">The width.</param>
        /// <param name="height">The height.</param>
        /// <param name="antialias">if set to <c>true</c> [antialias].</param>
        /// <returns>Bitmap.</returns>
        Bitmap GetBitmap(int width, int height, bool antialias);

        /// <summary>
        /// Gets the image.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <returns>Image.</returns>
        Image GetImage(int index);

        /// <summary>
        /// Determines whether the specified x has text.
        /// </summary>
        /// <param name="x">The x.</param>
        /// <param name="y">The y.</param>
        /// <returns><c>true</c> if the specified x has text; otherwise, <c>false</c>.</returns>
        bool HasText(int x, int y);

        /// <summary>
        /// Loads the thumbnail.
        /// </summary>
        /// <param name="width">The width.</param>
        /// <param name="height">The height.</param>
        /// <returns>Bitmap.</returns>
        Bitmap LoadThumbnail(int width, int height);

        /// <summary>
        /// Occurs when [render thumbnail finished].
        /// </summary>
        event EventHandler<RenderNotifyFinishedArgs> RenderThumbnailFinished;
    }
}