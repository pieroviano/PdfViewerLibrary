// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 01-02-2020
// ***********************************************************************
// <copyright file="ExportHtmlParams.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************

using System;

namespace PdfViewerLibrary.Wrapping.x64
{
    /// <summary>
    /// ExportHtmlParams class
    /// </summary>
    /// <seealso cref="IExportHtmlParams" />
    [Obsolete("The native engine will be removed in the next major version; use the managed engine.")]
    public class ExportHtmlParams : IExportHtmlParams
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="ExportHtmlParams" /> class.
        /// </summary>
        public ExportHtmlParams()
        {
            Item = new PdfLibNetLibrary.ExportHtmlParams();
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ExportHtmlParams" /> class.
        /// </summary>
        /// <param name="item">The item.</param>
        public ExportHtmlParams(PdfLibNetLibrary.ExportHtmlParams item)
        {
            Item = item ?? throw new System.ArgumentNullException(nameof(item));
        }


        /// <summary>
        /// Gets the item.
        /// </summary>
        /// <value>The item.</value>
        public PdfLibNetLibrary.ExportHtmlParams Item { get; }

        /// <summary>
        /// Gets or sets the image extension.
        /// </summary>
        /// <value>The image extension.</value>
        public string ImageExtension
        {
            get => Item.ImageExtension;
            set => Item.ImageExtension = value;
        }

        /// <summary>
        /// Gets or sets the name of the encode.
        /// </summary>
        /// <value>The name of the encode.</value>
        public string EncodeName
        {
            get => Item.EncodeName;
            set => Item.EncodeName = value;
        }

        /// <summary>
        /// Gets or sets a value indicating whether [output hidden text].
        /// </summary>
        /// <value><c>true</c> if [output hidden text]; otherwise, <c>false</c>.</value>
        public bool OutputHiddenText
        {
            get => Item.OutputHiddenText;
            set => Item.OutputHiddenText = value;
        }


        /// <summary>
        /// Gets or sets a value indicating whether [ignore images].
        /// </summary>
        /// <value><c>true</c> if [ignore images]; otherwise, <c>false</c>.</value>
        public bool IgnoreImages
        {
            get => Item.IgnoreImages;
            set => Item.IgnoreImages = value;
        }

        /// <summary>
        /// Gets or sets a value indicating whether [HTML links].
        /// </summary>
        /// <value><c>true</c> if [HTML links]; otherwise, <c>false</c>.</value>
        public bool HtmlLinks
        {
            get => Item.HtmlLinks;
            set => Item.HtmlLinks = value;
        }

        /// <summary>
        /// Gets or sets a value indicating whether [complex mode].
        /// </summary>
        /// <value><c>true</c> if [complex mode]; otherwise, <c>false</c>.</value>
        public bool ComplexMode
        {
            get => Item.ComplexMode;
            set => Item.ComplexMode = value;
        }

        /// <summary>
        /// Gets or sets a value indicating whether [no frames].
        /// </summary>
        /// <value><c>true</c> if [no frames]; otherwise, <c>false</c>.</value>
        public bool NoFrames
        {
            get => Item.NoFrames;
            set => Item.NoFrames = value;
        }

        /// <summary>
        /// Gets or sets the zoom.
        /// </summary>
        /// <value>The zoom.</value>
        public double Zoom
        {
            get => Item.Zoom;
            set => Item.Zoom = value;
        }

        /// <summary>
        /// Gets or sets the JPEG quality.
        /// </summary>
        /// <value>The JPEG quality.</value>
        public int JpegQuality
        {
            get => Item.JpegQuality;
            set => Item.JpegQuality = value;
        }
    }
}