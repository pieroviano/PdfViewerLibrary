// ***********************************************************************
// Assembly         : PdfViewerLibrary
// Author           : Piero Viano
// Created          : 07-27-2019
//
// Last Modified By : Piero Viano
// Last Modified On : 04-12-2019
// ***********************************************************************
// <copyright file="ShadowDrawing.cs" company="AutoInform">
//     Copyright © AutoInform 2019-2020
// </copyright>
// <summary></summary>
// ***********************************************************************
using System.Drawing;
using System.Drawing.Drawing2D;

namespace PdfViewerLibrary.Utility
{
    /// <summary>
    /// ShadowDrawing class
    /// </summary>
    public class ShadowDrawing
    {
        /// <summary>
        /// The shadow size
        /// </summary>
        private static readonly int shadowSize = 5;
        /// <summary>
        /// The shadow margin
        /// </summary>
        private static readonly int shadowMargin = 2;

        // static for good performance 
        /// <summary>
        /// The shadow down right
        /// </summary>
        private static readonly Image ShadowDownRight = new Bitmap(Properties.Resources.tshadowdownright);
        /// <summary>
        /// The shadow down left
        /// </summary>
        private static readonly Image ShadowDownLeft = new Bitmap(Properties.Resources.tshadowdownleft);
        /// <summary>
        /// The shadow down
        /// </summary>
        private static readonly Image ShadowDown = new Bitmap(Properties.Resources.tshadowdown);
        /// <summary>
        /// The shadow right
        /// </summary>
        private static readonly Image ShadowRight = new Bitmap(Properties.Resources.tshadowright);
        /// <summary>
        /// The shadow top right
        /// </summary>
        private static readonly Image ShadowTopRight = new Bitmap(Properties.Resources.tshadowtopright);

        /// <summary>
        /// Draws the border bottom.
        /// </summary>
        /// <param name="g">The g.</param>
        /// <param name="p">The p.</param>
        public static void DrawBorderBottom(Graphics g, Point p)
        {
        }

        /// <summary>
        /// Draws the border down right.
        /// </summary>
        /// <param name="g">The g.</param>
        /// <param name="p">The p.</param>
        public static void DrawBorderDownRight(Graphics g, Point p)
        {
        }

        /// <summary>
        /// Draws the border left.
        /// </summary>
        /// <param name="g">The g.</param>
        /// <param name="p">The p.</param>
        public static void DrawBorderLeft(Graphics g, Point p)
        {
        }

        /// <summary>
        /// Draws the border right.
        /// </summary>
        /// <param name="g">The g.</param>
        /// <param name="p">The p.</param>
        public static void DrawBorderRight(Graphics g, Point p)
        {
        }

        /// <summary>
        /// Draws the border top right.
        /// </summary>
        /// <param name="g">The g.</param>
        /// <param name="p">The p.</param>
        public static void DrawBorderTopRight(Graphics g, Point p)
        {
        }

        /// <summary>
        /// Draws the shadow.
        /// </summary>
        /// <param name="g">The g.</param>
        /// <param name="r">The r.</param>
        public static void DrawShadow(Graphics g, Rectangle r)
        {
            r.Offset(shadowSize, shadowSize);
            var shadowRightBrush = new TextureBrush(ShadowRight, WrapMode.Tile);
            var shadowDownBrush = new TextureBrush(ShadowDown, WrapMode.Tile);

            // Translate (move) the brushes so the top or left of the image matches the top or left of the
            // area where it's drawed. If you don't understand why this is necessary, comment it out. 
            // Hint: The tiling would start at 0,0 of the control, so the shadows will be offset a little.
            //shadowDownBrush.TranslateTransform(0, r.Height - shadowSize);
            //shadowRightBrush.TranslateTransform(r.Width - shadowSize, 0);
            shadowDownBrush.TranslateTransform(0, r.Height + r.Y - shadowSize);
            shadowRightBrush.TranslateTransform(r.Width + r.X - shadowSize, 0);

            // Define the rectangles that will be filled with the brush.
            // (where the shadow is drawn)

            var shadowDownRectangle = new Rectangle(
                r.X + shadowSize + shadowMargin, // X
                r.Y + r.Height - shadowSize, // Y
                r.Width - (2 * shadowSize + shadowMargin), // width (stretches)
                shadowSize // height
            );


            var shadowRightRectangle = new Rectangle(
                r.Width - shadowSize + r.X, // X
                shadowSize + shadowMargin + r.Y, // Y
                shadowSize, // width
                r.Height - (shadowSize * 2 + shadowMargin) // height (stretches)
            );

            // And draw the shadow on the right and at the bottom.
            g.FillRectangle(shadowDownBrush, shadowDownRectangle);
            g.FillRectangle(shadowRightBrush, shadowRightRectangle);

            // Now for the corners, draw the 3 5x5 pixel images.
            g.DrawImage(ShadowTopRight,
                new Rectangle(r.Width - shadowSize + r.X, shadowMargin + r.Y, shadowSize, shadowSize));
            g.DrawImage(ShadowDownRight,
                new Rectangle(r.Width - shadowSize + r.X, r.Height - shadowSize + r.Y, shadowSize, shadowSize));
            g.DrawImage(ShadowDownLeft,
                new Rectangle(shadowMargin + r.X, r.Height - shadowSize + r.Y, shadowSize, shadowSize));


            // Memory efficiency
            shadowDownBrush.Dispose();
            shadowRightBrush.Dispose();

            shadowDownBrush = null;
            shadowRightBrush = null;
        }
    }
}