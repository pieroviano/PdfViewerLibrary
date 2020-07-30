// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-14-2019
// ***********************************************************************
// <copyright file="GdiInterop.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using PdfViewerLibrary.Model.Enums;

/* to be example to the xoring problem 
 * i ve written a simple namespace to referance to standat GDI.
 * But the GDIDraw namespace 
 * doesnt referance to whole methots such as drawing 
 * rectangles or other shapes
 * but can easily be enhanged if necessary */
namespace PdfViewerLibrary.Utility
{
    /// <summary>
    /// GdiInterop class
    /// </summary>
    public class GdiInterop
    {
        /// <summary>
        /// The GRP
        /// </summary>
        private readonly Graphics grp;
        /// <summary>
        /// The HDC
        /// </summary>
        private readonly IntPtr hdc;

        /// <summary>
        /// Initializes a new instance of the <see cref="GdiInterop" /> class.
        /// </summary>
        /// <param name="ptrHdc">The PTR HDC.</param>
        public GdiInterop(IntPtr ptrHdc)
        {
            grp = null;
            hdc = ptrHdc;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="GdiInterop" /> class.
        /// </summary>
        /// <param name="g">The g.</param>
        public GdiInterop(Graphics g)
        {
            grp = g;
            hdc = grp.GetHdc();
        }

        /// <summary>
        /// Creates the pen.
        /// </summary>
        /// <param name="fnPenStyle">The function pen style.</param>
        /// <param name="nWidth">Width of the n.</param>
        /// <param name="crColor">Color of the cr.</param>
        /// <returns>IntPtr.</returns>
        [DllImport(
            "gdi32.dll")]
        public static extern IntPtr CreatePen(
            PenStyles fnPenStyle, // pen style
            int nWidth, // pen width
            int crColor // pen color
        );

        /// <summary>
        /// Creates the pen.
        /// </summary>
        /// <param name="fnPenStyle">The function pen style.</param>
        /// <param name="nWidth">Width of the n.</param>
        /// <param name="crColor">Color of the cr.</param>
        /// <returns>IntPtr.</returns>
        public IntPtr CreatePEN(
            PenStyles fnPenStyle, // pen style
            int nWidth, // pen width
            int crColor // pen color
        )
        {
            return CreatePen(fnPenStyle, nWidth, crColor);
        }

        /// <summary>
        /// Deletes the object.
        /// </summary>
        /// <param name="hObject">The h object.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        [DllImport(
            "gdi32.dll")]
        public static extern bool DeleteObject(IntPtr hObject
            // handle to graphic object
        );

        /// <summary>
        /// Draws the line.
        /// </summary>
        /// <param name="color">The color.</param>
        /// <param name="p1">The p1.</param>
        /// <param name="p2">The p2.</param>
        public void DrawLine(Color color, Point p1, Point p2)
        {
            SetROP2(DrawingMode.R2_XORPEN);
            var gdipen = CreatePEN(PenStyles.PS_SOLID, 2, Rgb(color.R, color.G, color.B));
            IntPtr oldpen;
            oldpen = SelectObject(gdipen);
            MoveTo(p1.X, p1.Y);
            LineTo(p2.X, p2.X);
            SelectObject(oldpen);
            PublicDeleteObject(gdipen);
        }

        /// <summary>
        /// Lines to.
        /// </summary>
        /// <param name="X">The x.</param>
        /// <param name="Y">The y.</param>
        public void LineTo(int X, int Y)
        {
            LineTo(hdc, X, Y);
        }

        /// <summary>
        /// Lines to.
        /// </summary>
        /// <param name="hdc">The HDC.</param>
        /// <param name="nXEnd">The n x end.</param>
        /// <param name="nYEnd">The n y end.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        [DllImport(
            "gdi32.dll")]
        public static extern bool LineTo(
            IntPtr hdc, // device context handle
            int nXEnd, // x-coordinate of line's ending point
            int nYEnd // y-coordinate of line's ending point
        );

        /// <summary>
        /// Moves to.
        /// </summary>
        /// <param name="X">The x.</param>
        /// <param name="Y">The y.</param>
        public void MoveTo(int X, int Y)
        {
            MoveToEx(hdc, X, Y, 0);
        }

        /// <summary>
        /// Moves to ex.
        /// </summary>
        /// <param name="hdc">The HDC.</param>
        /// <param name="X">The x.</param>
        /// <param name="Y">The y.</param>
        /// <param name="oldp">The oldp.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        [DllImport(
            "gdi32.dll")]
        public static extern bool MoveToEx(
            IntPtr hdc, // handle to device context
            int X, // x-coordinate of new current position
            int Y, // y-coordinate of new current position
            int oldp // pointer to old current position
        );

        /// <summary>
        /// Deletes the object.
        /// </summary>
        /// <param name="hObject">The h object.</param>
        /// <returns><c>true</c> if XXXX, <c>false</c> otherwise.</returns>
        public bool PublicDeleteObject(IntPtr hObject)
        {
            return DeleteObject(hObject);
        }

        /// <summary>
        /// RGBs the specified r.
        /// </summary>
        /// <param name="r">The r.</param>
        /// <param name="g">The g.</param>
        /// <param name="b">The b.</param>
        /// <returns>System.Int32.</returns>
        public static int Rgb(int r, int g, int b)
        {
            return r | (g << 8) | (b << 16);
        }

        /// <summary>
        /// Selects the object.
        /// </summary>
        /// <param name="hgdiobj">The hgdiobj.</param>
        /// <returns>IntPtr.</returns>
        public IntPtr SelectObject(
            IntPtr hgdiobj // handle to object
        )
        {
            return SelectObject(hdc, hgdiobj);
        }

        /// <summary>
        /// Selects the object.
        /// </summary>
        /// <param name="hdc">The HDC.</param>
        /// <param name="hgdiobj">The hgdiobj.</param>
        /// <returns>IntPtr.</returns>
        [DllImport(
            "gdi32.dll")]
        public static extern IntPtr SelectObject(
            IntPtr hdc, // handle to device context
            IntPtr hgdiobj // handle to object
        );

        /// <summary>
        /// Sets the ro p2.
        /// </summary>
        /// <param name="fnDrawMode">The function draw mode.</param>
        /// <returns>System.Int32.</returns>
        public int SetROP2(DrawingMode fnDrawMode)
        {
            return SetROP2(hdc, fnDrawMode);
        }

        /// <summary>
        /// Sets the ro p2.
        /// </summary>
        /// <param name="hdc">The HDC.</param>
        /// <param name="fnDrawMode">The function draw mode.</param>
        /// <returns>System.Int32.</returns>
        [DllImport(
            "gdi32.dll")]
        public static extern int SetROP2(
            IntPtr hdc, // handle of device context
            DrawingMode fnDrawMode // drawing mode
        );

        /// <summary>
        /// Finalizes an instance of the <see cref="GdiInterop" /> class.
        /// </summary>
        ~GdiInterop()
        {
            if (grp != null)
            {
                grp.ReleaseHdc(hdc);
            }
        }
    }
}