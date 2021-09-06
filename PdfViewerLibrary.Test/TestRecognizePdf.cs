// ***********************************************************************
// Assembly         : PdfViewerLibrary.Test
// Author           : Piero
// Created          : 08-02-2020
//
// Last Modified By : Piero
// Last Modified On : 08-02-2020
// ***********************************************************************
// <copyright file="TestRecognizePdf.cs" company="">
//     Copyright (c) . All rights reserved.
// </copyright>
// <summary></summary>
// ***********************************************************************
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Defines test class TestRecognizePdf.
    /// </summary>
    [TestFixture]
    public class TestRecognizePdf
    {
        /// <summary>
        /// Defines the test method TestRecognize.
        /// </summary>
        [Test]
        public void TestRecognize()
        {
            var recognizeFiles = PdfToTextUtility
                .CreateInstance()
                .RecognizeFiles(Directory.GetFiles("FilesToRecognize", "*.pdf"));
            Assert.IsTrue(recognizeFiles.All(i => !string.IsNullOrEmpty(i)));
        }
    }
}
