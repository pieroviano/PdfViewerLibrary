// Ported from pdf.js src/core/evaluator.js (StateManager, TextState, EvalState) (PDF.js, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// pdf.js clones EvalState with Object.create(this) (prototype inheritance); here the clone copies the fields and
// shares the path buffer and bounding box unless a new path is requested, which is the same observable behaviour.
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Fonts;

namespace PdfViewerLibrary.Engine.Evaluator
{
    /// <summary>What the <see cref="StateManager"/> keeps: a state with a current transformation matrix.</summary>
    internal abstract class EvaluatorState
    {
        /// <summary>The current transformation matrix (a Float32Array at first, then a plain array in pdf.js).</summary>
        public double[] Ctm = (double[])EvalUtil.IdentityMatrix.Clone();

        public abstract EvaluatorState CloneState();
    }

    /// <summary>The state of getTextContent.</summary>
    internal sealed class TextState : EvaluatorState
    {
        public double FontSize;
        public string LoadedName;
        public IPdfFont Font;
        public TranslatedFont TranslatedFont;
        public double[] FontMatrix = EvalUtil.FontIdentityMatrix;
        public float[] TextMatrix = ToFloats(EvalUtil.IdentityMatrix);
        public float[] TextLineMatrix = ToFloats(EvalUtil.IdentityMatrix);
        public double CharSpacing;
        public double WordSpacing;
        public double Leading;
        public double TextHScale = 1;
        public double TextRise;

        private static float[] ToFloats(double[] m)
        {
            var r = new float[m.Length];
            for (int i = 0; i < m.Length; i++)
            {
                r[i] = (float)m[i];
            }
            return r;
        }

        public void SetTextMatrix(float[] matrix)
        {
            System.Array.Copy(matrix, TextMatrix, 6);
        }

        public void SetTextLineMatrix(float[] matrix)
        {
            System.Array.Copy(matrix, TextLineMatrix, 6);
        }

        public void SetTextLineMatrix(double[] matrix)
        {
            for (int i = 0; i < 6; i++)
            {
                TextLineMatrix[i] = (float)matrix[i];
            }
        }

        public void TranslateTextMatrix(double x, double y)
        {
            float[] m = TextMatrix;
            double e = m[0] * x + m[2] * y + m[4];
            double f = m[1] * x + m[3] * y + m[5];
            m[4] = (float)e;
            m[5] = (float)f;
        }

        public void TranslateTextLineMatrix(double x, double y)
        {
            float[] m = TextLineMatrix;
            double e = m[0] * x + m[2] * y + m[4];
            double f = m[1] * x + m[3] * y + m[5];
            m[4] = (float)e;
            m[5] = (float)f;
        }

        public override EvaluatorState CloneState()
        {
            var clone = (TextState)MemberwiseClone();
            clone.TextMatrix = (float[])TextMatrix.Clone();
            clone.TextLineMatrix = (float[])TextLineMatrix.Clone();
            return clone;
        }
    }

    /// <summary>The state of getOperatorList.</summary>
    internal sealed class EvalState : EvaluatorState
    {
        public IPdfFont Font;
        public TranslatedFont TranslatedFont;
        public int TextRenderingMode = Evaluator.TextRenderingMode.Fill;

        private ColorSpace _fillColorSpace = ColorSpaceUtils.Gray;
        private ColorSpace _strokeColorSpace = ColorSpaceUtils.Gray;

        public ColorSpace PatternFillColorSpace;
        public ColorSpace PatternStrokeColorSpace;

        // Path stuff.
        public double CurrentPointX;
        public double CurrentPointY;
        public float[] PathMinMax = EvalUtil.NewF32BBoxInit();
        public List<double> PathBuffer = new List<double>();

        public ColorSpace FillColorSpace
        {
            get { return _fillColorSpace; }
            set { _fillColorSpace = PatternFillColorSpace = value; }
        }

        public ColorSpace StrokeColorSpace
        {
            get { return _strokeColorSpace; }
            set { _strokeColorSpace = PatternStrokeColorSpace = value; }
        }

        public EvalState Clone(bool newPath = false)
        {
            var clone = (EvalState)MemberwiseClone();
            if (newPath)
            {
                clone.PathBuffer = new List<double>();
                clone.PathMinMax = EvalUtil.NewF32BBoxInit();
            }
            return clone;
        }

        public override EvaluatorState CloneState()
        {
            return Clone();
        }
    }

    internal sealed class StateManager
    {
        public StateManager(EvaluatorState initialState)
        {
            State = initialState;
            StateStack = new List<EvaluatorState>();
        }

        public EvaluatorState State;
        public readonly List<EvaluatorState> StateStack;

        public EvalState EvalState
        {
            get { return (EvalState)State; }
        }

        public TextState TextState
        {
            get { return (TextState)State; }
        }

        public void Save()
        {
            EvaluatorState old = State;
            StateStack.Add(State);
            State = old.CloneState();
        }

        public void Restore()
        {
            if (StateStack.Count > 0)
            {
                EvaluatorState prev = StateStack[StateStack.Count - 1];
                StateStack.RemoveAt(StateStack.Count - 1);
                State = prev;
            }
        }

        public void Transform(IList<object> args)
        {
            var m = new double[6];
            for (int i = 0; i < 6; i++)
            {
                m[i] = Core.PdfNumber.ToDouble(args[i]);
            }
            State.Ctm = EvalUtil.Transform(State.Ctm, m);
        }
    }
}
