// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 08-10-2021
//
// Last Modified By : Piero Viano
// Last Modified On : 08-10-2021
// ***********************************************************************
// <copyright file="PdfToImageHelperInternal.cs" company="AutoInform">
//     Copyright © AutoInform 2019 - 2020
// </copyright>
// <summary></summary>
// ***********************************************************************

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using ConfigurationLibrary.Arguments;
using PdfViewerLibrary.Interfaces;
using PdfViewerLibrary.Utility;

namespace PdfViewerLibrary.Internals
{
    /// <summary>
    /// Class PdfToImageHelperInternal.
    /// Implements the <see cref="IPdfToImageHelper" />
    /// </summary>
    /// <seealso cref="IPdfToImageHelper" />
    internal class PdfToImageHelperInternal : IPdfToImageHelper
    {
        /// <summary>
        /// Gets or sets the height of the border width.
        /// </summary>
        /// <value>The height of the border width.</value>
        public static decimal BorderWidthHeight
        {
            get => ArgumentGetter.Instance.DecimalFromArguments["BorderWidthHeight", 0.03m];
            set => ArgumentGetter.Instance.DecimalFromArguments["BorderWidthHeight"] = value;
        }

        /// <summary>
        /// Converts the PDF to files.
        /// </summary>
        /// <param name="filename">The filename.</param>
        /// <returns>System.String[].</returns>
        public string[] ConvertPdfToFiles(string filename)
        {
            return ConvertPdfToFiles(filename, null);
        }

        /// <summary>
        /// Converts the PDF to files.
        /// </summary>
        /// <param name="filename">The filename.</param>
        /// <param name="dirOut">The dir out.</param>
        /// <returns>System.String[].</returns>
        /// <exception cref="InvalidOperationException">TEMP cannot be null</exception>
        public string[] ConvertPdfToFiles(string filename, string dirOut)
        {
            if (string.IsNullOrEmpty(dirOut))
            {
                dirOut = Path.Combine(Environment.GetEnvironmentVariable("TEMP") ?? throw new InvalidOperationException("TEMP cannot be null"), Guid.NewGuid().ToString("N"));
            }

            var pdfDoc = new PdfWrapperCreator().GetPdfWrapper();
            var list = new List<string>();
            pdfDoc.LoadPdf(filename);

            for (var i = 0; i < pdfDoc.PageCount; i++)
            {
                var img = RenderPage(pdfDoc, i, (double) BorderWidthHeight);

                var combine = Path.Combine(dirOut, string.Format("{0}_{1}.jpg", i, DateTime.Now.ToString("yyyyMMdd-hhmmss")));
                Directory.CreateDirectory(dirOut);
                img.Save(combine);
                list.Add(combine);
            }

            pdfDoc.Dispose();
            return list.ToArray();
        }

        /// <summary>
        /// Renders the page.
        /// </summary>
        /// <param name="doc">The document.</param>
        /// <param name="page">The page.</param>
        /// <param name="borderWidthHeight">Height of the border width.</param>
        /// <returns>Image.</returns>
        private Image RenderPage(IPdfWrapper doc, int page, double borderWidthHeight)
        {
            doc.CurrentPage = page + 1;
            doc.CurrentX = 0;
            doc.CurrentY = 0;

            doc.RenderPage(IntPtr.Zero);

            // create an image to draw the page into
            var buffer = new Bitmap(doc.PageWidth, doc.PageHeight);
            doc.ClientBounds = new Rectangle(0, 0, doc.PageWidth, doc.PageHeight);
            using (var g = Graphics.FromImage(buffer))
            {
                var hdc = g.GetHdc();
                try
                {
                    doc.DrawPageHdc(hdc);
                }
                finally
                {
                    g.ReleaseHdc();
                }

                g.FillRectangle(new SolidBrush(Color.FromKnownColor(KnownColor.White)),
                    new Rectangle(0, 0, (int) (doc.PageWidth * borderWidthHeight), doc.PageHeight));
                g.FillRectangle(new SolidBrush(Color.FromKnownColor(KnownColor.White)),
                    new Rectangle(doc.PageWidth - (int) (doc.PageWidth * borderWidthHeight), 0,
                        (int) (doc.PageWidth * borderWidthHeight), doc.PageHeight));
                g.FillRectangle(new SolidBrush(Color.FromKnownColor(KnownColor.White)),
                    new Rectangle(0, 0, doc.PageWidth, (int) (doc.PageHeight * borderWidthHeight)));
                g.FillRectangle(new SolidBrush(Color.FromKnownColor(KnownColor.White)),
                    new Rectangle(0, doc.PageHeight - (int) (doc.PageHeight * borderWidthHeight), doc.PageWidth,
                        (int) (doc.PageHeight * borderWidthHeight)));
            }

            return buffer;
        }
    }
}