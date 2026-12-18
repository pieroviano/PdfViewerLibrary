// Ported from pdf.js src/core/pattern.js (ShadingType, the IR arrays) and src/shared/util.js (MeshFigureType)
// (pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
//
// pdf.js hands its renderer untyped arrays ("IR"); here each IR is a small typed class carrying the same entries
// in the same order.
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Shading
{
    /// <summary>pdf.js <c>ShadingType</c>.</summary>
    public static class ShadingType
    {
        public const int FunctionBased = 1;
        public const int Axial = 2;
        public const int Radial = 3;
        public const int FreeFormMesh = 4;
        public const int LatticeFormMesh = 5;
        public const int CoonsPatchMesh = 6;
        public const int TensorPatchMesh = 7;
    }

    /// <summary>pdf.js <c>MeshFigureType</c>.</summary>
    public static class MeshFigureType
    {
        public const int Triangles = 1;
        public const int Lattice = 2;
        public const int Patch = 3;
    }

    /// <summary>A mesh figure: indices into the mesh coordinates and colours (pdf.js: Int32Array, then Uint32Array).</summary>
    public sealed class MeshFigure
    {
        public int Type;
        public int[] Coords;
        public int[] Colors;

        /// <summary>Lattice figures only.</summary>
        public int VerticesPerRow;
    }

    /// <summary>A colour stop of an axial/radial shading: offset in [0, 1] and "#rrggbb" or "transparent".</summary>
    public sealed class ColorStop
    {
        public ColorStop(double offset, string color)
        {
            Offset = offset;
            Color = color;
        }

        public double Offset;
        public string Color;
    }

    /// <summary>What pdf.js hands to its renderer for a shading or pattern (the first entry of the IR array).</summary>
    public abstract class ShadingIR
    {
        /// <summary>"RadialAxial", "Mesh", "Dummy" or "TilingPattern".</summary>
        public abstract string Kind { get; }
    }

    /// <summary>IR <c>["RadialAxial", type, bbox, colorStops, p0, p1, r0, r1]</c>.</summary>
    public sealed class RadialAxialShadingIR : ShadingIR
    {
        public override string Kind { get { return "RadialAxial"; } }

        /// <summary>"axial" or "radial".</summary>
        public string Type;
        public double[] Bbox;
        public List<ColorStop> ColorStops;
        public double[] P0;
        public double[] P1;

        /// <summary>Radii; null for axial shadings.</summary>
        public double? R0;
        public double? R1;
    }

    /// <summary>
    /// IR <c>["Mesh", shadingType, posData, colData, vertexCount, bounds, bbox, background]</c>: the triangles
    /// expanded to vertices; <c>PosData</c> holds x, y per vertex, <c>ColData</c> r, g, b, 0 per vertex.
    /// </summary>
    public sealed class MeshShadingIR : ShadingIR
    {
        public override string Kind { get { return "Mesh"; } }

        public int ShadingType;
        public float[] PosData;
        public byte[] ColData;
        public int VertexCount;
        public double[] Bounds;
        public double[] Bbox;

        /// <summary>Background RGB or null.</summary>
        public byte[] Background;
    }

    /// <summary>IR <c>["Dummy"]</c>: the shading could not be parsed.</summary>
    public sealed class DummyShadingIR : ShadingIR
    {
        public override string Kind { get { return "Dummy"; } }
    }

    /// <summary>
    /// IR <c>["TilingPattern", color, operatorList, matrix, bbox, xstep, ystep, paintType, tilingType, needsIsolation]</c>.
    /// </summary>
    public sealed class TilingPatternIR : ShadingIR
    {
        public override string Kind { get { return "TilingPattern"; } }

        public object Color;
        public object OperatorList;
        public double[] Matrix;
        public double[] Bbox;
        public double XStep;
        public double YStep;
        public int PaintType;
        public int TilingType;
        public bool NeedsIsolation;
    }
}
