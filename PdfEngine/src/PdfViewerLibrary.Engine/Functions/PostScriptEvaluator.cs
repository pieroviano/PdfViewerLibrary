// Ported from pdf.js src/core/postscript/js_evaluator.js (PSStackBasedInterpreter and the interpreter fallback of
// buildPostScriptJsFunction; pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0.
// Copyright Mozilla Foundation.
//
// Not ported: PsJsCompiler (the JS IR compiler fed by PSStackToTree) and the wasm compiler. pdf.js uses the
// interpreter below whenever that compiler declines a program, so every program runs through it here.
// The interpreter keeps pdf.js's quirks: a fixed 100-slot stack where pushes beyond the end are dropped, and
// reads/writes outside the stack behave like out-of-range typed-array accesses (NaN / ignored).
using System;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Functions
{
    /// <summary>The operand stack (pdf.js <c>PostScriptStack</c> role): values plus a "is boolean" flag per slot.</summary>
    internal sealed class PostScriptStack
    {
        public const int Capacity = 100;

        public readonly double[] Values = new double[Capacity];
        public readonly byte[] IsBool = new byte[Capacity];
        public int Sp;

        public double Get(int i) { return (uint)i < Capacity ? Values[i] : double.NaN; }

        public double Get(double i)
        {
            return i >= 0 && i < Capacity && i == Math.Floor(i) ? Values[(int)i] : double.NaN;
        }

        public void Set(int i, double v) { if ((uint)i < Capacity) Values[i] = v; }

        public byte Bool(int i) { return (uint)i < Capacity ? IsBool[i] : (byte)0; }

        public byte Bool(double i)
        {
            return i >= 0 && i < Capacity && i == Math.Floor(i) ? IsBool[(int)i] : (byte)0;
        }

        public void SetBool(int i, byte b) { if ((uint)i < Capacity) IsBool[i] = b; }

        public void Push(double v, byte isBool = 0)
        {
            if (Sp < Capacity)
            {
                SetBool(Sp, isBool);
                Set(Sp, v);
                Sp++;
            }
        }
    }

    /// <summary>Evaluates a parsed Type 4 program on a stack machine.</summary>
    internal static class PostScriptEvaluator
    {
        private const double DegToRad = Math.PI / 180;
        private const double RadToDeg = 180 / Math.PI;

        [ThreadStatic] private static PostScriptStack _stack;

        /// <summary>JS <c>x | 0</c>.</summary>
        internal static int ToInt32(double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) return 0;
            if (d >= -2147483648.0 && d <= 2147483647.0) return (int)d;
            double t = Math.Truncate(d);
            double m = t % 4294967296.0;
            if (m < 0) m += 4294967296.0;
            return unchecked((int)(uint)m);
        }

        private static double Trunc(double d)
        {
            return Math.Truncate(d);
        }

        private static void ExecOp(PostScriptStack st, int op)
        {
            double[] stack = st.Values;
            switch (op)
            {
                case PsToken.True:
                    st.Push(1, 1);
                    return;
                case PsToken.False:
                    st.Push(0, 1);
                    return;
                case PsToken.Abs:
                    st.Set(st.Sp - 1, Math.Abs(st.Get(st.Sp - 1)));
                    break;
                case PsToken.Neg:
                    st.Set(st.Sp - 1, -st.Get(st.Sp - 1));
                    break;
                case PsToken.Ceiling:
                    st.Set(st.Sp - 1, Math.Ceiling(st.Get(st.Sp - 1)));
                    break;
                case PsToken.Floor:
                    st.Set(st.Sp - 1, Math.Floor(st.Get(st.Sp - 1)));
                    break;
                case PsToken.Round:
                    st.Set(st.Sp - 1, Math.Floor(st.Get(st.Sp - 1) + 0.5));
                    break;
                case PsToken.Truncate:
                    st.Set(st.Sp - 1, Trunc(st.Get(st.Sp - 1)));
                    break;
                case PsToken.Sqrt:
                    st.Set(st.Sp - 1, Math.Sqrt(st.Get(st.Sp - 1)));
                    break;
                case PsToken.Sin:
                    st.Set(st.Sp - 1, Math.Sin((st.Get(st.Sp - 1) % 360) * DegToRad));
                    break;
                case PsToken.Cos:
                    st.Set(st.Sp - 1, Math.Cos((st.Get(st.Sp - 1) % 360) * DegToRad));
                    break;
                case PsToken.Ln:
                    st.Set(st.Sp - 1, Math.Log(st.Get(st.Sp - 1)));
                    break;
                case PsToken.Log:
                    st.Set(st.Sp - 1, Math.Log10(st.Get(st.Sp - 1)));
                    break;
                case PsToken.Cvi:
                    st.Set(st.Sp - 1, ToInt32(Trunc(st.Get(st.Sp - 1))));
                    break;
                case PsToken.Cvr:
                    break; // values are already doubles
                case PsToken.Not:
                {
                    double v = st.Get(st.Sp - 1);
                    st.Set(st.Sp - 1, st.Bool(st.Sp - 1) != 0 ? 1 - v : ~ToInt32(v));
                    return;
                }
                case PsToken.Add:
                {
                    double b = st.Get(--st.Sp);
                    st.Set(st.Sp - 1, st.Get(st.Sp - 1) + b);
                    break;
                }
                case PsToken.Sub:
                {
                    double b = st.Get(--st.Sp);
                    st.Set(st.Sp - 1, st.Get(st.Sp - 1) - b);
                    break;
                }
                case PsToken.Mul:
                {
                    double b = st.Get(--st.Sp);
                    st.Set(st.Sp - 1, st.Get(st.Sp - 1) * b);
                    break;
                }
                case PsToken.Div:
                {
                    double b = st.Get(--st.Sp);
                    st.Set(st.Sp - 1, b != 0 ? st.Get(st.Sp - 1) / b : 0);
                    break;
                }
                case PsToken.IDiv:
                {
                    double b = st.Get(--st.Sp);
                    st.Set(st.Sp - 1, b != 0 ? Trunc(st.Get(st.Sp - 1) / b) : 0);
                    break;
                }
                case PsToken.Mod:
                {
                    double b = st.Get(--st.Sp);
                    st.Set(st.Sp - 1, b != 0 ? st.Get(st.Sp - 1) % b : 0);
                    break;
                }
                case PsToken.Exp:
                {
                    double b = st.Get(--st.Sp);
                    st.Set(st.Sp - 1, JsMath.Pow(st.Get(st.Sp - 1), b));
                    break;
                }
                case PsToken.Atan:
                {
                    // Stack: [..., dy, dx] with dx on top.
                    double dx = st.Get(--st.Sp);
                    double deg = Math.Atan2(st.Get(st.Sp - 1), dx) * RadToDeg;
                    st.Set(st.Sp - 1, deg < 0 ? deg + 360 : deg);
                    break;
                }
                case PsToken.Eq:
                {
                    double b = st.Get(--st.Sp);
                    // A boolean is never equal to a number.
                    st.Set(st.Sp - 1, st.Get(st.Sp - 1) == b && st.Bool(st.Sp - 1) == st.Bool(st.Sp) ? 1 : 0);
                    st.SetBool(st.Sp - 1, 1);
                    return;
                }
                case PsToken.Ne:
                {
                    double b = st.Get(--st.Sp);
                    st.Set(st.Sp - 1, st.Get(st.Sp - 1) != b || st.Bool(st.Sp - 1) != st.Bool(st.Sp) ? 1 : 0);
                    st.SetBool(st.Sp - 1, 1);
                    return;
                }
                case PsToken.Gt:
                {
                    double b = st.Get(--st.Sp);
                    st.Set(st.Sp - 1, st.Get(st.Sp - 1) > b ? 1 : 0);
                    st.SetBool(st.Sp - 1, 1);
                    return;
                }
                case PsToken.Ge:
                {
                    double b = st.Get(--st.Sp);
                    st.Set(st.Sp - 1, st.Get(st.Sp - 1) >= b ? 1 : 0);
                    st.SetBool(st.Sp - 1, 1);
                    return;
                }
                case PsToken.Lt:
                {
                    double b = st.Get(--st.Sp);
                    st.Set(st.Sp - 1, st.Get(st.Sp - 1) < b ? 1 : 0);
                    st.SetBool(st.Sp - 1, 1);
                    return;
                }
                case PsToken.Le:
                {
                    double b = st.Get(--st.Sp);
                    st.Set(st.Sp - 1, st.Get(st.Sp - 1) <= b ? 1 : 0);
                    st.SetBool(st.Sp - 1, 1);
                    return;
                }
                case PsToken.And:
                {
                    int b = ToInt32(st.Get(--st.Sp));
                    st.Set(st.Sp - 1, ToInt32(st.Get(st.Sp - 1)) & b);
                    st.SetBool(st.Sp - 1, (byte)(st.Bool(st.Sp - 1) & st.Bool(st.Sp)));
                    return;
                }
                case PsToken.Or:
                {
                    int b = ToInt32(st.Get(--st.Sp));
                    st.Set(st.Sp - 1, ToInt32(st.Get(st.Sp - 1)) | b);
                    st.SetBool(st.Sp - 1, (byte)(st.Bool(st.Sp - 1) & st.Bool(st.Sp)));
                    return;
                }
                case PsToken.Xor:
                {
                    int b = ToInt32(st.Get(--st.Sp));
                    st.Set(st.Sp - 1, ToInt32(st.Get(st.Sp - 1)) ^ b);
                    st.SetBool(st.Sp - 1, (byte)(st.Bool(st.Sp - 1) & st.Bool(st.Sp)));
                    return;
                }
                case PsToken.BitShift:
                {
                    int amt = ToInt32(st.Get(--st.Sp));
                    int v = ToInt32(st.Get(st.Sp - 1));
                    // JS shift counts use the low five bits, like C#.
                    st.Set(st.Sp - 1, amt > 0 ? v << amt : v >> -amt);
                    break;
                }
                case PsToken.Min:
                {
                    double b = st.Get(--st.Sp);
                    st.Set(st.Sp - 1, JsMath.Min(st.Get(st.Sp - 1), b));
                    break;
                }
                case PsToken.Max:
                {
                    double b = st.Get(--st.Sp);
                    st.Set(st.Sp - 1, JsMath.Max(st.Get(st.Sp - 1), b));
                    break;
                }
                case PsToken.Dup:
                    st.Push(st.Get(st.Sp - 1), st.Bool(st.Sp - 1));
                    return;
                case PsToken.Exch:
                {
                    double a = st.Get(--st.Sp);
                    byte aIsBool = st.Bool(st.Sp);
                    double b = st.Get(--st.Sp);
                    byte bIsBool = st.Bool(st.Sp);
                    st.Push(a, aIsBool);
                    st.Push(b, bIsBool);
                    return;
                }
                case PsToken.Pop:
                    st.Sp--;
                    return;
                case PsToken.Copy:
                {
                    double n = Trunc(st.Get(--st.Sp));
                    int sp = st.Sp;
                    double bas = sp - n;
                    // Pushes beyond the capacity are dropped, so stop once the stack is full.
                    for (double k = 0; k < n && st.Sp < PostScriptStack.Capacity; k++)
                    {
                        st.Push(st.Get(bas + k), st.Bool(bas + k));
                    }
                    return;
                }
                case PsToken.Index:
                {
                    double i = Trunc(st.Get(--st.Sp));
                    double idx = st.Sp - 1 - i;
                    st.Push(st.Get(idx), st.Bool(idx));
                    return;
                }
                case PsToken.Roll:
                {
                    // Rotate the top n elements by j positions toward the top.
                    double j = Trunc(st.Get(--st.Sp));
                    double n = Trunc(st.Get(--st.Sp));
                    if (n > 1 && j != 0)
                    {
                        double mod = ((j % n) + n) % n;
                        if (mod != 0 && n <= PostScriptStack.Capacity * 2.0)
                        {
                            int ni = (int)n;
                            int bas = st.Sp - ni;
                            // stack.slice(base, sp): a negative start counts from the end of the 100-slot array.
                            int start = bas < 0 ? Math.Max(PostScriptStack.Capacity + bas, 0) : bas;
                            int sliceLen = Math.Max(Math.Min(st.Sp, PostScriptStack.Capacity) - start, 0);
                            var sub = new double[sliceLen];
                            var subIsBool = new byte[sliceLen];
                            for (int k = 0; k < sliceLen; k++)
                            {
                                sub[k] = stack[start + k];
                                subIsBool[k] = st.IsBool[start + k];
                            }
                            int m = (int)mod;
                            for (int k = 0; k < ni; k++)
                            {
                                int from = (k - m + ni) % ni;
                                st.Set(bas + k, from < sliceLen ? sub[from] : double.NaN);
                                st.SetBool(bas + k, from < sliceLen ? subIsBool[from] : (byte)0);
                            }
                        }
                    }
                    return;
                }
            }
            // Clear the flag for numeric results.
            st.SetBool(st.Sp - 1, 0);
        }

        private static void ExecBlock(PostScriptStack st, System.Collections.Generic.List<PsNode> instructions)
        {
            for (int i = 0; i < instructions.Count; i++)
            {
                PsNode instr = instructions[i];
                switch (instr.Type)
                {
                    case PsNodeType.Number:
                        st.Push(((PsNumber)instr).Value);
                        break;
                    case PsNodeType.Operator:
                        ExecOp(st, ((PsOperator)instr).Op);
                        break;
                    case PsNodeType.If:
                        if (st.Get(--st.Sp) != 0) ExecBlock(st, ((PsIf)instr).Then.Instructions);
                        break;
                    case PsNodeType.IfElse:
                    {
                        var ie = (PsIfElse)instr;
                        ExecBlock(st, st.Get(--st.Sp) != 0 ? ie.Then.Instructions : ie.Otherwise.Instructions);
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Builds the evaluator of a parsed program. <paramref name="domain"/> and <paramref name="range"/> are flat
        /// [min0, max0, ...] arrays. Inputs are not clamped to the domain (as in pdf.js); outputs are clamped to the range.
        /// </summary>
        public static PdfFunctionEvaluator Build(PsProgram program, double[] domain, double[] range)
        {
            int nIn = domain.Length >> 1;
            int nOut = range.Length >> 1;
            System.Collections.Generic.List<PsNode> instructions = program.Body.Instructions;
            return delegate(double[] src, int srcOffset, double[] dest, int destOffset)
            {
                PostScriptStack st = _stack ?? (_stack = new PostScriptStack());
                st.Sp = 0;
                for (int i = 0; i < nIn; i++)
                {
                    int si = srcOffset + i;
                    st.Push((uint)si < (uint)src.Length ? src[si] : double.NaN);
                }
                ExecBlock(st, instructions);
                // Outputs: first at the bottom, last at the top.
                int bas = st.Sp - nOut;
                for (int i = 0; i < nOut; i++)
                {
                    double v = bas + i >= 0 ? st.Get(bas + i) : 0;
                    dest[destOffset + i] = JsMath.Min(JsMath.Max(v, range[i * 2]), range[i * 2 + 1]);
                }
            };
        }

        /// <summary>Parses and builds a Type 4 function (pdf.js <c>buildPostScriptJsFunction</c>, interpreter path).</summary>
        public static PdfFunctionEvaluator Build(string source, double[] domain, double[] range)
        {
            return Build(PostScriptParser.ParseFunction(source), domain, range);
        }
    }
}
