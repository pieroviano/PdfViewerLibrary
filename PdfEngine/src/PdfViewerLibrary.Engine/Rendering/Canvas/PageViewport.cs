// Ported from pdf.js src/display/page_viewport.js (PageViewport), PDF.js commit 79cabe3657648676ceaeb76d3677fd1abff73e77,
// Apache-2.0, Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
// Left out: rawDims, clone, convertToViewportPoint/Rect and convertToPdfPoint (not needed to render).
using System;

namespace PdfViewerLibrary.Engine.Rendering.Canvas
{
    /// <summary>Maps the PDF coordinate system of a page box to bitmap pixels for a scale and rotation.</summary>
    public sealed class PageViewport
    {
        public PageViewport(double[] viewBox, double userUnit, double scale, int rotation, double offsetX = 0,
            double offsetY = 0, bool dontFlip = false)
        {
            if (viewBox == null || viewBox.Length < 4) throw new ArgumentException("The view box needs 4 numbers.", "viewBox");
            ViewBox = viewBox;
            UserUnit = userUnit;
            Scale = scale;
            Rotation = rotation;
            OffsetX = offsetX;
            OffsetY = offsetY;

            scale *= userUnit; // Take the userUnit into account.

            double centerX = (viewBox[2] + viewBox[0]) / 2;
            double centerY = (viewBox[3] + viewBox[1]) / 2;
            double rotateA, rotateB, rotateC, rotateD;
            rotation %= 360;
            if (rotation < 0) rotation += 360;
            switch (rotation)
            {
                case 180: rotateA = -1; rotateB = 0; rotateC = 0; rotateD = 1; break;
                case 90: rotateA = 0; rotateB = 1; rotateC = 1; rotateD = 0; break;
                case 270: rotateA = 0; rotateB = -1; rotateC = -1; rotateD = 0; break;
                case 0: rotateA = 1; rotateB = 0; rotateC = 0; rotateD = -1; break;
                default: throw new ArgumentException("PageViewport: Invalid rotation, must be a multiple of 90 degrees.");
            }
            if (dontFlip)
            {
                rotateC = -rotateC;
                rotateD = -rotateD;
            }

            double offsetCanvasX, offsetCanvasY, width, height;
            if (rotateA == 0)
            {
                offsetCanvasX = Math.Abs(centerY - viewBox[1]) * scale + offsetX;
                offsetCanvasY = Math.Abs(centerX - viewBox[0]) * scale + offsetY;
                width = (viewBox[3] - viewBox[1]) * scale;
                height = (viewBox[2] - viewBox[0]) * scale;
            }
            else
            {
                offsetCanvasX = Math.Abs(centerX - viewBox[0]) * scale + offsetX;
                offsetCanvasY = Math.Abs(centerY - viewBox[1]) * scale + offsetY;
                width = (viewBox[2] - viewBox[0]) * scale;
                height = (viewBox[3] - viewBox[1]) * scale;
            }
            Transform = new[]
            {
                rotateA * scale,
                rotateB * scale,
                rotateC * scale,
                rotateD * scale,
                offsetCanvasX - rotateA * scale * centerX - rotateC * scale * centerY,
                offsetCanvasY - rotateB * scale * centerX - rotateD * scale * centerY,
            };
            Width = width;
            Height = height;
        }

        /// <summary>
        /// The viewport of a page: the page box, the page /Rotate plus the extra <see cref="PageRenderOptions.Rotation"/>,
        /// scaled by <see cref="PageRenderOptions.Dpi"/> / 72.
        /// </summary>
        public static PageViewport Create(double[] view, int pageRotate, double userUnit, PageRenderOptions options)
        {
            if (options == null) options = new PageRenderOptions();
            return new PageViewport(view, userUnit <= 0 ? 1 : userUnit, options.Dpi / 72.0, pageRotate + options.Rotation,
                options.OffsetX, options.OffsetY);
        }

        public double[] ViewBox { get; private set; }
        public double UserUnit { get; private set; }
        public double Scale { get; private set; }
        public int Rotation { get; private set; }
        public double OffsetX { get; private set; }
        public double OffsetY { get; private set; }

        /// <summary>The 6 entries of the matrix from PDF default user space to pixels.</summary>
        public double[] Transform { get; private set; }

        public double Width { get; private set; }
        public double Height { get; private set; }

        /// <summary>The bitmap width: the page width in pixels, truncated as the reference engine does (at least 1).</summary>
        public int PixelWidth { get { return Math.Max(1, (int)Math.Floor(Width + 1e-6)); } }

        /// <summary>The bitmap height: the page height in pixels, truncated as the reference engine does (at least 1).</summary>
        public int PixelHeight { get { return Math.Max(1, (int)Math.Floor(Height + 1e-6)); } }
    }
}
