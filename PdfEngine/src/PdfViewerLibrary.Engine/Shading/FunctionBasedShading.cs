// Ported from pdf.js src/core/pattern.js (FunctionBasedShading, buildMeshVertexData)
// (pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Functions;

namespace PdfViewerLibrary.Engine.Shading
{
    /// <summary>Type 1 shading: a 2-in, n-out function sampled over a rectangular domain.</summary>
    public sealed class FunctionBasedShading : BaseShading
    {
        /// <summary>Maximum grid steps per axis to avoid huge meshes.</summary>
        public const int MaxStepCount = 512;

        private readonly ColorSpace _cs;
        private readonly PdfFunction _fn;

        public FunctionBasedShading(Dict dict, ColorSpace cs, PdfFunction fn)
        {
            Bbox = DocumentUtils.LookupNormalRect(dict.GetArray("BBox"), null);

            Background = dict.Has("Background") ? cs.GetRgb(RadialAxialShading.BackgroundComponents(dict), 0) : null;

            // Domain [x0, x1, y0, y1]; defaults to [0, 1, 0, 1].
            Domain = ShadingUtil.LookupRect(dict.GetArray("Domain"), new double[] { 0, 1, 0, 1 });

            // Matrix maps shading (domain) space to user space; defaults to identity.
            Matrix = ShadingUtil.LookupMatrix(dict.GetArray("Matrix"), (double[])ShadingUtil.IdentityMatrix.Clone());

            // Transform the four domain corners to find the user-space bounding box.
            double x0 = Domain[0], x1 = Domain[1], y0 = Domain[2], y1 = Domain[3];
            Bounds = ShadingUtil.NewBboxInit();
            ShadingUtil.AxialAlignedBoundingBox(new[] { x0, y0, x1, y1 }, Matrix, Bounds);
            _cs = cs;
            _fn = fn;
        }

        public double[] Bbox { get; private set; }

        /// <summary>Background RGB or null.</summary>
        public byte[] Background { get; private set; }

        /// <summary>[x0, x1, y0, y1].</summary>
        public double[] Domain { get; private set; }

        public double[] Matrix { get; private set; }

        /// <summary>User-space bounding box of the transformed domain.</summary>
        public double[] Bounds { get; private set; }

        /// <summary>The sampling grid (steps along x and y) for a page transform.</summary>
        public int[] GetSamplingGrid(double[] transform)
        {
            double x0 = Domain[0], x1 = Domain[1], y0 = Domain[2], y1 = Domain[3];
            double[] m = ShadingUtil.Transform(transform, Matrix);
            double a = m[0], b = m[1], c = m[2], d = m[3];
            // Sample at roughly one step per page unit along each domain axis, capped
            // for performance. The mesh vertices themselves stay in user space.
            return new[]
            {
                Steps(x1 - x0, Math.Sqrt(a * a + b * b)),
                Steps(y1 - y0, Math.Sqrt(c * c + d * d))
            };
        }

        private static int Steps(double span, double scale)
        {
            return (int)JsMath.Clamp(Math.Ceiling(Math.Abs(span) * scale), 1, MaxStepCount);
        }

        /// <summary>A type 1 IR needs a sampling grid; use <see cref="GetIR(int[])"/>.</summary>
        public override ShadingIR GetIR()
        {
            throw new InvalidOperationException("A function based shading needs a sampling grid: use GetIR(int[]).");
        }

        public MeshShadingIR GetIR(int[] samplingGrid)
        {
            int stepsX = samplingGrid[0], stepsY = samplingGrid[1];
            double x0 = Domain[0], x1 = Domain[1], y0 = Domain[2], y1 = Domain[3];
            int verticesPerRow = stepsX + 1;
            int totalVertices = (stepsY + 1) * verticesPerRow;
            var coords = new float[totalVertices * 2];
            var colors = new byte[totalVertices * 4];

            int numComps = _cs.NumComps;
            var xyBuf = new double[2];
            // Batch colors to reduce ICC Wasm calls and bound temporary memory.
            int batchSize = ShadingUtil.GetColorConversionBatchSize(totalVertices, numComps);
            var comps = new double[batchSize * numComps];
            double rangeX = (x1 - x0) / stepsX;
            double rangeY = (y1 - y0) / stepsY;
            double halfStepX = rangeX / 2;
            double halfStepY = rangeY / 2;
            int coordOffset = 0;
            int batchCount = 0;
            int colorOffset = 0;
            for (int row = 0; row <= stepsY; row++)
            {
                double yDomain = y0 + rangeY * row;
                // Evaluate half a step inside at boundary vertices to avoid a spurious
                // strip for discontinuous functions; vertex positions stay unchanged.
                xyBuf[1] = ShadingUtil.F32(row == stepsY ? yDomain - halfStepY : yDomain);
                for (int col = 0; col <= stepsX; col++)
                {
                    double xDomain = x0 + rangeX * col;
                    xyBuf[0] = ShadingUtil.F32(col == stepsX ? xDomain - halfStepX : xDomain);
                    int compOffset = batchCount * numComps;
                    _fn.Invoke(xyBuf, 0, comps, compOffset);
                    for (int k = 0; k < numComps; k++)
                    {
                        comps[compOffset + k] = ShadingUtil.F32(comps[compOffset + k]);
                    }
                    batchCount++;

                    coords[coordOffset] = (float)xDomain;
                    coords[coordOffset + 1] = (float)yDomain;
                    ShadingUtil.ApplyTransform(coords, Matrix, coordOffset);
                    coordOffset += 2;

                    if (batchCount == batchSize || coordOffset == coords.Length)
                    {
                        _cs.GetRgbItems(comps, batchCount, colors, colorOffset, 1);
                        colorOffset += batchCount * 4;
                        batchCount = 0;
                    }
                }
            }
            var indices = new int[totalVertices];
            for (int i = 0; i < totalVertices; i++)
            {
                indices[i] = i;
            }
            var figures = new List<MeshFigure>
            {
                new MeshFigure { Type = MeshFigureType.Lattice, Coords = indices, Colors = indices, VerticesPerRow = verticesPerRow }
            };
            MeshShadingIR ir = MeshShading.BuildMeshVertexData(coords, colors, figures);
            ir.ShadingType = ShadingType.FunctionBased;
            ir.Bounds = Bounds;
            ir.Bbox = Bbox;
            ir.Background = Background;
            return ir;
        }
    }
}
