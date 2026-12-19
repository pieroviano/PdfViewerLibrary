using System;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace PdfViewerLibrary.Platform
{
    /// <summary>
    /// The zoom selection frame as an overlay of the paint of a control: it is remembered, the control is invalidated and
    /// <see cref="Paint" /> draws it at the end of the next paint. Shared by the Windows and GTK platform services.
    /// </summary>
    internal sealed class RubberFrameOverlay
    {
        private readonly ConditionalWeakTable<Control, Frame> _frames = new ConditionalWeakTable<Control, Frame>();

        /// <summary>Remembers the frame whose opposite corners are <paramref name="start" /> and <paramref name="end" />.</summary>
        public void Set(Control control, Color color, Point start, Point end)
        {
            Frame old;
            var dirty = Bounds(new Frame(color, start, end));
            if (_frames.TryGetValue(control, out old))
            {
                dirty = Rectangle.Union(dirty, Bounds(old));
                _frames.Remove(control);
            }

            _frames.Add(control, new Frame(color, start, end));
            control.Invalidate(dirty);
        }

        /// <summary>Draws the frame of <paramref name="control" />, if any.</summary>
        public void Paint(Control control, Graphics graphics)
        {
            Frame frame;
            if (_frames.TryGetValue(control, out frame))
            {
                var left = Math.Min(frame.Start.X, frame.End.X);
                var top = Math.Min(frame.Start.Y, frame.End.Y);
                using (var pen = new Pen(frame.Color, 2))
                {
                    graphics.DrawRectangle(pen, left, top, Math.Abs(frame.End.X - frame.Start.X), Math.Abs(frame.End.Y - frame.Start.Y));
                }
            }
        }

        /// <summary>Forgets the frame of <paramref name="control" /> and invalidates it.</summary>
        public void Clear(Control control)
        {
            Frame frame;
            if (_frames.TryGetValue(control, out frame))
            {
                _frames.Remove(control);
                control.Invalidate(Bounds(frame));
            }
        }

        // The frame and its 2 pixel pen, with a margin for rounding.
        private static Rectangle Bounds(Frame frame)
        {
            var left = Math.Min(frame.Start.X, frame.End.X);
            var top = Math.Min(frame.Start.Y, frame.End.Y);
            return new Rectangle(left - 3, top - 3, Math.Abs(frame.End.X - frame.Start.X) + 6, Math.Abs(frame.End.Y - frame.Start.Y) + 6);
        }

        private sealed class Frame
        {
            public Frame(Color color, Point start, Point end)
            {
                Color = color;
                Start = start;
                End = end;
            }

            public Color Color { get; }

            public Point Start { get; }

            public Point End { get; }
        }
    }
}
