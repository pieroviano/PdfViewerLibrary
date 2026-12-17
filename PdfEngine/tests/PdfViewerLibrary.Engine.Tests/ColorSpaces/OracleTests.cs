using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Functions;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.ColorSpaces
{
    /// <summary>
    /// Compares the port with values produced by the original pdf.js code (see pdfjs-oracle-gen.mjs, which ran
    /// the pinned pdf.js colorspace.js and the PostScript interpreter under node).
    /// </summary>
    public class OracleTests
    {
        private static readonly JObject Data = JObject.Parse(OracleData.Json);

        private static double[] Doubles(JToken t)
        {
            var list = new List<double>();
            foreach (JToken x in t) list.Add(x.Type == JTokenType.String ? double.NaN : (double)x);
            return list.ToArray();
        }

        private static byte[] Bytes(JToken t)
        {
            var list = new List<byte>();
            foreach (JToken x in t) list.Add((byte)(int)x);
            return list.ToArray();
        }

        private static void CheckItems(ColorSpace cs, string key)
        {
            JArray items = (JArray)Data[key];
            Assert.NotEmpty(items);
            foreach (JToken item in items)
            {
                double[] src = Doubles(item[0]);
                byte[] expected = Bytes(item[1]);
                Assert.True(expected.Length == 3);
                Assert.Equal(expected, cs.GetRgb(src, 0));
            }
        }

        private static void CheckBuffer(ColorSpace cs, string key)
        {
            JToken entry = Data[key];
            byte[] src = Bytes(entry["src"]);
            byte[] expected = Bytes(entry["dest"]);
            int count = expected.Length / 4;
            var dest = new byte[expected.Length];
            cs.GetRgbBuffer(src, 0, count, dest, 0, 8, 1);
            Assert.Equal(expected, dest);
        }

        private static readonly double[] WhiteD65 = { 0.9505, 1, 1.089 };

        private static CalRGBCS CalRgbA()
        {
            return new CalRGBCS(WhiteD65, null, new double[] { 1.8, 1.8, 1.8 },
                new double[] { 0.4497, 0.2446, 0.0252, 0.3163, 0.672, 0.1412, 0.1845, 0.0833, 0.9227 });
        }

        private static CalRGBCS CalRgbB()
        {
            return new CalRGBCS(new double[] { 0.9642, 1, 0.8249 }, new double[] { 0.02, 0.02, 0.02 },
                new double[] { 2.2, 2.2, 2.2 },
                new double[] { 0.4361, 0.2225, 0.0139, 0.3851, 0.7169, 0.0971, 0.1431, 0.0606, 0.7141 });
        }

        [Fact]
        public void DeviceCmykMatchesPdfJs()
        {
            CheckItems(new DeviceCmykCS(), "cmyk");
            CheckBuffer(new DeviceCmykCS(), "bufCmyk");
        }

        [Fact]
        public void CalGrayMatchesPdfJs()
        {
            var cs = new CalGrayCS(WhiteD65, null, 2.2);
            CheckItems(cs, "calgray");
            CheckBuffer(cs, "bufCalGray");
        }

        [Fact]
        public void CalRgbMatchesPdfJs()
        {
            CheckItems(CalRgbA(), "calrgbA");
            CheckBuffer(CalRgbA(), "bufCalRGB");
        }

        [Fact]
        public void CalRgbWithBlackPointAndD50WhitePointMatchesPdfJs()
        {
            CheckItems(CalRgbB(), "calrgbB");
        }

        [Fact]
        public void LabMatchesPdfJs()
        {
            var d65 = new LabCS(WhiteD65, null, new double[] { -100, 100, -100, 100 });
            CheckItems(d65, "labD65");
            CheckBuffer(d65, "bufLab");
            CheckItems(new LabCS(new double[] { 0.9642, 1, 0.8249 }, null, new double[] { -128, 127, -128, 127 }), "labD50");
        }

        public static IEnumerable<object[]> PostScriptCases()
        {
            int i = 0;
            foreach (JToken p in (JArray)Data["ps"]) yield return new object[] { i++, (string)p["src"] };
        }

        [Theory]
        [MemberData(nameof(PostScriptCases))]
        public void PostScriptInterpreterMatchesPdfJs(int index, string description)
        {
            JToken p = Data["ps"][index];
            Assert.Equal(description, (string)p["src"]);
            double[] domain = Doubles(p["domain"]);
            double[] range = Doubles(p["range"]);
            double[] args = Doubles(p["args"]);
            double[] expected = Doubles(p["result"]);

            var dest = new double[range.Length >> 1];
            PostScriptEvaluator.Build(description, domain, range)(args, 0, dest, 0);

            Assert.Equal(expected.Length, dest.Length);
            for (int i = 0; i < expected.Length; i++)
            {
                if (double.IsNaN(expected[i]))
                {
                    Assert.True(double.IsNaN(dest[i]), description + ": expected NaN at " + i);
                }
                else
                {
                    double tol = 1e-12 * Math.Max(1, Math.Abs(expected[i]));
                    Assert.True(Math.Abs(expected[i] - dest[i]) <= tol,
                        description + ": expected " + expected[i] + " but was " + dest[i] + " at " + i);
                }
            }
        }
    }
}
