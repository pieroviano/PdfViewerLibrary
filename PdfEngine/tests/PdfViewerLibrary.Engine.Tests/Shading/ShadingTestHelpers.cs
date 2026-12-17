using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Functions;
using PdfViewerLibrary.Engine.Shading;
using PdfViewerLibrary.Engine.Tests.Document;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;

namespace PdfViewerLibrary.Engine.Tests.Shading
{
    /// <summary>Writes values MSB first, like the bit streams of mesh shadings.</summary>
    internal sealed class BitWriter
    {
        private readonly List<byte> _bytes = new List<byte>();
        private int _cur;
        private int _nbits;

        public BitWriter Bits(long value, int n)
        {
            for (int i = n - 1; i >= 0; i--)
            {
                _cur = (_cur << 1) | (int)((value >> i) & 1);
                if (++_nbits == 8)
                {
                    _bytes.Add((byte)_cur);
                    _cur = 0;
                    _nbits = 0;
                }
            }
            return this;
        }

        public BitWriter Align()
        {
            while (_nbits != 0) Bits(0, 1);
            return this;
        }

        public byte[] ToArray()
        {
            Align();
            return _bytes.ToArray();
        }
    }

    internal static class ShadingTestHelpers
    {
        public static readonly double[] Identity = { 1, 0, 0, 1, 0, 0 };

        public static BaseShading Parse(object shading, FakeXRef xref, Dict resources = null)
        {
            return Pattern.ParseShading(shading, xref, resources, new PdfFunctionFactory(xref), new GlobalColorSpaceCache(),
                new LocalColorSpaceCache());
        }

        /// <summary>A type 4 (PostScript calculator) function stream.</summary>
        public static BaseStream PostScriptFunction(FakeXRef x, string code, double[] domain, double[] range)
        {
            Dict d = x.D("FunctionType", 4, "Domain", DoubleList(domain), "Range", DoubleList(range));
            return new StringStream(code, d);
        }

        /// <summary>A type 2 (exponential interpolation) function dictionary.</summary>
        public static Dict ExponentialFunction(FakeXRef x, double[] c0, double[] c1, double n = 1)
        {
            return x.D("FunctionType", 2, "Domain", DoubleList(new[] { 0.0, 1.0 }), "C0", DoubleList(c0), "C1", DoubleList(c1),
                "N", PdfNumber.Normalize(n));
        }

        public static List<object> DoubleList(params double[] v)
        {
            var l = new List<object>();
            foreach (double d in v) l.Add(PdfNumber.Normalize(d));
            return l;
        }

        /// <summary>A mesh stream (an uncompressed content stream with the shading dictionary).</summary>
        public static BaseStream MeshStream(Dict dict, byte[] data)
        {
            return new PdfViewerLibrary.Engine.Core.Stream(data, 0, data.Length, dict);
        }

        public static string Hex(byte[] b)
        {
            var sb = new StringBuilder();
            foreach (byte x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }

        /// <summary>SHA-256 (first 16 hex digits) over the entries of an IR.</summary>
        public static string Checksum(ShadingIR ir)
        {
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(ir.Kind);
            var ra = ir as RadialAxialShadingIR;
            var mesh = ir as MeshShadingIR;
            if (ra != null)
            {
                w.Write(ra.Type);
                WriteDoubles(w, ra.Bbox);
                foreach (ColorStop s in ra.ColorStops)
                {
                    w.Write(s.Offset);
                    w.Write(s.Color);
                }
                WriteDoubles(w, ra.P0);
                WriteDoubles(w, ra.P1);
                w.Write(ra.R0.HasValue ? ra.R0.Value : double.NaN);
                w.Write(ra.R1.HasValue ? ra.R1.Value : double.NaN);
            }
            else if (mesh != null)
            {
                w.Write(mesh.ShadingType);
                w.Write(mesh.VertexCount);
                foreach (float f in mesh.PosData) w.Write(f);
                w.Write(mesh.ColData);
                WriteDoubles(w, mesh.Bounds);
                WriteDoubles(w, mesh.Bbox);
                if (mesh.Background != null) w.Write(mesh.Background);
            }
            w.Flush();
            using (SHA256 sha = SHA256.Create())
            {
                return Hex(sha.ComputeHash(ms.ToArray())).Substring(0, 16);
            }
        }

        private static void WriteDoubles(BinaryWriter w, double[] a)
        {
            if (a == null)
            {
                w.Write(-1);
                return;
            }
            w.Write(a.Length);
            foreach (double d in a) w.Write(d);
        }

        public static string Inv(double d)
        {
            return d.ToString("R", CultureInfo.InvariantCulture);
        }

        public static void AssertFloats(float[] expected, float[] actual, float tolerance = 0)
        {
            Assert.Equal(expected.Length, actual.Length);
            for (int i = 0; i < expected.Length; i++)
            {
                Assert.True(Math.Abs(expected[i] - actual[i]) <= tolerance,
                    "index " + i + ": expected " + expected[i] + " but was " + actual[i]);
            }
        }
    }
}
