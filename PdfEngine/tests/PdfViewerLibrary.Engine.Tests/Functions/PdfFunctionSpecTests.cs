using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Functions;
using PdfViewerLibrary.Engine.Tests.Document;
using Xunit;
using static PdfViewerLibrary.Engine.Tests.Document.FakeXRef;

namespace PdfViewerLibrary.Engine.Tests.Functions
{
    /// <summary>Port of pdf.js test/unit/function_spec.js, plus further function cases.</summary>
    public class PdfFunctionSpecTests
    {
        private readonly PdfFunctionFactory _factory = new PdfFunctionFactory(new FakeXRef());

        private static double[] Evaluate(PdfFunction fn, params double[] src)
        {
            var dest = new double[fn.NumOutputs];
            fn.Invoke(src, 0, dest, 0);
            return dest;
        }

        private static List<object> Nums(params double[] v)
        {
            var l = new List<object>();
            foreach (double d in v) l.Add(PdfNumber.Normalize(d));
            return l;
        }

        private static Stream CreateSampledStream(double[] domain, double[] range, double[] size, byte[] samples,
            int bitsPerSample = 8)
        {
            var dict = new Dict();
            dict.Set("FunctionType", 0);
            dict.Set("Domain", Nums(domain));
            dict.Set("Range", Nums(range));
            dict.Set("Size", Nums(size));
            dict.Set("BitsPerSample", bitsPerSample);
            return new Stream(samples, 0, samples.Length, dict);
        }

        private PdfFunction CreateSampledFunction(double[] domain, double[] range, double[] size, byte[] samples,
            int bitsPerSample = 8)
        {
            return _factory.Create(CreateSampledStream(domain, range, size, samples, bitsPerSample));
        }

        private static Dict CreateExponentialFunction(double[] c0, double[] c1, object n = null)
        {
            var dict = new Dict();
            dict.Set("FunctionType", 2);
            dict.Set("Domain", Nums(0, 1));
            dict.Set("C0", Nums(c0));
            dict.Set("C1", Nums(c1));
            dict.Set("N", n ?? 1);
            return dict;
        }

        private PdfFunction CreateStitchedFunction(params object[] fns)
        {
            var dict = new Dict();
            dict.Set("FunctionType", 3);
            dict.Set("Domain", Nums(0, 1));
            dict.Set("Functions", new List<object>(fns));
            dict.Set("Bounds", Nums(0.5));
            dict.Set("Encode", Nums(0, 1, 0, 1));
            return _factory.Create(dict);
        }

        private static double[] Repeat(double[] pair, int n)
        {
            var r = new double[pair.Length * n];
            for (int i = 0; i < n; i++) Array.Copy(pair, 0, r, i * pair.Length, pair.Length);
            return r;
        }

        // Samples are 255 where the first two inputs are both 1, and 0 elsewhere.
        private PdfFunction CreateAndFunction(int numInputs)
        {
            int count = 1 << numInputs;
            var samples = new byte[count];
            for (int i = 3; i < count; i += 4) samples[i] = 255;
            var size = new double[numInputs];
            for (int i = 0; i < numInputs; i++) size[i] = 2;
            return CreateSampledFunction(Repeat(new double[] { 0, 1 }, numInputs), new double[] { 0, 1 }, size, samples);
        }

        [Fact]
        public void EvaluatesConcurrentRequestsForTheSameCalculatorStream()
        {
            var dict = new Dict();
            dict.Set("FunctionType", FunctionType.PostScriptCalculator);
            dict.Set("Domain", Nums(0, 1));
            dict.Set("Range", Nums(0, 1));
            var stream = new StringStream("{ dup mul }", dict);
            PdfFunction first = _factory.Create(stream);
            PdfFunction second = _factory.Create(stream);
            Assert.Equal(new[] { 0.25 }, Evaluate(first, 0.5));
            Assert.Equal(new[] { 0.0625 }, Evaluate(second, 0.25));
            Assert.Equal(0, stream.Pos);
        }

        // Sampled function.

        [Fact]
        public void Sampled_InterpolatesMultilinearly()
        {
            PdfFunction fn = CreateAndFunction(2);
            Assert.Equal(2, fn.NumInputs);
            Assert.Equal(1, fn.NumOutputs);
            Assert.Equal(new[] { 0.125 }, Evaluate(fn, 0.5, 0.25));
            Assert.Equal(new[] { 0.5 }, Evaluate(fn, 1, 0.5));
            Assert.Equal(new[] { 1.0 }, Evaluate(fn, 1, 1));
        }

        [Fact]
        public void Sampled_UsesSimplexInterpolationForManyInputs()
        {
            PdfFunction fn = CreateAndFunction(9);
            Assert.Equal(9, fn.NumInputs);
            Assert.Equal(new[] { 0.25 }, Evaluate(fn, 0.5, 0.25, 0, 0, 0, 0, 0, 0, 0));
            Assert.Equal(new[] { 0.5 }, Evaluate(fn, 1, 0.5, 0, 0, 0, 0, 0, 0, 0));
            Assert.Equal(new[] { 1.0 }, Evaluate(fn, 1, 1, 0, 1, 0, 1, 0, 1, 0));
        }

        [Fact]
        public void Sampled_HandlesInputsWithASingleSample()
        {
            PdfFunction fn = CreateSampledFunction(new double[] { 0, 1, 0, 1, 0, 1 }, new double[] { 0, 1 },
                new double[] { 2, 1, 2 }, new byte[] { 0, 51, 102, 255 });
            Assert.Equal(new[] { 0.1 }, Evaluate(fn, 0.5, 0.3, 0));
            Assert.Equal(new[] { 1.0 }, Evaluate(fn, 1, 0.3, 1));
        }

        [Fact]
        public void Sampled_EvaluatesFunctionsWithManySingleSampleInputs()
        {
            const int numInputs = 18;
            var size = new double[numInputs];
            for (int i = 0; i < numInputs; i++) size[i] = 1;
            PdfFunction fn = CreateSampledFunction(Repeat(new double[] { 0, 1 }, numInputs), new double[] { 0, 1 }, size,
                new byte[] { 51 });
            var inputs = new double[numInputs];
            for (int i = 0; i < numInputs; i++) inputs[i] = 0.5;
            Assert.Equal(new[] { 0.2 }, Evaluate(fn, inputs));
        }

        [Fact]
        public void Sampled_InterpretsThirtyTwoBitSamplesAsUnsigned()
        {
            PdfFunction fn = CreateSampledFunction(new double[] { 0, 1 }, new double[] { 0, 1 }, new double[] { 2 },
                new byte[] { 0x80, 0x00, 0x00, 0x00, 0xff, 0xff, 0xff, 0xff }, 32);
            double sampleMul = 1 / (Math.Pow(2, 32) - 1);
            Assert.Equal(new[] { 0x80000000 * sampleMul }, Evaluate(fn, 0));
            Assert.Equal(new[] { 1.0 }, Evaluate(fn, 1));
        }

        [Fact]
        public void Sampled_DecodesTwelveAndSixteenBitSamplesAndAppliesDecode()
        {
            // Two 12-bit samples 0x000 and 0xfff packed as 00 0f ff, then decode [10 20].
            Stream stream = CreateSampledStream(new double[] { 0, 1 }, new double[] { 0, 100 }, new double[] { 2 },
                new byte[] { 0x00, 0x0f, 0xff }, 12);
            stream.Dict.Set("Decode", Nums(10, 20));
            PdfFunction fn = _factory.Create(stream);
            Assert.Equal(new[] { 10.0 }, Evaluate(fn, 0));
            Assert.Equal(new[] { 20.0 }, Evaluate(fn, 1));
            Assert.Equal(new[] { 15.0 }, Evaluate(fn, 0.5));

            PdfFunction fn16 = CreateSampledFunction(new double[] { 0, 1 }, new double[] { 0, 1 }, new double[] { 2 },
                new byte[] { 0x00, 0x00, 0x80, 0x00 }, 16);
            Assert.Equal(0x8000 / 65535.0, Evaluate(fn16, 1)[0], 12);
        }

        [Fact]
        public void Sampled_ClampsInputsToDomainAndOutputsToRange()
        {
            PdfFunction fn = CreateSampledFunction(new double[] { 0, 1 }, new double[] { 0.25, 0.75 }, new double[] { 2 },
                new byte[] { 0, 255 });
            Assert.Equal(new[] { 0.25 }, Evaluate(fn, -5));
            Assert.Equal(new[] { 0.75 }, Evaluate(fn, 5));
            Assert.Equal(new[] { 0.5 }, Evaluate(fn, 0.5));
        }

        [Fact]
        public void Sampled_UsesEncodeAndTreatsMissingDataAsZero()
        {
            Stream stream = CreateSampledStream(new double[] { 0, 1 }, new double[] { 0, 1 }, new double[] { 3 },
                new byte[] { 0, 255 }, 8);
            stream.Dict.Set("Encode", Nums(2, 0));
            PdfFunction fn = _factory.Create(stream);
            // Samples are 0, 255 and (missing) 0: x=0 encodes to 2 (the missing sample), x=1 encodes to 0.
            Assert.Equal(new[] { 0.0 }, Evaluate(fn, 0));
            Assert.Equal(new[] { 0.0 }, Evaluate(fn, 1));
            // x=0.5 encodes to 1, the 255 sample.
            Assert.Equal(new[] { 1.0 }, Evaluate(fn, 0.5));
        }

        [Fact]
        public void Sampled_RejectsMissingDomainOrRange()
        {
            var dict = new Dict();
            dict.Set("FunctionType", 0);
            dict.Set("Range", Nums(0, 1));
            var ex = Assert.Throws<FormatError>(() => _factory.Create(new Stream(new byte[2], 0, 2, dict)));
            Assert.Equal("No domain or range", ex.Message);
        }

        // Exponential interpolation.

        [Fact]
        public void Exponential_InterpolatesAndRaisesToN()
        {
            PdfFunction fn = _factory.Create(CreateExponentialFunction(new double[] { 0, 1 }, new double[] { 1, 0 }, 2));
            Assert.Equal(1, fn.NumInputs);
            Assert.Equal(2, fn.NumOutputs);
            Assert.Equal(new[] { 0.25, 0.75 }, Evaluate(fn, 0.5));
            Assert.Equal(new[] { 0.0, 1.0 }, Evaluate(fn, 0));
        }

        [Fact]
        public void Exponential_DefaultsC0AndC1()
        {
            var dict = new Dict();
            dict.Set("FunctionType", 2);
            dict.Set("N", 1);
            PdfFunction fn = _factory.Create(dict);
            Assert.Equal(1, fn.NumOutputs);
            Assert.Equal(new[] { 0.3 }, Evaluate(fn, 0.3));
        }

        // Array of functions.

        [Fact]
        public void ArrayOfFunctions_CombinesOneOutputFunctions()
        {
            PdfFunction fn = _factory.Create(new List<object>
            {
                CreateExponentialFunction(new double[] { 0 }, new double[] { 1 }),
                CreateExponentialFunction(new double[] { 1 }, new double[] { 0 })
            }, true);
            Assert.Equal(1, fn.NumInputs);
            Assert.Equal(2, fn.NumOutputs);
            Assert.Equal(new[] { 0.25, 0.75 }, Evaluate(fn, 0.25));
        }

        [Fact]
        public void ArrayOfFunctions_AcceptsASingleMultiOutputFunction()
        {
            PdfFunction fn = _factory.Create(new List<object>
            {
                CreateExponentialFunction(new double[] { 0, 0, 0 }, new double[] { 1, 1, 1 })
            }, true);
            Assert.Equal(1, fn.NumInputs);
            Assert.Equal(3, fn.NumOutputs);
        }

        [Fact]
        public void ArrayOfFunctions_RejectsSeveralMultiOutputFunctions()
        {
            var ex = Assert.Throws<FormatError>(() => _factory.Create(new List<object>
            {
                CreateExponentialFunction(new double[] { 0, 0 }, new double[] { 1, 1 }),
                CreateExponentialFunction(new double[] { 0, 0 }, new double[] { 1, 1 })
            }, true));
            Assert.Equal("Invalid array of functions.", ex.Message);
        }

        [Fact]
        public void ArrayOfFunctions_RequiresParseArray()
        {
            Assert.Throws<PdfException>(() => _factory.Create(new List<object>
            {
                CreateExponentialFunction(new double[] { 0 }, new double[] { 1 })
            }));
        }

        // Stitching function.

        [Fact]
        public void Stitching_RejectsACircularSubFunction()
        {
            var dict = new Dict();
            dict.Set("FunctionType", FunctionType.Stitching);
            dict.Set("Domain", Nums(0, 1));
            dict.Set("Functions", new List<object> { dict });
            var ex = Assert.Throws<FormatError>(() => _factory.Create(dict));
            Assert.Equal("Circular stitched function", ex.Message);
        }

        [Fact]
        public void Stitching_HasTheOutputsOfItsSubFunctions()
        {
            PdfFunction fn = CreateStitchedFunction(
                CreateExponentialFunction(new double[] { 0, 0, 0 }, new double[] { 1, 1, 1 }),
                CreateExponentialFunction(new double[] { 1, 0, 0 }, new double[] { 0, 0, 1 }));
            Assert.Equal(1, fn.NumInputs);
            Assert.Equal(3, fn.NumOutputs);
            Assert.Equal(new[] { 0.5, 0.5, 0.5 }, Evaluate(fn, 0.25));
            Assert.Equal(new[] { 0.5, 0, 0.5 }, Evaluate(fn, 0.75));
        }

        [Fact]
        public void Stitching_BoundaryValueBelongsToTheUpperSubFunction()
        {
            PdfFunction fn = CreateStitchedFunction(
                CreateExponentialFunction(new double[] { 0 }, new double[] { 1 }),
                CreateExponentialFunction(new double[] { 10 }, new double[] { 20 }));
            Assert.Equal(1.0, Evaluate(fn, 0.5 - 1e-9)[0], 6);
            Assert.Equal(new[] { 10.0 }, Evaluate(fn, 0.5));
            // Inputs outside the domain are clamped.
            Assert.Equal(new[] { 20.0 }, Evaluate(fn, 7));
            Assert.Equal(new[] { 0.0 }, Evaluate(fn, -7));
        }

        [Fact]
        public void Stitching_ReversedEncodeMapsTheSubDomainBackwards()
        {
            var dict = new Dict();
            dict.Set("FunctionType", 3);
            dict.Set("Domain", Nums(0, 1));
            dict.Set("Functions", new List<object> { CreateExponentialFunction(new double[] { 0 }, new double[] { 1 }) });
            dict.Set("Bounds", Nums());
            dict.Set("Encode", Nums(1, 0));
            PdfFunction fn = _factory.Create(dict);
            Assert.Equal(new[] { 0.75 }, Evaluate(fn, 0.25));
        }

        [Fact]
        public void Stitching_RejectsSubFunctionsWithSeveralInputs()
        {
            var ex = Assert.Throws<FormatError>(() => CreateStitchedFunction(
                CreateExponentialFunction(new double[] { 0, 0, 0 }, new double[] { 1, 1, 1 }),
                CreateSampledStream(new double[] { 0, 1, 0, 1 }, new double[] { 0, 1, 0, 1, 0, 1 }, new double[] { 2, 2 },
                    new byte[12])));
            Assert.Equal("Incompatible sub-functions for stitched function", ex.Message);
        }

        [Fact]
        public void Stitching_RejectsSubFunctionsWithDifferentOutputs()
        {
            var ex = Assert.Throws<FormatError>(() => CreateStitchedFunction(
                CreateExponentialFunction(new double[] { 0, 0, 0 }, new double[] { 1, 1, 1 }),
                CreateExponentialFunction(new double[] { 0 }, new double[] { 1 })));
            Assert.Equal("Incompatible sub-functions for stitched function", ex.Message);
        }

        [Fact]
        public void Stitching_RejectsAnEmptyArrayOfSubFunctions()
        {
            var ex = Assert.Throws<FormatError>(() => CreateStitchedFunction());
            Assert.Equal("Incompatible sub-functions for stitched function", ex.Message);
        }

        // Factory.

        [Fact]
        public void UnknownFunctionTypeIsRejected()
        {
            var dict = new Dict();
            dict.Set("FunctionType", 7);
            var ex = Assert.Throws<FormatError>(() => _factory.Create(dict));
            Assert.Equal("Unknown function type: 7", ex.Message);
        }

        [Fact]
        public void FunctionsAreCachedByReference()
        {
            var xref = new FakeXRef();
            Ref r = xref.Add(5, xref.D("FunctionType", 2, "Domain", L(0, 1), "C0", L(0), "C1", L(1), "N", 1));
            var factory = new PdfFunctionFactory(xref);
            PdfFunction a = factory.Create(r);
            PdfFunction b = factory.Create(r);
            Assert.Same(a, b);
            Assert.Equal(1, xref.FetchCount);
            // A dictionary with the same object id is a cache hit as well.
            Assert.Same(a, factory.Create((Dict)xref.Fetch(r)));
        }

        [Fact]
        public void IsPdfFunctionRecognisesDictionariesAndStreams()
        {
            var d = new Dict();
            Assert.False(PdfFunctionFactory.IsPdfFunction(d));
            d.Set("FunctionType", 0);
            Assert.True(PdfFunctionFactory.IsPdfFunction(d));
            Assert.True(PdfFunctionFactory.IsPdfFunction(new Stream(new byte[1], 0, 1, d)));
            Assert.False(PdfFunctionFactory.IsPdfFunction(N("x")));
        }
    }
}
