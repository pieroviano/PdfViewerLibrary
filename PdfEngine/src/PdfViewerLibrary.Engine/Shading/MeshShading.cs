// Ported from pdf.js src/core/pattern.js (MeshShading, MeshStreamReader, mesh helpers)
// (pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
//
// Typed arrays: coordinates are float[] (Float32Array, x/y pairs), colours byte[] (Uint8Array, 4 bytes per colour:
// r, g, b and a padding byte), figure indices int[] (Int32Array / Uint32Array; indices never exceed int.MaxValue).
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Functions;

namespace PdfViewerLibrary.Engine.Shading
{
    internal sealed class MeshDecodeContext
    {
        public int BitsPerCoordinate;
        public int BitsPerComponent;
        public int BitsPerFlag;
        public double[] Decode;
        public PdfFunction ColorFn;
        public ColorSpace ColorSpace;
        public int NumComps;

        // pdf.js reads an absent /Decode lazily (TypeError on first access).
        public double D(int i)
        {
            if (Decode == null) throw new FormatError("Missing /Decode.");
            return i < Decode.Length ? Decode[i] : double.NaN;
        }
    }

    internal sealed class MeshStreamReader
    {
        private const double TwoPowMinus32 = 2.3283064365386963e-10;
        private readonly BaseStream _stream;
        private readonly MeshDecodeContext _context;
        private readonly bool _hasEnd;
        private int _buffer;
        private int _bufferLength;
        private readonly double[] _tmpCompsBuf;
        private readonly double[] _tmpCsCompsBuf;

        public MeshStreamReader(BaseStream stream, MeshDecodeContext context)
        {
            _stream = stream;
            _context = context;
            // pdf.js checks `stream.end`, which only plain streams define (and which is 0 for an empty one).
            _hasEnd = !(stream is DecodeStream) && stream.End != 0;
            _tmpCompsBuf = new double[context.NumComps];
            _tmpCsCompsBuf = context.ColorFn != null ? new double[context.ColorSpace.NumComps] : _tmpCompsBuf;
        }

        public bool HasData
        {
            get
            {
                if (_hasEnd)
                {
                    return _stream.Pos < _stream.End;
                }
                if (_bufferLength > 0)
                {
                    return true;
                }
                int nextByte = _stream.GetByte();
                if (nextByte < 0)
                {
                    return false;
                }
                _buffer = nextByte;
                _bufferLength = 8;
                return true;
            }
        }

        // JS shifts operate on 32-bit signed integers: a short read (-1 from getByte) gives negative values.
        public long ReadBits(int n)
        {
            int buffer = _buffer;
            int bufferLength = _bufferLength;

            unchecked
            {
                if (n == 32)
                {
                    if (bufferLength == 0)
                    {
                        return (uint)_stream.GetInt32();
                    }
                    int b1 = _stream.GetByte();
                    int b2 = _stream.GetByte();
                    int b3 = _stream.GetByte();
                    buffer = (buffer << 24) | (b1 << 16) | (b2 << 8) | b3;
                    int nextByte = _stream.GetByte();
                    _buffer = nextByte & ((1 << bufferLength) - 1);
                    return (uint)((buffer << (8 - bufferLength)) | ((nextByte & 0xff) >> bufferLength));
                }
                if (n == 8 && bufferLength == 0)
                {
                    return _stream.GetByte();
                }
                while (bufferLength < n)
                {
                    buffer = (buffer << 8) | _stream.GetByte();
                    bufferLength += 8;
                }
                bufferLength -= n;
                _bufferLength = bufferLength;
                _buffer = buffer & ((1 << bufferLength) - 1);
                return buffer >> bufferLength;
            }
        }

        public void Align()
        {
            _buffer = 0;
            _bufferLength = 0;
        }

        public long ReadFlag()
        {
            return ReadBits(_context.BitsPerFlag);
        }

        public double[] ReadCoordinate()
        {
            int bits = _context.BitsPerCoordinate;
            long xi = ReadBits(bits);
            long yi = ReadBits(bits);
            double scale = bits < 32 ? 1.0 / ((1 << bits) - 1) : TwoPowMinus32;
            return new[]
            {
                xi * scale * (_context.D(1) - _context.D(0)) + _context.D(0),
                yi * scale * (_context.D(3) - _context.D(2)) + _context.D(2)
            };
        }

        public byte[] ReadComponents()
        {
            int bits = _context.BitsPerComponent;
            double scale = bits < 32 ? 1.0 / ((1 << bits) - 1) : TwoPowMinus32;
            double[] components = _tmpCompsBuf;
            for (int i = 0, j = 4; i < _context.NumComps; i++, j += 2)
            {
                long ci = ReadBits(bits);
                components[i] = ShadingUtil.F32(ci * scale * (_context.D(j + 1) - _context.D(j)) + _context.D(j));
            }
            double[] color = _tmpCsCompsBuf;
            if (_context.ColorFn != null)
            {
                _context.ColorFn.Invoke(components, 0, color, 0);
                for (int i = 0; i < color.Length; i++)
                {
                    color[i] = ShadingUtil.F32(color[i]);
                }
            }
            return _context.ColorSpace.GetRgb(color, 0);
        }
    }

    /// <summary>Mesh shadings (types 4-7), decoded to vertices, colours and figures.</summary>
    public sealed class MeshShading : BaseShading
    {
        public const int MinSplitPatchChunksAmount = 3;
        public const int MaxSplitPatchChunksAmount = 20;

        /// <summary>Count of triangles per entire mesh bounds.</summary>
        public const double TriangleDensity = 20;
        private const double PatchChunkSize = 2;

        private static Dictionary<int, float[][]> _bCache;
        private static readonly object BCacheLock = new object();

        private readonly int _shadingType;

        // Decoding state; dropped once the packed arrays are built at the end of the constructor.
        private List<double[]> _coords = new List<double[]>();
        private List<byte[]> _colors = new List<byte[]>();

        public MeshShading(BaseStream stream, ColorSpace cs, PdfFunction fn)
        {
            Dict dict = stream.Dict;
            object type = dict.Get("ShadingType");
            _shadingType = PdfNumber.IsNumber(type) ? PdfNumber.ToInt(type) : 0;
            Bbox = DocumentUtils.LookupNormalRect(dict.GetArray("BBox"), null);
            Background = dict.Has("Background") ? cs.GetRgb(RadialAxialShading.BackgroundComponents(dict), 0) : null;

            Figures = new List<MeshFigure>();

            object bitsPerCoordinate = dict.Get("BitsPerCoordinate"),
                bitsPerComponent = dict.Get("BitsPerComponent"),
                bitsPerFlag = dict.Get("BitsPerFlag");

            if (!IsOneOf(bitsPerCoordinate, 1, 2, 4, 8, 12, 16, 24, 32))
            {
                throw new FormatError("Invalid /BitsPerCoordinate: " + bitsPerCoordinate);
            }
            if (!IsOneOf(bitsPerComponent, 1, 2, 4, 8, 12, 16))
            {
                throw new FormatError("Invalid /BitsPerComponent: " + bitsPerComponent);
            }
            if (_shadingType != ShadingType.LatticeFormMesh && !IsOneOf(bitsPerFlag, 2, 4, 8))
            {
                throw new FormatError("Invalid /BitsPerFlag: " + bitsPerFlag);
            }

            var decodeContext = new MeshDecodeContext
            {
                BitsPerCoordinate = PdfNumber.ToInt(bitsPerCoordinate),
                BitsPerComponent = PdfNumber.ToInt(bitsPerComponent),
                BitsPerFlag = PdfNumber.IsNumber(bitsPerFlag) ? PdfNumber.ToInt(bitsPerFlag) : 0,
                Decode = ShadingUtil.ToDoubles(dict.GetArray("Decode")),
                ColorFn = fn,
                ColorSpace = cs,
                NumComps = fn != null ? 1 : cs.NumComps
            };
            var reader = new MeshStreamReader(stream, decodeContext);

            bool patchMesh = false;
            switch (_shadingType)
            {
                case ShadingType.FreeFormMesh:
                    DecodeType4Shading(reader);
                    break;
                case ShadingType.LatticeFormMesh:
                    int verticesPerRow = ShadingUtil.ToInt32(dict.Get("VerticesPerRow"));
                    if (verticesPerRow < 2)
                    {
                        throw new FormatError("Invalid VerticesPerRow");
                    }
                    DecodeType5Shading(reader, verticesPerRow);
                    break;
                case ShadingType.CoonsPatchMesh:
                    DecodeType6Shading(reader);
                    patchMesh = true;
                    break;
                case ShadingType.TensorPatchMesh:
                    DecodeType7Shading(reader);
                    patchMesh = true;
                    break;
                default:
                    throw new InvalidOperationException("Unsupported mesh type.");
            }

            if (patchMesh)
            {
                // Dirty bounds calculation, to determine how dense the triangles will be.
                UpdateBounds();
                for (int i = 0, ii = Figures.Count; i < ii; i++)
                {
                    BuildFigureFromPatch(i);
                }
            }
            // Calculate bounds.
            UpdateBounds();

            PackData();
        }

        private static bool IsOneOf(object value, params int[] allowed)
        {
            if (!PdfNumber.IsNumber(value)) return false;
            double d = PdfNumber.ToDouble(value);
            foreach (int a in allowed)
            {
                if (d == a) return true;
            }
            return false;
        }

        public int ShadingTypeValue { get { return _shadingType; } }

        public double[] Bbox { get; private set; }

        /// <summary>Background RGB or null.</summary>
        public byte[] Background { get; private set; }

        /// <summary>Packed vertex coordinates (x, y pairs).</summary>
        public float[] Coords { get; private set; }

        /// <summary>Packed vertex colours: r, g, b and a zero padding byte per colour.</summary>
        public byte[] Colors { get; private set; }

        public List<MeshFigure> Figures { get; private set; }

        /// <summary>Bounding box [minX, minY, maxX, maxY] of all vertex coordinates.</summary>
        public double[] Bounds { get; private set; }

        // The element at a negative position from the end; pdf.js reads `undefined` (stored as 0) out of range.
        private static int At(List<int> list, int fromEnd)
        {
            int idx = list.Count + fromEnd;
            return idx >= 0 && idx < list.Count ? list[idx] : 0;
        }

        private void DecodeType4Shading(MeshStreamReader reader)
        {
            List<double[]> coords = _coords;
            List<byte[]> colors = _colors;
            var ps = new List<int>(); // not maintaining cs since that will match ps
            int verticesLeft = 0; // assuming we have all data to start a new triangle
            while (reader.HasData)
            {
                long f = reader.ReadFlag();
                double[] coord = reader.ReadCoordinate();
                byte[] color = reader.ReadComponents();
                if (verticesLeft == 0)
                {
                    // ignoring flags if we started a triangle
                    if (!(0 <= f && f <= 2))
                    {
                        throw new FormatError("Unknown type4 flag");
                    }
                    switch ((int)f)
                    {
                        case 0:
                            verticesLeft = 3;
                            break;
                        case 1:
                            {
                                int a = At(ps, -2), b = At(ps, -1);
                                ps.Add(a);
                                ps.Add(b);
                                verticesLeft = 1;
                                break;
                            }
                        case 2:
                            {
                                int a = At(ps, -3), b = At(ps, -1);
                                ps.Add(a);
                                ps.Add(b);
                                verticesLeft = 1;
                                break;
                            }
                    }
                }
                ps.Add(coords.Count);
                coords.Add(coord);
                colors.Add(color);
                verticesLeft--;

                reader.Align();
            }
            Figures.Add(new MeshFigure { Type = MeshFigureType.Triangles, Coords = ps.ToArray(), Colors = ps.ToArray() });
        }

        private void DecodeType5Shading(MeshStreamReader reader, int verticesPerRow)
        {
            List<double[]> coords = _coords;
            List<byte[]> colors = _colors;
            var ps = new List<int>(); // not maintaining cs since that will match ps
            while (reader.HasData)
            {
                double[] coord = reader.ReadCoordinate();
                byte[] color = reader.ReadComponents();
                ps.Add(coords.Count);
                coords.Add(coord);
                colors.Add(color);
            }
            Figures.Add(new MeshFigure
            {
                Type = MeshFigureType.Lattice,
                Coords = ps.ToArray(),
                Colors = ps.ToArray(),
                VerticesPerRow = verticesPerRow
            });
        }

        // Adds a Coons patch interior control point (p11, p12, p21 or p22) computed from other control points
        // (indices into the coordinates); returns its index.
        private int AddInteriorPoint(int a, int b, int c, int d, int e, int f, int g, int h)
        {
            List<double[]> coords = _coords;
            int index = coords.Count;
            coords.Add(new[]
            {
                (-4 * coords[a][0] - coords[b][0] + 6 * (coords[c][0] + coords[d][0]) - 2 * (coords[e][0] + coords[f][0]) +
                    3 * (coords[g][0] + coords[h][0])) / 9,
                (-4 * coords[a][1] - coords[b][1] + 6 * (coords[c][1] + coords[d][1]) - 2 * (coords[e][1] + coords[f][1]) +
                    3 * (coords[g][1] + coords[h][1])) / 9
            });
            return index;
        }

        private void DecodeType6Shading(MeshStreamReader reader)
        {
            // A special case of Type 7. The p11, p12, p21, p22 automatically filled
            List<double[]> coords = _coords;
            List<byte[]> colors = _colors;
            var ps = new int[16]; // p00, p10, ..., p30, p01, ..., p33
            var cs = new int[4]; // c00, c30, c03, c33
            while (reader.HasData)
            {
                long f = reader.ReadFlag();
                if (!(0 <= f && f <= 3))
                {
                    throw new FormatError("Unknown type6 flag");
                }
                int pi = coords.Count;
                for (int i = 0, ii = f != 0 ? 8 : 12; i < ii; i++)
                {
                    coords.Add(reader.ReadCoordinate());
                }
                int ci = colors.Count;
                for (int i = 0, ii = f != 0 ? 2 : 4; i < ii; i++)
                {
                    colors.Add(reader.ReadComponents());
                }
                int tmp1, tmp2, tmp3, tmp4;
                switch ((int)f)
                {
                    case 0:
                        ps[12] = pi + 3; ps[13] = pi + 4; ps[14] = pi + 5; ps[15] = pi + 6;
                        ps[8] = pi + 2; /* values for 5, 6, 9, 10 are    */ ps[11] = pi + 7;
                        ps[4] = pi + 1; /* calculated below              */ ps[7] = pi + 8;
                        ps[0] = pi; ps[1] = pi + 11; ps[2] = pi + 10; ps[3] = pi + 9;
                        cs[2] = ci + 1; cs[3] = ci + 2;
                        cs[0] = ci; cs[1] = ci + 3;
                        break;
                    case 1:
                        tmp1 = ps[12]; tmp2 = ps[13]; tmp3 = ps[14]; tmp4 = ps[15];
                        ps[12] = tmp4; ps[13] = pi + 0; ps[14] = pi + 1; ps[15] = pi + 2;
                        ps[8] = tmp3; /* values for 5, 6, 9, 10 are    */ ps[11] = pi + 3;
                        ps[4] = tmp2; /* calculated below              */ ps[7] = pi + 4;
                        ps[0] = tmp1; ps[1] = pi + 7; ps[2] = pi + 6; ps[3] = pi + 5;
                        tmp1 = cs[2]; tmp2 = cs[3];
                        cs[2] = tmp2; cs[3] = ci;
                        cs[0] = tmp1; cs[1] = ci + 1;
                        break;
                    case 2:
                        tmp1 = ps[15];
                        tmp2 = ps[11];
                        ps[12] = ps[3]; ps[13] = pi + 0; ps[14] = pi + 1; ps[15] = pi + 2;
                        ps[8] = ps[7]; /* values for 5, 6, 9, 10 are    */ ps[11] = pi + 3;
                        ps[4] = tmp2; /* calculated below              */ ps[7] = pi + 4;
                        ps[0] = tmp1; ps[1] = pi + 7; ps[2] = pi + 6; ps[3] = pi + 5;
                        tmp1 = cs[3];
                        cs[2] = cs[1]; cs[3] = ci;
                        cs[0] = tmp1; cs[1] = ci + 1;
                        break;
                    case 3:
                        ps[12] = ps[0]; ps[13] = pi + 0; ps[14] = pi + 1; ps[15] = pi + 2;
                        ps[8] = ps[1]; /* values for 5, 6, 9, 10 are    */ ps[11] = pi + 3;
                        ps[4] = ps[2]; /* calculated below              */ ps[7] = pi + 4;
                        ps[0] = ps[3]; ps[1] = pi + 7; ps[2] = pi + 6; ps[3] = pi + 5;
                        cs[2] = cs[0]; cs[3] = ci;
                        cs[0] = cs[1]; cs[1] = ci + 1;
                        break;
                }
                // set p11, p12, p21, p22
                ps[5] = AddInteriorPoint(ps[0], ps[15], ps[4], ps[1], ps[12], ps[3], ps[13], ps[7]);
                ps[6] = AddInteriorPoint(ps[3], ps[12], ps[2], ps[7], ps[0], ps[15], ps[4], ps[14]);
                ps[9] = AddInteriorPoint(ps[12], ps[3], ps[8], ps[13], ps[0], ps[15], ps[11], ps[1]);
                ps[10] = AddInteriorPoint(ps[15], ps[0], ps[11], ps[14], ps[12], ps[3], ps[2], ps[8]);
                Figures.Add(new MeshFigure
                {
                    Type = MeshFigureType.Patch,
                    Coords = (int[])ps.Clone(), // making copies of ps and cs
                    Colors = (int[])cs.Clone()
                });
            }
        }

        private void DecodeType7Shading(MeshStreamReader reader)
        {
            List<double[]> coords = _coords;
            List<byte[]> colors = _colors;
            var ps = new int[16]; // p00, p10, ..., p30, p01, ..., p33
            var cs = new int[4]; // c00, c30, c03, c33
            while (reader.HasData)
            {
                long f = reader.ReadFlag();
                if (!(0 <= f && f <= 3))
                {
                    throw new FormatError("Unknown type7 flag");
                }
                int pi = coords.Count;
                for (int i = 0, ii = f != 0 ? 12 : 16; i < ii; i++)
                {
                    coords.Add(reader.ReadCoordinate());
                }
                int ci = colors.Count;
                for (int i = 0, ii = f != 0 ? 2 : 4; i < ii; i++)
                {
                    colors.Add(reader.ReadComponents());
                }
                int tmp1, tmp2, tmp3, tmp4;
                switch ((int)f)
                {
                    case 0:
                        ps[12] = pi + 3; ps[13] = pi + 4; ps[14] = pi + 5; ps[15] = pi + 6;
                        ps[8] = pi + 2; ps[9] = pi + 13; ps[10] = pi + 14; ps[11] = pi + 7;
                        ps[4] = pi + 1; ps[5] = pi + 12; ps[6] = pi + 15; ps[7] = pi + 8;
                        ps[0] = pi; ps[1] = pi + 11; ps[2] = pi + 10; ps[3] = pi + 9;
                        cs[2] = ci + 1; cs[3] = ci + 2;
                        cs[0] = ci; cs[1] = ci + 3;
                        break;
                    case 1:
                        tmp1 = ps[12]; tmp2 = ps[13]; tmp3 = ps[14]; tmp4 = ps[15];
                        ps[12] = tmp4; ps[13] = pi + 0; ps[14] = pi + 1; ps[15] = pi + 2;
                        ps[8] = tmp3; ps[9] = pi + 9; ps[10] = pi + 10; ps[11] = pi + 3;
                        ps[4] = tmp2; ps[5] = pi + 8; ps[6] = pi + 11; ps[7] = pi + 4;
                        ps[0] = tmp1; ps[1] = pi + 7; ps[2] = pi + 6; ps[3] = pi + 5;
                        tmp1 = cs[2]; tmp2 = cs[3];
                        cs[2] = tmp2; cs[3] = ci;
                        cs[0] = tmp1; cs[1] = ci + 1;
                        break;
                    case 2:
                        tmp1 = ps[15];
                        tmp2 = ps[11];
                        ps[12] = ps[3]; ps[13] = pi + 0; ps[14] = pi + 1; ps[15] = pi + 2;
                        ps[8] = ps[7]; ps[9] = pi + 9; ps[10] = pi + 10; ps[11] = pi + 3;
                        ps[4] = tmp2; ps[5] = pi + 8; ps[6] = pi + 11; ps[7] = pi + 4;
                        ps[0] = tmp1; ps[1] = pi + 7; ps[2] = pi + 6; ps[3] = pi + 5;
                        tmp1 = cs[3];
                        cs[2] = cs[1]; cs[3] = ci;
                        cs[0] = tmp1; cs[1] = ci + 1;
                        break;
                    case 3:
                        ps[12] = ps[0]; ps[13] = pi + 0; ps[14] = pi + 1; ps[15] = pi + 2;
                        ps[8] = ps[1]; ps[9] = pi + 9; ps[10] = pi + 10; ps[11] = pi + 3;
                        ps[4] = ps[2]; ps[5] = pi + 8; ps[6] = pi + 11; ps[7] = pi + 4;
                        ps[0] = ps[3]; ps[1] = pi + 7; ps[2] = pi + 6; ps[3] = pi + 5;
                        cs[2] = cs[0]; cs[3] = ci;
                        cs[0] = cs[1]; cs[1] = ci + 1;
                        break;
                }
                Figures.Add(new MeshFigure
                {
                    Type = MeshFigureType.Patch,
                    Coords = (int[])ps.Clone(), // making copies of ps and cs
                    Colors = (int[])cs.Clone()
                });
            }
        }

        // Bernstein basis values of a cubic, at count + 1 evenly spaced parameters.
        private static float[][] GetB(int count)
        {
            lock (BCacheLock)
            {
                if (_bCache == null) _bCache = new Dictionary<int, float[][]>();
                float[][] b;
                if (!_bCache.TryGetValue(count, out b))
                {
                    b = new float[count + 1][];
                    for (int i = 0; i <= count; i++)
                    {
                        double t = (double)i / count, t_ = 1 - t;
                        b[i] = new[]
                        {
                            (float)Math.Pow(t_, 3),
                            (float)(3 * t * Math.Pow(t_, 2)),
                            (float)(3 * Math.Pow(t, 2) * t_),
                            (float)Math.Pow(t, 3)
                        };
                    }
                    _bCache[count] = b;
                }
                return b;
            }
        }

        internal static void ClearBernsteinCache()
        {
            lock (BCacheLock)
            {
                if (_bCache != null) _bCache.Clear();
            }
        }

        private void BuildFigureFromPatch(int index)
        {
            MeshFigure figure = Figures[index];
            if (figure.Type != MeshFigureType.Patch)
            {
                throw new InvalidOperationException("Unexpected patch mesh figure");
            }

            List<double[]> coords = _coords;
            List<byte[]> colors = _colors;
            int[] pi = figure.Coords;
            int[] ci = figure.Colors;

            double figureMinX = JsMath.Min(JsMath.Min(JsMath.Min(coords[pi[0]][0], coords[pi[3]][0]), coords[pi[12]][0]), coords[pi[15]][0]);
            double figureMinY = JsMath.Min(JsMath.Min(JsMath.Min(coords[pi[0]][1], coords[pi[3]][1]), coords[pi[12]][1]), coords[pi[15]][1]);
            double figureMaxX = JsMath.Max(JsMath.Max(JsMath.Max(coords[pi[0]][0], coords[pi[3]][0]), coords[pi[12]][0]), coords[pi[15]][0]);
            double figureMaxY = JsMath.Max(JsMath.Max(JsMath.Max(coords[pi[0]][1], coords[pi[3]][1]), coords[pi[12]][1]), coords[pi[15]][1]);
            // Deviation from pdf.js: also split by absolute size (about 2 shading-space coordinate units per chunk; this is not
            // device or user space, so it depends on how the producer scales the coordinates), so a small patch
            // of a large shading keeps a curved outline instead of 3 straight segments per side.
            double splitXd = Math.Max(Math.Ceiling((figureMaxX - figureMinX) * TriangleDensity / (Bounds[2] - Bounds[0])),
                Math.Ceiling((figureMaxX - figureMinX) / PatchChunkSize));
            splitXd = JsMath.Clamp(splitXd, MinSplitPatchChunksAmount, MaxSplitPatchChunksAmount);
            double splitYd = Math.Max(Math.Ceiling((figureMaxY - figureMinY) * TriangleDensity / (Bounds[3] - Bounds[1])),
                Math.Ceiling((figureMaxY - figureMinY) / PatchChunkSize));
            splitYd = JsMath.Clamp(splitYd, MinSplitPatchChunksAmount, MaxSplitPatchChunksAmount);
            if (double.IsNaN(splitXd) || double.IsNaN(splitYd))
            {
                // Degenerate bounds: pdf.js ends up with zero-length typed arrays.
                Figures[index] = new MeshFigure
                {
                    Type = MeshFigureType.Lattice,
                    Coords = new int[0],
                    Colors = new int[0],
                    VerticesPerRow = 0
                };
                return;
            }
            int splitXBy = (int)splitXd, splitYBy = (int)splitYd;

            int verticesPerRow = splitXBy + 1;
            var figureCoords = new int[(splitYBy + 1) * verticesPerRow];
            var figureColors = new int[(splitYBy + 1) * verticesPerRow];
            int k = 0;
            var cl = new byte[3];
            var cr = new byte[3];
            byte[] c0 = colors[ci[0]], c1 = colors[ci[1]], c2 = colors[ci[2]], c3 = colors[ci[3]];
            float[][] bRow = GetB(splitYBy), bCol = GetB(splitXBy);
            for (int row = 0; row <= splitYBy; row++)
            {
                cl[0] = (byte)((c0[0] * (splitYBy - row) + c2[0] * row) / splitYBy);
                cl[1] = (byte)((c0[1] * (splitYBy - row) + c2[1] * row) / splitYBy);
                cl[2] = (byte)((c0[2] * (splitYBy - row) + c2[2] * row) / splitYBy);

                cr[0] = (byte)((c1[0] * (splitYBy - row) + c3[0] * row) / splitYBy);
                cr[1] = (byte)((c1[1] * (splitYBy - row) + c3[1] * row) / splitYBy);
                cr[2] = (byte)((c1[2] * (splitYBy - row) + c3[2] * row) / splitYBy);

                for (int col = 0; col <= splitXBy; col++, k++)
                {
                    if ((row == 0 || row == splitYBy) && (col == 0 || col == splitXBy))
                    {
                        continue;
                    }
                    double x = 0, y = 0;
                    int q = 0;
                    for (int i = 0; i <= 3; i++)
                    {
                        for (int j = 0; j <= 3; j++, q++)
                        {
                            double m = (double)bRow[row][i] * bCol[col][j];
                            x += coords[pi[q]][0] * m;
                            y += coords[pi[q]][1] * m;
                        }
                    }
                    figureCoords[k] = coords.Count;
                    coords.Add(new[] { x, y });
                    figureColors[k] = colors.Count;
                    var newColor = new byte[3];
                    newColor[0] = (byte)((cl[0] * (splitXBy - col) + cr[0] * col) / splitXBy);
                    newColor[1] = (byte)((cl[1] * (splitXBy - col) + cr[1] * col) / splitXBy);
                    newColor[2] = (byte)((cl[2] * (splitXBy - col) + cr[2] * col) / splitXBy);
                    colors.Add(newColor);
                }
            }
            figureCoords[0] = pi[0];
            figureColors[0] = ci[0];
            figureCoords[splitXBy] = pi[3];
            figureColors[splitXBy] = ci[1];
            figureCoords[verticesPerRow * splitYBy] = pi[12];
            figureColors[verticesPerRow * splitYBy] = ci[2];
            figureCoords[verticesPerRow * splitYBy + splitXBy] = pi[15];
            figureColors[verticesPerRow * splitYBy + splitXBy] = ci[3];

            Figures[index] = new MeshFigure
            {
                Type = MeshFigureType.Lattice,
                Coords = figureCoords,
                Colors = figureColors,
                VerticesPerRow = verticesPerRow
            };
        }

        private void UpdateBounds()
        {
            double[] bounds = ShadingUtil.NewBboxInit();
            for (int i = 0, ii = _coords.Count; i < ii; i++)
            {
                ShadingUtil.PointBoundingBox(_coords[i][0], _coords[i][1], bounds);
            }
            Bounds = bounds;
        }

        private void PackData()
        {
            List<double[]> coords = _coords;
            var coordsPacked = new float[coords.Count * 2];
            for (int i = 0, ii = coords.Count; i < ii; i++)
            {
                coordsPacked[i * 2] = (float)coords[i][0];
                coordsPacked[i * 2 + 1] = (float)coords[i][1];
            }
            Coords = coordsPacked;

            // Stride 4 (RGB + 1 padding byte) so each color fits in one u32.
            List<byte[]> colors = _colors;
            var colorsPacked = new byte[colors.Count * 4];
            for (int i = 0, ii = colors.Count; i < ii; i++)
            {
                Array.Copy(colors[i], 0, colorsPacked, i * 4, 3); // alpha is skipped, stays 0.
            }
            Colors = colorsPacked;
            _coords = null;
            _colors = null;
        }

        /// <summary>
        /// Expands the figures (triangles, lattices) to a plain list of triangle vertices (pdf.js
        /// <c>buildMeshVertexData</c>). Only <c>PosData</c>, <c>ColData</c> and <c>VertexCount</c> are set.
        /// </summary>
        internal static MeshShadingIR BuildMeshVertexData(float[] coords, byte[] colors, List<MeshFigure> figures)
        {
            // Count the total expanded vertex count first for a single allocation.
            int vertexCount = 0;
            foreach (MeshFigure figure in figures)
            {
                if (figure.Type == MeshFigureType.Triangles)
                {
                    vertexCount += figure.Coords.Length;
                }
                else if (figure.Type == MeshFigureType.Lattice && figure.VerticesPerRow > 0)
                {
                    int vpr = figure.VerticesPerRow;
                    // A lattice with fewer than two rows has no triangles (a negative count would throw in the allocation below).
                    vertexCount += Math.Max(0, figure.Coords.Length / vpr - 1) * (vpr - 1) * 6;
                }
            }

            // posData: 2 x float32 per vertex (raw PDF content-space x, y).
            // colData: 4 x uint8 per vertex (r, g, b, unused).
            var posData = new float[vertexCount * 2];
            var colData = new byte[vertexCount * 4];
            int pOff = 0, cOff = 0;

            foreach (MeshFigure figure in figures)
            {
                int[] ps = figure.Coords;
                int[] cs = figure.Colors;
                if (figure.Type == MeshFigureType.Triangles)
                {
                    for (int i = 0, ii = ps.Length; i < ii; i++)
                    {
                        AddVertex(coords, colors, posData, colData, ref pOff, ref cOff, ps[i], cs[i]);
                    }
                }
                else if (figure.Type == MeshFigureType.Lattice && figure.VerticesPerRow > 0)
                {
                    int vpr = figure.VerticesPerRow;
                    int rows = ps.Length / vpr - 1;
                    int cols = vpr - 1;
                    for (int i = 0; i < rows; i++)
                    {
                        int q = i * vpr;
                        for (int j = 0; j < cols; j++, q++)
                        {
                            AddVertex(coords, colors, posData, colData, ref pOff, ref cOff, ps[q], cs[q]);
                            AddVertex(coords, colors, posData, colData, ref pOff, ref cOff, ps[q + 1], cs[q + 1]);
                            AddVertex(coords, colors, posData, colData, ref pOff, ref cOff, ps[q + vpr], cs[q + vpr]);
                            AddVertex(coords, colors, posData, colData, ref pOff, ref cOff, ps[q + vpr + 1], cs[q + vpr + 1]);
                            AddVertex(coords, colors, posData, colData, ref pOff, ref cOff, ps[q + 1], cs[q + 1]);
                            AddVertex(coords, colors, posData, colData, ref pOff, ref cOff, ps[q + vpr], cs[q + vpr]);
                        }
                    }
                }
            }

            return new MeshShadingIR { PosData = posData, ColData = colData, VertexCount = vertexCount };
        }

        private static void AddVertex(float[] coords, byte[] colors, float[] posData, byte[] colData, ref int pOff, ref int cOff,
            int pi, int ci)
        {
            posData[pOff++] = coords[pi * 2];
            posData[pOff++] = coords[pi * 2 + 1];
            colData[cOff++] = colors[ci * 4];
            colData[cOff++] = colors[ci * 4 + 1];
            colData[cOff++] = colors[ci * 4 + 2];
            cOff++; // alpha padding
        }

        public override ShadingIR GetIR()
        {
            MeshShadingIR ir = BuildMeshVertexData(Coords, Colors, Figures);
            ir.ShadingType = _shadingType;
            ir.Bounds = Bounds;
            ir.Bbox = Bbox;
            ir.Background = Background;
            return ir;
        }
    }
}
