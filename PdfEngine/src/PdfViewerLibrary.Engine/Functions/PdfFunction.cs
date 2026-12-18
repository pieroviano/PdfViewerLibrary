// Ported from pdf.js src/core/function.js (pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77),
// Apache-2.0. Copyright Mozilla Foundation.
//
// Left out: the async API (functions are created synchronously), the dynamic import of the PostScript module
// and the wasm / JS-source PostScript compilers (type 4 functions always run on the stack interpreter, see
// PostScriptEvaluator).
using System;
using System.Collections.Generic;
using System.Globalization;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Functions
{
    /// <summary>pdf.js <c>FunctionType</c>.</summary>
    public static class FunctionType
    {
        public const int Sampled = 0;
        public const int ExponentialInterpolation = 2;
        public const int Stitching = 3;
        public const int PostScriptCalculator = 4;
    }

    /// <summary>Evaluates a function: reads inputs at <c>src[srcOffset...]</c>, writes outputs at <c>dest[destOffset...]</c>.</summary>
    public delegate void PdfFunctionEvaluator(double[] src, int srcOffset, double[] dest, int destOffset);

    /// <summary>A parsed PDF function with its arity (pdf.js: a function object carrying numInputs/numOutputs).</summary>
    public sealed class PdfFunction
    {
        private readonly PdfFunctionEvaluator _evaluator;

        public PdfFunction(PdfFunctionEvaluator evaluator, int numInputs, int numOutputs)
        {
            _evaluator = evaluator;
            NumInputs = numInputs;
            NumOutputs = numOutputs;
        }

        public int NumInputs { get; private set; }
        public int NumOutputs { get; private set; }

        public void Invoke(double[] src, int srcOffset, double[] dest, int destOffset)
        {
            if (destOffset >= 0 && (long)destOffset + NumOutputs <= dest.Length)
            {
                _evaluator(src, srcOffset, dest, destOffset);
                return;
            }
            // A function with more outputs than the caller's buffer holds (a damaged tint transform): like a typed array
            // in pdf.js, the writes past the end are dropped.
            var scratch = new double[Math.Max(0, NumOutputs)];
            _evaluator(src, srcOffset, scratch, 0);
            for (int i = 0; i < scratch.Length; i++)
            {
                long d = (long)destOffset + i;
                if (d >= 0 && d < dest.Length) dest[d] = scratch[i];
            }
        }

        /// <summary>Convenience: evaluates on <paramref name="inputs"/> and returns a new output array.</summary>
        public double[] Evaluate(params double[] inputs)
        {
            var dest = new double[NumOutputs];
            _evaluator(inputs, 0, dest, 0);
            return dest;
        }
    }

    public sealed class PdfFunctionFactory
    {
        private readonly IXRef _xref;
        private readonly LocalFunctionCache _localFunctionCache = new LocalFunctionCache();

        public PdfFunctionFactory(IXRef xref)
        {
            if (xref == null) throw new ArgumentNullException("xref");
            _xref = xref;
        }

        public IXRef Xref { get { return _xref; } }

        /// <summary>
        /// Creates (or returns the cached) function for a reference, dictionary or stream; with
        /// <paramref name="parseArray"/> also an array of single-output functions.
        /// </summary>
        public PdfFunction Create(object fn, bool parseArray = false)
        {
            Ref fnRef = null;
            // Check if the function is cached first, to avoid re-parsing it.
            if (fn is Ref)
            {
                fnRef = (Ref)fn;
            }
            else
            {
                var d = fn as Dict;
                var s = fn as BaseStream;
                string objId = d != null ? d.ObjId : (s != null && s.Dict != null ? s.Dict.ObjId : null);
                if (objId != null) fnRef = Ref.FromString(objId);
            }
            if (fnRef != null)
            {
                PdfFunction cached = _localFunctionCache.GetByRef(fnRef);
                if (cached != null) return cached;
            }

            object fnObj = _xref.FetchIfRef(fn);
            PdfFunction parsedFn;
            var list = fnObj as List<object>;
            if (list != null)
            {
                if (!parseArray)
                {
                    throw new PdfException("PDFFunctionFactory.create - expected \"parseArray\" argument.");
                }
                parsedFn = PdfFunctionParser.ParseArray(this, list);
            }
            else
            {
                parsedFn = PdfFunctionParser.Parse(this, fnObj, null);
            }

            // Attempt to cache the parsed function, by reference.
            if (fnRef != null) _localFunctionCache.Set(null, fnRef, parsedFn);
            return parsedFn;
        }

        /// <summary>True when <paramref name="v"/> is a dictionary or stream with a /FunctionType entry (pdf.js <c>isPDFFunction</c>).</summary>
        public static bool IsPdfFunction(object v)
        {
            Dict fnDict;
            if (v is Dict) fnDict = (Dict)v;
            else if (v is BaseStream) fnDict = ((BaseStream)v).Dict;
            else return false;
            return fnDict != null && fnDict.Has("FunctionType");
        }
    }

    internal static class PdfFunctionParser
    {
        // Limit multilinear interpolation's 2^m vertex growth for m inputs.
        // Above this limit, simplex interpolation uses at most m + 1 vertices.
        internal const int MaxMultilinearInputs = 8;

        // JS unary plus applied to a PDF value (non-numbers become NaN).
        private static double ToNumber(object x)
        {
            if (x is int) return (int)x;
            if (x is double) return (double)x;
            if (x is long) return (long)x;
            if (x == null) return 0;
            if (x is bool) return (bool)x ? 1 : 0;
            var s = x as string;
            if (s != null)
            {
                s = s.Trim();
                if (s.Length == 0) return 0;
                double d;
                return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : double.NaN;
            }
            return double.NaN;
        }

        internal static double[] ToNumberArray(object arr)
        {
            var list = arr as List<object>;
            if (list == null) return null;
            var result = new double[list.Count];
            for (int i = 0; i < result.Length; i++) result[i] = ToNumber(list[i]);
            return result;
        }

        // Array element access with typed-array semantics: out of range reads give NaN.
        private static double At(double[] a, int i)
        {
            return (uint)i < (uint)a.Length ? a[i] : double.NaN;
        }

        // ISO 32000-1:2008, 7.10.2.
        private static double Interpolate(double x, double xmin, double xmax, double ymin, double ymax)
        {
            // A degenerate /Domain entry, e.g. [0 0], occurs in real-world PDFs.
            return xmin == xmax ? ymin : ymin + (x - xmin) * ((ymax - ymin) / (xmax - xmin));
        }

        internal static double[] GetSampleArray(double[] size, int outputSize, int bps, BaseStream stream)
        {
            // The spec allows 1, 2, 4, 8, 12, 16, 24 and 32; anything outside 1..32 cannot be read from a 32-bit code buffer.
            if (bps < 1 || bps > 32) throw new FormatError("Invalid BitsPerSample: " + bps.ToString(CultureInfo.InvariantCulture));
            double lengthD = outputSize;
            foreach (double s in size) lengthD *= s;
            // Each sample is held as a double, so the table is bounded like any other decoded buffer.
            if (!(lengthD >= 0) || lengthD > 0x10000000 || lengthD * 8 > PdfLimits.MaxDecodedStreamSize)
            {
                throw new FormatError("Invalid sampled function: sample count " + lengthD.ToString(CultureInfo.InvariantCulture));
            }
            int length = (int)lengthD;

            var array = new double[length];
            int codeSize = 0;
            int codeBuf = 0;
            // 32 is a valid bps so shifting won't work.
            double sampleMul = 1.0 / (Math.Pow(2.0, bps) - 1);

            byte[] strBytes = stream.PeekBytes((int)Math.Min(Math.Ceiling(length * (double)bps / 8), int.MaxValue));
            int strIdx = 0;
            for (int i = 0; i < length; i++)
            {
                while (codeSize < bps)
                {
                    codeBuf <<= 8;
                    codeBuf |= strIdx < strBytes.Length ? strBytes[strIdx] : 0;
                    strIdx++;
                    codeSize += 8;
                }
                codeSize -= bps;
                // Use an unsigned shift, since codeBuf can have the high bit set for 32 bits-per-sample data.
                array[i] = ((uint)codeBuf >> codeSize) * sampleMul;
                codeBuf &= (1 << codeSize) - 1;
            }
            return array;
        }

        internal static PdfFunction Parse(PdfFunctionFactory factory, object fn, HashSet<Dict> ancestors)
        {
            Dict dict = fn as Dict;
            var stream = fn as BaseStream;
            if (stream != null) dict = stream.Dict;
            if (dict == null) throw new FormatError("Unknown function type: undefined");
            object typeNum = dict.Get("FunctionType");

            if (typeNum is int)
            {
                switch ((int)typeNum)
                {
                    case FunctionType.Sampled:
                        return ConstructSampled(factory, stream, dict);
                    case FunctionType.ExponentialInterpolation:
                        return ConstructInterpolated(factory, dict);
                    case FunctionType.Stitching:
                        return ConstructStitched(factory, dict, ancestors);
                    case FunctionType.PostScriptCalculator:
                        return ConstructPostScript(factory, stream, dict);
                }
            }
            throw new FormatError("Unknown function type: " + (typeNum == null ? "undefined" : Convert.ToString(typeNum, CultureInfo.InvariantCulture)));
        }

        internal static PdfFunction ParseArray(PdfFunctionFactory factory, List<object> fnObj)
        {
            var fnArray = new List<PdfFunction>();
            foreach (object fn in fnObj) fnArray.Add(Parse(factory, factory.Xref.FetchIfRef(fn), null));
            if (fnArray.Count == 1) return fnArray[0];
            // Combine single-output functions with matching input counts.
            int numInputs = fnArray.Count > 0 ? fnArray[0].NumInputs : 0;
            foreach (PdfFunction f in fnArray)
            {
                if (f.NumInputs != numInputs || f.NumOutputs != 1) throw new FormatError("Invalid array of functions.");
            }
            PdfFunction[] fns = fnArray.ToArray();
            return new PdfFunction(delegate(double[] src, int srcOffset, double[] dest, int destOffset)
            {
                for (int i = 0; i < fns.Length; i++) fns[i].Invoke(src, srcOffset, dest, destOffset + i);
            }, numInputs, fns.Length);
        }

        private sealed class SampledFunction
        {
            private readonly int _inputSize, _outputSize;
            private readonly double[] _domain, _range, _encode, _decode, _size, _samples;
            private readonly bool _useSimplex;
            // Scratch state reused across calls (guarded by a lock).
            private readonly double[] _weights0, _weights1;
            private readonly int[] _steps, _sorted, _vertices;
            private readonly double[] _vertexWeights;

            public SampledFunction(int inputSize, int outputSize, double[] domain, double[] range, double[] encode,
                double[] decode, double[] size, double[] samples)
            {
                _inputSize = inputSize;
                _outputSize = outputSize;
                _domain = domain;
                _range = range;
                _encode = encode;
                _decode = decode;
                _size = size;
                _samples = samples;
                _useSimplex = inputSize > MaxMultilinearInputs;
                _steps = new int[inputSize];
                _weights0 = new double[inputSize];
                _weights1 = new double[inputSize];
                _sorted = _useSimplex ? new int[inputSize] : null;
                int maxVertices = _useSimplex ? inputSize + 1 : 1 << inputSize;
                _vertices = new int[maxVertices];
                _vertexWeights = new double[maxVertices];
            }

            public void Evaluate(double[] src, int srcOffset, double[] dest, int destOffset)
            {
                lock (this)
                {
                    EvaluateLocked(src, srcOffset, dest, destOffset);
                }
            }

            private void EvaluateLocked(double[] src, int srcOffset, double[] dest, int destOffset)
            {
                // ISO 32000-1:2008, 7.10.2.
                double bas = 0, k = _outputSize;
                int numActive = 0;
                // Map inputs to sample coordinates.
                for (int i = 0; i < _inputSize; ++i)
                {
                    // x_i' = min(max(x_i, Domain_2i), Domain_2i+1)
                    double domain2i = At(_domain, 2 * i);
                    double domain2i1 = At(_domain, 2 * i + 1);
                    double xi = JsMath.Clamp(At(src, srcOffset + i), domain2i, domain2i1);

                    // e_i = Interpolate(x_i', Domain_2i, Domain_2i+1, Encode_2i, Encode_2i+1)
                    double e = Interpolate(xi, domain2i, domain2i1, At(_encode, 2 * i), At(_encode, 2 * i + 1));

                    // e_i' = min(max(e_i, 0), Size_i - 1)
                    double sizeI = At(_size, i);
                    e = JsMath.Clamp(e, 0, sizeI - 1);

                    double e0 = Math.Floor(e); // e1 = e0 + 1
                    bas += e0 * k;
                    // Integer sample coordinates need no interpolation along this axis.
                    if (e != e0)
                    {
                        _steps[numActive] = JsMath.ToIndex(k);
                        _weights0[numActive] = e0 + 1 - e; // (e1 - e) / (e1 - e0)
                        _weights1[numActive] = e - e0; // (e - e0) / (e1 - e0)
                        numActive++;
                    }
                    k *= sizeI;
                }

                _vertices[0] = JsMath.ToIndex(bas);
                _vertexWeights[0] = 1;
                int numVertices = 1;
                if (!_useSimplex)
                {
                    // Build the 2^numActive vertices and their product weights.
                    for (int i = 0; i < numActive; i++)
                    {
                        int step = _steps[i];
                        double w0 = _weights0[i], w1 = _weights1[i];
                        for (int j = 0; j < numVertices; j++)
                        {
                            _vertices[numVertices + j] = unchecked(_vertices[j] + step);
                            _vertexWeights[numVertices + j] = _vertexWeights[j] * w1;
                            _vertexWeights[j] *= w0;
                        }
                        numVertices <<= 1;
                    }
                }
                else if (numActive > 0)
                {
                    // Sort axes by decreasing fraction to find the containing simplex.
                    // Results can differ from multilinear interpolation.
                    for (int i = 0; i < numActive; i++)
                    {
                        double w1 = _weights1[i];
                        int j = i;
                        for (; j > 0 && _weights1[_sorted[j - 1]] < w1; j--) _sorted[j] = _sorted[j - 1];
                        _sorted[j] = i;
                    }
                    // Use consecutive differences in [1, ...fractions, 0] as weights.
                    _vertexWeights[0] = _weights0[_sorted[0]];
                    for (int i = 0; i < numActive; i++)
                    {
                        int a = _sorted[i];
                        _vertices[i + 1] = unchecked(_vertices[i] + _steps[a]);
                        _vertexWeights[i + 1] = i + 1 < numActive ? _weights1[a] - _weights1[_sorted[i + 1]] : _weights1[a];
                    }
                    numVertices = numActive + 1;
                }

                for (int j = 0; j < _outputSize; ++j)
                {
                    // Weighted sum of the samples for this output.
                    double rj = 0;
                    for (int i = 0; i < numVertices; i++)
                    {
                        long idx = (long)(uint)_vertices[i] + j;
                        rj += (idx < _samples.Length ? _samples[idx] : double.NaN) * _vertexWeights[i];
                    }

                    // GetSampleArray already scales samples by 1 / (2^bps - 1).
                    rj = Interpolate(rj, 0, 1, At(_decode, 2 * j), At(_decode, 2 * j + 1));

                    // y_j = min(max(r_j, range_2j), range_2j+1)
                    dest[destOffset + j] = JsMath.Clamp(rj, At(_range, 2 * j), At(_range, 2 * j + 1));
                }
            }
        }

        private static PdfFunction ConstructSampled(PdfFunctionFactory factory, BaseStream fn, Dict dict)
        {
            double[] domain = ToNumberArray(dict.GetArray("Domain"));
            double[] range = ToNumberArray(dict.GetArray("Range"));

            if (domain == null || range == null) throw new FormatError("No domain or range");
            if (fn == null) throw new FormatError("A sampled function must be a stream.");

            int inputSize = domain.Length / 2;
            int outputSize = range.Length / 2;

            double[] size = ToNumberArray(dict.GetArray("Size"));
            object bpsObj = dict.Get("BitsPerSample");
            object orderObj = dict.Get("Order");
            bool orderIsOne = orderObj == null || (PdfNumber.IsNumber(orderObj) && PdfNumber.ToDouble(orderObj) == 1)
                || (PdfNumber.IsNumber(orderObj) && PdfNumber.ToDouble(orderObj) == 0);
            if (!orderIsOne)
            {
                // No description how cubic spline interpolation works in PDF32000:2008. As in poppler, ignoring
                // the order, linear interpolation may work as good.
                PdfLog.Information("No support for cubic spline interpolation: " + Convert.ToString(orderObj, CultureInfo.InvariantCulture));
            }

            if (size == null) throw new FormatError("No size");
            if (!PdfNumber.IsNumber(bpsObj)) throw new FormatError("Invalid BitsPerSample");
            int bps = PdfNumber.ToInt(bpsObj);

            double[] encode = ToNumberArray(dict.GetArray("Encode"));
            if (encode == null)
            {
                encode = new double[inputSize * 2];
                for (int i = 0; i < inputSize; ++i)
                {
                    encode[2 * i] = 0;
                    encode[2 * i + 1] = At(size, i) - 1;
                }
            }

            double[] decode = ToNumberArray(dict.GetArray("Decode")) ?? range;

            double[] samples = GetSampleArray(size, outputSize, bps, fn);
            var sampled = new SampledFunction(inputSize, outputSize, domain, range, encode, decode, size, samples);
            return new PdfFunction(sampled.Evaluate, inputSize, outputSize);
        }

        private static PdfFunction ConstructInterpolated(PdfFunctionFactory factory, Dict dict)
        {
            double[] domain = ToNumberArray(dict.GetArray("Domain"));
            double[] c0 = ToNumberArray(dict.GetArray("C0")) ?? new double[] { 0 };
            double[] c1 = ToNumberArray(dict.GetArray("C1")) ?? new double[] { 1 };
            object nObj = dict.Get("N");
            double n = nObj == null ? double.NaN : ToNumber(nObj);

            int length = c0.Length;
            var diff = new double[length];
            for (int i = 0; i < length; ++i) diff[i] = At(c1, i) - c0[i];

            PdfFunctionEvaluator fn = delegate(double[] src, int srcOffset, double[] dest, int destOffset)
            {
                double s = At(src, srcOffset);
                double x = n == 1 ? s : JsMath.Pow(s, n);
                for (int j = 0; j < length; ++j) dest[destOffset + j] = c0[j] + x * diff[j];
            };
            return new PdfFunction(fn, domain != null ? domain.Length / 2 : 1, length);
        }

        private static PdfFunction ConstructStitched(PdfFunctionFactory factory, Dict dict, HashSet<Dict> ancestors)
        {
            if (ancestors == null) ancestors = new HashSet<Dict>();
            double[] domain = ToNumberArray(dict.GetArray("Domain"));

            if (domain == null) throw new FormatError("No domain");

            int inputSize = domain.Length / 2;
            if (inputSize != 1) throw new FormatError("Bad domain for stitched function");
            IXRef xref = factory.Xref;

            var fns = new List<PdfFunction>();
            if (ancestors.Contains(dict)) throw new FormatError("Circular stitched function");
            if (ancestors.Count >= PdfLimits.MaxNesting) throw new FormatError("Stitched functions are nested too deeply");
            ancestors.Add(dict);
            try
            {
                var functions = dict.Get("Functions") as List<object>;
                if (functions == null) throw new FormatError("Invalid /Functions entry of stitched function");
                foreach (object fn in functions) fns.Add(Parse(factory, xref.FetchIfRef(fn), ancestors));
            }
            finally
            {
                ancestors.Remove(dict);
            }
            // Each sub-function takes one input and produces all outputs (Table 41).
            int numOutputs = fns.Count > 0 ? fns[0].NumOutputs : 0;
            bool incompatible = fns.Count == 0;
            foreach (PdfFunction f in fns)
            {
                if (f.NumInputs != 1 || f.NumOutputs != numOutputs) incompatible = true;
            }
            if (incompatible) throw new FormatError("Incompatible sub-functions for stitched function");

            double[] bounds = ToNumberArray(dict.GetArray("Bounds"));
            double[] encode = ToNumberArray(dict.GetArray("Encode"));
            PdfFunction[] fnArr = fns.ToArray();

            PdfFunctionEvaluator evaluator = delegate(double[] src, int srcOffset, double[] dest, int destOffset)
            {
                if (bounds == null || encode == null) throw new FormatError("Invalid /Bounds or /Encode entry of stitched function");
                // Clamp to domain.
                double v = JsMath.Clamp(At(src, srcOffset), domain[0], domain[1]);
                // Calculate which bound the value is in.
                int length = bounds.Length;
                int i;
                for (i = 0; i < length; ++i)
                {
                    if (v < bounds[i]) break;
                }

                // Encode the value into the domain of the function.
                double dmin = i > 0 ? bounds[i - 1] : domain[0];
                double dmax = i < length ? bounds[i] : domain[1];

                // The pdf.js buffer is a Float32Array(1).
                var tmpBuf = new double[1];
                tmpBuf[0] = (float)Interpolate(v, dmin, dmax, At(encode, 2 * i), At(encode, 2 * i + 1));
                // Call the appropriate function.
                if (i >= fnArr.Length) throw new FormatError("Missing sub-function of stitched function");
                fnArr[i].Invoke(tmpBuf, 0, dest, destOffset);
            };
            return new PdfFunction(evaluator, inputSize, numOutputs);
        }

        private static PdfFunction ConstructPostScript(PdfFunctionFactory factory, BaseStream fn, Dict dict)
        {
            double[] domain = ToNumberArray(dict.GetArray("Domain"));
            double[] range = ToNumberArray(dict.GetArray("Range"));

            if (domain == null) throw new FormatError("No domain.");
            if (range == null) throw new FormatError("No range.");
            if (fn == null) throw new FormatError("A PostScript calculator function must be a stream.");

            string psCode = CoreUtils.BytesToString(fn.PeekBytes(0));
            int numInputs = domain.Length / 2, numOutputs = range.Length / 2;

            return new PdfFunction(PostScriptEvaluator.Build(psCode, domain, range), numInputs, numOutputs);
        }
    }
}
