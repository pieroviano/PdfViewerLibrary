// Ported from the path recording part of pdf.js src/core/font_renderer.js (class Commands) and the draw-op codes of
// src/shared/util.js (DrawOPS, Util.transform, Util.applyTransform), PDF.js project, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77, Apache-2.0. Copyright Mozilla Foundation.
//
// pdf.js emits a flat Float32Array of draw ops with the current transform baked into the coordinates. Here the
// commands are recorded unbaked (MoveTo, LineTo, ... plus Save, Restore, Transform, Scale) in font units, in exactly the
// order pdf.js emits them, and GetPath() replays them into the baked array pdf.js would return.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace PdfViewerLibrary.Engine.Fonts
{
    public enum GlyphCommandType
    {
        MoveTo,
        LineTo,
        /// <summary>Cubic Bezier: x1 y1 x2 y2 x y.</summary>
        CurveTo,
        /// <summary>Quadratic Bezier: xc yc x y.</summary>
        QuadraticCurveTo,
        ClosePath,
        Save,
        Restore,
        /// <summary>Concatenates a matrix [a b c d e f] to the current transform (Util.transform(current, m)).</summary>
        Transform,
        /// <summary>Concatenates [sx 0 0 sy 0 0]. pdf.js font_renderer.js never emits it; supported by replay only.</summary>
        Scale,
    }

    public sealed class GlyphCommand
    {
        private readonly double[] _args;

        public GlyphCommand(GlyphCommandType type, double[] args)
        {
            Type = type;
            _args = args ?? new double[0];
        }

        public GlyphCommandType Type { get; private set; }

        /// <summary>The operands, in font units for drawing commands (a copy).</summary>
        public double[] Args { get { return (double[])_args.Clone(); } }

        internal double[] RawArgs { get { return _args; } }

        public override string ToString()
        {
            return Type + "(" + string.Join(", ", Array.ConvertAll(_args, a => a.ToString(System.Globalization.CultureInfo.InvariantCulture))) + ")";
        }
    }

    /// <summary>A compiled glyph: the pdf.js command sequence in font units plus the font matrix.</summary>
    public sealed class GlyphOutline
    {
        /// <summary>pdf.js DrawOPS values used in the baked path array.</summary>
        public const float OpMoveTo = 0, OpLineTo = 1, OpCurveTo = 2, OpQuadraticCurveTo = 3, OpClosePath = 4;

        /// <summary>The outline of a glyph without contours (pdf.js CompiledFont.NOOP).</summary>
        public static readonly GlyphOutline Empty = new GlyphOutline(new double[] { 1, 0, 0, 1, 0, 0 }, new List<GlyphCommand>());

        private readonly ReadOnlyCollection<GlyphCommand> _commands;
        private readonly double[] _fontMatrix;

        internal GlyphOutline(double[] fontMatrix, IList<GlyphCommand> commands)
        {
            _fontMatrix = fontMatrix;
            _commands = new ReadOnlyCollection<GlyphCommand>(commands);
        }

        /// <summary>Commands in font units. The first one is the Transform by <see cref="FontMatrix"/> (as in pdf.js).</summary>
        public IList<GlyphCommand> Commands { get { return _commands; } }

        /// <summary>The matrix mapping font units to text space (1/unitsPerEm for TrueType, usually 0.001 for CFF).</summary>
        public double[] FontMatrix { get { return (double[])_fontMatrix.Clone(); } }

        public bool IsEmpty { get { return _commands.Count == 0; } }

        /// <summary>
        /// Replays the commands, baking Save/Restore/Transform/Scale into the coordinates: the array pdf.js returns from
        /// <c>Commands.getPath()</c> (Float32Array of op codes followed by their coordinates, fontMatrix applied).
        /// </summary>
        public float[] GetPath()
        {
            var result = new List<float>();
            double[] current = { 1, 0, 0, 1, 0, 0 };
            var stack = new List<double[]>();
            foreach (GlyphCommand c in _commands)
            {
                double[] a = c.RawArgs;
                switch (c.Type)
                {
                    case GlyphCommandType.Save:
                        stack.Add((double[])current.Clone());
                        break;
                    case GlyphCommandType.Restore:
                        if (stack.Count > 0)
                        {
                            current = stack[stack.Count - 1];
                            stack.RemoveAt(stack.Count - 1);
                        }
                        else current = new double[] { 1, 0, 0, 1, 0, 0 };
                        break;
                    case GlyphCommandType.Transform:
                        current = Multiply(current, a);
                        break;
                    case GlyphCommandType.Scale:
                        current = Multiply(current, new double[] { a[0], 0, 0, a[1], 0, 0 });
                        break;
                    case GlyphCommandType.ClosePath:
                        result.Add(OpClosePath);
                        break;
                    default:
                        result.Add(c.Type == GlyphCommandType.MoveTo ? OpMoveTo
                            : c.Type == GlyphCommandType.LineTo ? OpLineTo
                            : c.Type == GlyphCommandType.CurveTo ? OpCurveTo : OpQuadraticCurveTo);
                        for (int i = 0; i + 1 < a.Length; i += 2)
                        {
                            double p0 = a[i], p1 = a[i + 1];
                            result.Add((float)(p0 * current[0] + p1 * current[2] + current[4]));
                            result.Add((float)(p0 * current[1] + p1 * current[3] + current[5]));
                        }
                        break;
                }
            }
            return result.ToArray();
        }

        /// <summary>pdf.js Util.transform(m1, m2).</summary>
        internal static double[] Multiply(double[] m1, double[] m2)
        {
            return new[]
            {
                m1[0] * m2[0] + m1[2] * m2[1],
                m1[1] * m2[0] + m1[3] * m2[1],
                m1[0] * m2[2] + m1[2] * m2[3],
                m1[1] * m2[2] + m1[3] * m2[3],
                m1[0] * m2[4] + m1[2] * m2[5] + m1[4],
                m1[1] * m2[4] + m1[3] * m2[5] + m1[5],
            };
        }
    }
}
