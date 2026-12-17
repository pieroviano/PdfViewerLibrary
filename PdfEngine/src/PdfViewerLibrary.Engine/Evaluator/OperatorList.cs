// Ported from pdf.js src/core/operator_list.js (OperatorList, CheckedOperatorList, QueueOptimizer, NullOptimizer and
// the addState rules) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0.
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// What is kept: fnArray/argsArray, addOp, addImageOps, addDependency, addOpList, getIR (as FnArray/ArgsArray) and the
// QueueOptimizer with all its rules (inline image groups, image mask groups and repeats, image repeats, show text
// groups, save/transform/constructPath/restore folding).
//
// What is left out: the worker message streaming (the stream sink, flush with transfers, chunking by weight, ready,
// the intent flags) and the OffscreenCanvas ImageBitmap path of the inline image group (the RGBA ImageData path is
// always used).
//
// Argument conventions (pdf.js arrays become object[]): numbers are boxed double (constructPath's operator is a boxed
// int); paintImageXObject args[0] is the object id string; paintImageMaskXObject and paintInlineImageXObject args[0] is
// an ImageMaskData / ImageData; constructPath args are { int op, object[] { float[] buffer }, float[] minMax or null }.
// Float32Array stores are made explicit with (float) casts.
using System;
using System.Collections.Generic;
using System.Globalization;
using PdfViewerLibrary.Engine.Images;
using PdfViewerLibrary.Engine.Shading;

namespace PdfViewerLibrary.Engine.Evaluator
{
    /// <summary>One image of a <see cref="Ops.PaintInlineImageXObjectGroup"/> atlas: where it sits in the packed image.</summary>
    public sealed class InlineImageGroupItem
    {
        /// <summary>The 6 entries of the transform that preceded the image.</summary>
        public object[] Transform { get; set; }

        public int X { get; set; }
        public int Y { get; set; }
        public int W { get; set; }
        public int H { get; set; }
    }

    /// <summary>One entry of the list a <see cref="Ops.PaintImageMaskXObjectGroup"/> operation carries.</summary>
    public sealed class ImageMaskGroupItem
    {
        public byte[] Data { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool Interpolate { get; set; }

        /// <summary>pdf.js copies the evaluator's use counter of the mask; <see cref="ImageMaskData"/> has none, so it is 0.</summary>
        public int Count { get; set; }

        public object[] Transform { get; set; }
    }

    internal sealed class OptimizerContext
    {
        public int ICurr;
        public List<int> FnArray;
        public List<object[]> ArgsArray;
    }

    internal sealed class OptimizerMatch
    {
        public Func<OptimizerContext, bool> CheckFn;
        public Func<OptimizerContext, int, bool> IterateFn;
        public Func<OptimizerContext, int, int> ProcessFn;
    }

    internal sealed class OptimizerState
    {
        public readonly Dictionary<int, OptimizerState> Children = new Dictionary<int, OptimizerState>();

        /// <summary>Set on the last state of a pattern (pdf.js: the object, as opposed to the intermediate array).</summary>
        public OptimizerMatch Match;
    }

    /// <summary>pdf.js <c>NullOptimizer</c>: appends without optimizing.</summary>
    internal class NullOptimizer
    {
        protected readonly OperatorList Queue;

        public NullOptimizer(OperatorList queue)
        {
            Queue = queue;
        }

        protected virtual void Optimize()
        {
        }

        public void Push(int fn, object[] args)
        {
            Queue.FnArray.Add(fn);
            Queue.ArgsArray.Add(args);
            Optimize();
        }

        public virtual void Flush()
        {
        }

        public virtual void Reset()
        {
        }
    }

    /// <summary>pdf.js <c>QueueOptimizer</c>: folds recognised operator sequences while they are appended.</summary>
    internal sealed class QueueOptimizer : NullOptimizer
    {
        private static readonly OptimizerState InitialState = BuildInitialState();

        private OptimizerState _state;
        private OptimizerMatch _match;
        private int _lastProcessed;
        private readonly OptimizerContext _context;

        public QueueOptimizer(OperatorList queue)
            : base(queue)
        {
            _context = new OptimizerContext { ICurr = 0, FnArray = queue.FnArray, ArgsArray = queue.ArgsArray };
        }

        protected override void Optimize()
        {
            List<int> fnArray = Queue.FnArray;
            int i = _lastProcessed;
            int ii = fnArray.Count;
            OptimizerState state = _state;
            OptimizerMatch match = _match;
            if (state == null && match == null && i + 1 == ii && !InitialState.Children.ContainsKey(fnArray[i]))
            {
                // Last item is not optimizable.
                _lastProcessed = ii;
                return;
            }

            OptimizerContext context = _context;
            while (i < ii)
            {
                if (match != null)
                {
                    if (match.IterateFn(context, i))
                    {
                        i++;
                        continue;
                    }
                    i = match.ProcessFn(context, i + 1);
                    ii = fnArray.Count;
                    match = null;
                    state = null;
                    if (i >= ii)
                    {
                        break;
                    }
                }
                OptimizerState next;
                if (!(state ?? InitialState).Children.TryGetValue(fnArray[i], out next))
                {
                    next = null;
                }
                state = next;
                if (state == null || state.Match == null)
                {
                    i++;
                    continue;
                }
                context.ICurr = i;
                i++;
                if (state.Match.CheckFn != null && !state.Match.CheckFn(context))
                {
                    state = null;
                    continue;
                }
                match = state.Match;
                state = null;
            }
            _state = state;
            _match = match;
            _lastProcessed = i;
        }

        public override void Flush()
        {
            while (_match != null)
            {
                int length = Queue.FnArray.Count;
                _lastProcessed = _match.ProcessFn(_context, length);
                _match = null;
                _state = null;
                Optimize();
            }
        }

        public override void Reset()
        {
            _state = null;
            _match = null;
            _lastProcessed = 0;
        }

        private static double Num(object[] args, int i)
        {
            return Convert.ToDouble(args[i], CultureInfo.InvariantCulture);
        }

        private static void Splice(OptimizerContext c, int start, int deleteCount, int fn, object[] args)
        {
            c.FnArray.RemoveRange(start, deleteCount);
            c.ArgsArray.RemoveRange(start, deleteCount);
            c.FnArray.Insert(start, fn);
            c.ArgsArray.Insert(start, args);
        }

        private static void AddState(OptimizerState parent, int[] pattern, Func<OptimizerContext, bool> checkFn,
            Func<OptimizerContext, int, bool> iterateFn, Func<OptimizerContext, int, int> processFn)
        {
            OptimizerState state = parent;
            for (int i = 0; i < pattern.Length - 1; i++)
            {
                OptimizerState child;
                if (!state.Children.TryGetValue(pattern[i], out child))
                {
                    child = new OptimizerState();
                    state.Children[pattern[i]] = child;
                }
                state = child;
            }
            OptimizerState last = new OptimizerState();
            last.Match = new OptimizerMatch { CheckFn = checkFn, IterateFn = iterateFn, ProcessFn = processFn };
            state.Children[pattern[pattern.Length - 1]] = last;
        }

        private static OptimizerState BuildInitialState()
        {
            OptimizerState initial = new OptimizerState();
            AddState(initial, new[] { Ops.Save, Ops.Transform, Ops.PaintInlineImageXObject, Ops.Restore }, null,
                IterateInlineImageGroup, FoundInlineImageGroup);
            AddState(initial, new[] { Ops.Save, Ops.Transform, Ops.PaintImageMaskXObject, Ops.Restore }, null,
                IterateImageMaskGroup, FoundImageMaskGroup);
            AddState(initial, new[] { Ops.Save, Ops.Transform, Ops.PaintImageXObject, Ops.Restore }, CheckImageGroup,
                IterateImageGroup, FoundImageGroup);
            AddState(initial, new[] { Ops.BeginText, Ops.SetFont, Ops.SetTextMatrix, Ops.ShowText, Ops.EndText }, null,
                IterateShowTextGroup, FoundShowTextGroup);
            AddState(initial, new[] { Ops.Save, Ops.Transform, Ops.ConstructPath, Ops.Restore }, CheckConstructPath,
                (c, i) => false, FoundConstructPath);
            return initial;
        }

        private static bool IterateQuartet(OptimizerContext context, int i, int third)
        {
            List<int> fnArray = context.FnArray;
            int iFirstSave = context.ICurr - 3;
            switch ((i - iFirstSave) % 4)
            {
                case 0:
                    return fnArray[i] == Ops.Save;
                case 1:
                    return fnArray[i] == Ops.Transform;
                case 2:
                    return fnArray[i] == third;
                default:
                    return fnArray[i] == Ops.Restore;
            }
        }

        // (save, transform, paintInlineImageXObject, restore)+ -> paintInlineImageXObjectGroup
        private static bool IterateInlineImageGroup(OptimizerContext context, int i)
        {
            return IterateQuartet(context, i, Ops.PaintInlineImageXObject);
        }

        private static int FoundInlineImageGroup(OptimizerContext context, int i)
        {
            const int MinImages = 10;
            const int MaxImages = 200;
            const int MaxWidth = 1000;
            const int ImagePadding = 1;

            List<object[]> argsArray = context.ArgsArray;
            int curr = context.ICurr;
            int iFirstSave = curr - 3;
            int iFirstTransform = curr - 2;
            int iFirstPIIXO = curr - 1;

            int count = Math.Min((i - iFirstSave) / 4, MaxImages);
            if (count < MinImages)
            {
                return i - ((i - iFirstSave) % 4);
            }

            // Heights of those images are assumed tiny (~1 pixel): pack as many as possible by lines.
            int maxX = 0;
            List<InlineImageGroupItem> map = new List<InlineImageGroupItem>();
            int maxLineHeight = 0;
            int currentX = ImagePadding;
            int currentY = ImagePadding;
            for (int q = 0; q < count; q++)
            {
                object[] transform = argsArray[iFirstTransform + (q << 2)];
                ImageData img = (ImageData)argsArray[iFirstPIIXO + (q << 2)][0];
                if (currentX + img.Width > MaxWidth)
                {
                    maxX = Math.Max(maxX, currentX);
                    currentY += maxLineHeight + 2 * ImagePadding;
                    currentX = 0;
                    maxLineHeight = 0;
                }
                map.Add(new InlineImageGroupItem { Transform = transform, X = currentX, Y = currentY, W = img.Width, H = img.Height });
                currentX += img.Width + 2 * ImagePadding;
                maxLineHeight = Math.Max(maxLineHeight, img.Height);
            }
            int imgWidth = Math.Max(maxX, currentX) + ImagePadding;
            int imgHeight = currentY + maxLineHeight + ImagePadding;
            byte[] imgData = new byte[imgWidth * imgHeight * 4];
            int imgRowSize = imgWidth << 2;
            for (int q = 0; q < count; q++)
            {
                byte[] data = ((ImageData)argsArray[iFirstPIIXO + (q << 2)][0]).Data;
                InlineImageGroupItem m = map[q];
                int rowSize = m.W << 2;
                int dataOffset = 0;
                int offset = (m.X + m.Y * imgWidth) << 2;
                // Copy the image by lines and extend the border pixels into the padding.
                Copy(data, 0, imgData, offset - imgRowSize, rowSize);
                for (int k = 0, kk = m.H; k < kk; k++)
                {
                    Copy(data, dataOffset, imgData, offset, rowSize);
                    dataOffset += rowSize;
                    offset += imgRowSize;
                }
                Copy(data, dataOffset - rowSize, imgData, offset, rowSize);
                // pdf.js runs this loop on the source array (an upstream slip: the offsets are atlas offsets). The
                // intent, extending the left/right border pixel by one, is applied to the atlas here.
                while (offset >= 0)
                {
                    CopyPixel(imgData, offset, offset - 4);
                    CopyPixel(imgData, offset + rowSize - 4, offset + rowSize);
                    offset -= imgRowSize;
                }
            }

            ImageData atlas = new ImageData { Width = imgWidth, Height = imgHeight, Kind = ImageKind.Rgba32Bpp, Data = imgData };
            Splice(context, iFirstSave, count * 4, Ops.PaintInlineImageXObjectGroup, new object[] { atlas, map });
            return iFirstSave + 1;
        }

        // Copy with the clamping of TypedArray.set(subarray()).
        private static void Copy(byte[] src, int srcOffset, byte[] dst, int dstOffset, int length)
        {
            for (int k = 0; k < length; k++)
            {
                int s = srcOffset + k;
                int d = dstOffset + k;
                if (s < 0 || s >= src.Length || d < 0 || d >= dst.Length)
                {
                    continue;
                }
                dst[d] = src[s];
            }
        }

        private static void CopyPixel(byte[] a, int from, int to)
        {
            if (from < 0 || to < 0 || from + 3 >= a.Length || to + 3 >= a.Length)
            {
                return;
            }
            a[to] = a[from];
            a[to + 1] = a[from + 1];
            a[to + 2] = a[from + 2];
            a[to + 3] = a[from + 3];
        }

        // (save, transform, paintImageMaskXObject, restore)+ -> paintImageMaskXObjectGroup / paintImageMaskXObjectRepeat
        private static bool IterateImageMaskGroup(OptimizerContext context, int i)
        {
            return IterateQuartet(context, i, Ops.PaintImageMaskXObject);
        }

        private static int FoundImageMaskGroup(OptimizerContext context, int i)
        {
            const int MinImages = 10;
            const int MaxImages = 100;
            const int MaxSameImages = 1000;

            List<object[]> argsArray = context.ArgsArray;
            int curr = context.ICurr;
            int iFirstSave = curr - 3;
            int iFirstTransform = curr - 2;
            int iFirstPIMXO = curr - 1;

            // i is the index of the first op past the last valid quartet.
            int count = (i - iFirstSave) / 4;
            if (count < MinImages)
            {
                return i - ((i - iFirstSave) % 4);
            }

            bool isSameImage = false;
            int iTransform;
            object[] transformArgs;
            object firstPIMXOArg0 = argsArray[iFirstPIMXO][0];
            double t0 = Num(argsArray[iFirstTransform], 0);
            double t1 = Num(argsArray[iFirstTransform], 1);
            double t2 = Num(argsArray[iFirstTransform], 2);
            double t3 = Num(argsArray[iFirstTransform], 3);

            if (t1 == t2)
            {
                isSameImage = true;
                iTransform = iFirstTransform + 4;
                int iPIMXO = iFirstPIMXO + 4;
                for (int q = 1; q < count; q++, iTransform += 4, iPIMXO += 4)
                {
                    transformArgs = argsArray[iTransform];
                    if (!ReferenceEquals(argsArray[iPIMXO][0], firstPIMXOArg0)
                        || Num(transformArgs, 0) != t0 || Num(transformArgs, 1) != t1
                        || Num(transformArgs, 2) != t2 || Num(transformArgs, 3) != t3)
                    {
                        if (q < MinImages)
                        {
                            isSameImage = false;
                        }
                        else
                        {
                            count = q;
                        }
                        break;
                    }
                }
            }

            if (isSameImage)
            {
                count = Math.Min(count, MaxSameImages);
                float[] positions = new float[count * 2];
                iTransform = iFirstTransform;
                for (int q = 0; q < count; q++, iTransform += 4)
                {
                    transformArgs = argsArray[iTransform];
                    positions[q << 1] = (float)Num(transformArgs, 4);
                    positions[(q << 1) + 1] = (float)Num(transformArgs, 5);
                }
                Splice(context, iFirstSave, count * 4, Ops.PaintImageMaskXObjectRepeat,
                    new object[] { firstPIMXOArg0, t0, t1, t2, t3, positions });
            }
            else
            {
                count = Math.Min(count, MaxImages);
                List<ImageMaskGroupItem> images = new List<ImageMaskGroupItem>();
                for (int q = 0; q < count; q++)
                {
                    transformArgs = argsArray[iFirstTransform + (q << 2)];
                    ImageMaskData mask = (ImageMaskData)argsArray[iFirstPIMXO + (q << 2)][0];
                    images.Add(new ImageMaskGroupItem
                    {
                        Data = mask.Data,
                        Width = mask.Width,
                        Height = mask.Height,
                        Interpolate = mask.Interpolate,
                        Count = 0,
                        Transform = transformArgs,
                    });
                }
                Splice(context, iFirstSave, count * 4, Ops.PaintImageMaskXObjectGroup, new object[] { images });
            }
            return iFirstSave + 1;
        }

        // (save, transform, paintImageXObject, restore)+ -> paintImageXObjectRepeat
        private static bool CheckImageGroup(OptimizerContext context)
        {
            object[] t = context.ArgsArray[context.ICurr - 2];
            return Num(t, 1) == 0 && Num(t, 2) == 0;
        }

        private static bool IterateImageGroup(OptimizerContext context, int i)
        {
            List<int> fnArray = context.FnArray;
            List<object[]> argsArray = context.ArgsArray;
            int iFirstSave = context.ICurr - 3;
            switch ((i - iFirstSave) % 4)
            {
                case 0:
                    return fnArray[i] == Ops.Save;
                case 1:
                {
                    if (fnArray[i] != Ops.Transform)
                    {
                        return false;
                    }
                    object[] first = argsArray[context.ICurr - 2];
                    object[] cur = argsArray[i];
                    return Num(cur, 0) == Num(first, 0) && Num(cur, 1) == 0 && Num(cur, 2) == 0 && Num(cur, 3) == Num(first, 3);
                }
                case 2:
                    if (fnArray[i] != Ops.PaintImageXObject)
                    {
                        return false;
                    }
                    return Equals(argsArray[i][0], argsArray[context.ICurr - 1][0]);
                default:
                    return fnArray[i] == Ops.Restore;
            }
        }

        private static int FoundImageGroup(OptimizerContext context, int i)
        {
            const int MinImages = 3;
            const int MaxImages = 1000;

            List<object[]> argsArray = context.ArgsArray;
            int curr = context.ICurr;
            int iFirstSave = curr - 3;
            int iFirstTransform = curr - 2;
            int iFirstPIXO = curr - 1;
            object firstPIXOArg0 = argsArray[iFirstPIXO][0];
            double firstTransformArg0 = Num(argsArray[iFirstTransform], 0);
            double firstTransformArg3 = Num(argsArray[iFirstTransform], 3);

            int count = Math.Min((i - iFirstSave) / 4, MaxImages);
            if (count < MinImages)
            {
                return i - ((i - iFirstSave) % 4);
            }

            float[] positions = new float[count * 2];
            int iTransform = iFirstTransform;
            for (int q = 0; q < count; q++, iTransform += 4)
            {
                object[] transformArgs = argsArray[iTransform];
                positions[q << 1] = (float)Num(transformArgs, 4);
                positions[(q << 1) + 1] = (float)Num(transformArgs, 5);
            }

            Splice(context, iFirstSave, count * 4, Ops.PaintImageXObjectRepeat,
                new object[] { firstPIXOArg0, firstTransformArg0, firstTransformArg3, positions });
            return iFirstSave + 1;
        }

        // (beginText, setFont, setTextMatrix, showText, endText)+ -> beginText, setFont, (setTextMatrix, showText)+, endText
        private static bool IterateShowTextGroup(OptimizerContext context, int i)
        {
            List<int> fnArray = context.FnArray;
            List<object[]> argsArray = context.ArgsArray;
            int iFirstSave = context.ICurr - 4;
            switch ((i - iFirstSave) % 5)
            {
                case 0:
                    return fnArray[i] == Ops.BeginText;
                case 1:
                    return fnArray[i] == Ops.SetFont;
                case 2:
                    return fnArray[i] == Ops.SetTextMatrix;
                case 3:
                {
                    if (fnArray[i] != Ops.ShowText)
                    {
                        return false;
                    }
                    object[] first = argsArray[context.ICurr - 3];
                    return Equals(argsArray[i][0], first[0]) && Equals(argsArray[i][1], first[1]);
                }
                default:
                    return fnArray[i] == Ops.EndText;
            }
        }

        private static int FoundShowTextGroup(OptimizerContext context, int i)
        {
            const int MinChars = 3;
            const int MaxChars = 1000;

            List<int> fnArray = context.FnArray;
            List<object[]> argsArray = context.ArgsArray;
            int curr = context.ICurr;
            int iFirstBeginText = curr - 4;
            int iFirstSetFont = curr - 3;
            int iFirstSetTextMatrix = curr - 2;
            int iFirstShowText = curr - 1;
            int iFirstEndText = curr;
            object firstSetFontArg0 = argsArray[iFirstSetFont][0];
            object firstSetFontArg1 = argsArray[iFirstSetFont][1];

            int count = Math.Min((i - iFirstBeginText) / 5, MaxChars);
            if (count < MinChars)
            {
                return i - ((i - iFirstBeginText) % 5);
            }

            // Include a preceding (<something>, setFont, setTextMatrix, showText, endText) quintet with the same font.
            int iFirst = iFirstBeginText;
            if (iFirstBeginText >= 4
                && fnArray[iFirstBeginText - 4] == fnArray[iFirstSetFont]
                && fnArray[iFirstBeginText - 3] == fnArray[iFirstSetTextMatrix]
                && fnArray[iFirstBeginText - 2] == fnArray[iFirstShowText]
                && fnArray[iFirstBeginText - 1] == fnArray[iFirstEndText]
                && Equals(argsArray[iFirstBeginText - 4][0], firstSetFontArg0)
                && Equals(argsArray[iFirstBeginText - 4][1], firstSetFontArg1))
            {
                count++;
                iFirst -= 5;
            }

            // Remove (endText, beginText, setFont) trios.
            int iEndText = iFirst + 4;
            for (int q = 1; q < count; q++)
            {
                fnArray.RemoveRange(iEndText, 3);
                argsArray.RemoveRange(iEndText, 3);
                iEndText += 2;
            }
            return iEndText + 1;
        }

        // (save, transform, constructPath, restore) -> constructPath
        private static bool CheckConstructPath(OptimizerContext context)
        {
            object[] constructArgs = context.ArgsArray[context.ICurr - 1];
            int op = Convert.ToInt32(constructArgs[0], CultureInfo.InvariantCulture);
            // When stroking the transform has to be applied to the line width too: only an identity scale may be folded.
            if (op != Ops.Stroke && op != Ops.CloseStroke && op != Ops.FillStroke && op != Ops.EoFillStroke
                && op != Ops.CloseFillStroke && op != Ops.CloseEOFillStroke)
            {
                return true;
            }
            object[] t = context.ArgsArray[context.ICurr - 2];
            return Num(t, 0) == 1 && Num(t, 1) == 0 && Num(t, 2) == 0 && Num(t, 3) == 1;
        }

        private static int FoundConstructPath(OptimizerContext context, int i)
        {
            int curr = context.ICurr;
            int iFirstSave = curr - 3;
            object[] args = context.ArgsArray[curr - 1];
            object[] ta = context.ArgsArray[curr - 2];
            double[] transform = new double[6];
            for (int k = 0; k < 6; k++)
            {
                transform[k] = Num(ta, k);
            }
            float[] buffer = (float[])((object[])args[1])[0];
            float[] minMax = args.Length > 2 ? args[2] as float[] : null;

            if (minMax != null)
            {
                double[] newBBox = ShadingUtil.NewBboxInit();
                ShadingUtil.AxialAlignedBoundingBox(new double[] { minMax[0], minMax[1], minMax[2], minMax[3] }, transform, newBBox);
                for (int k = 0; k < 4; k++)
                {
                    minMax[k] = (float)newBBox[k];
                }
                for (int k = 0, kk = buffer.Length; k < kk;)
                {
                    switch ((int)buffer[k++])
                    {
                        case DrawOps.MoveTo:
                        case DrawOps.LineTo:
                            ShadingUtil.ApplyTransform(buffer, transform, k);
                            k += 2;
                            break;
                        case DrawOps.CurveTo:
                            ApplyTransformToBezier(buffer, transform, k);
                            k += 6;
                            break;
                    }
                }
            }

            Splice(context, iFirstSave, 4, Ops.ConstructPath, args);
            return iFirstSave + 1;
        }

        private static void ApplyTransformToBezier(float[] p, double[] m, int pos)
        {
            for (int i = 0; i < 6; i += 2)
            {
                double pI = p[pos + i];
                double pI1 = p[pos + i + 1];
                p[pos + i] = (float)(pI * m[0] + pI1 * m[2] + m[4]);
                p[pos + i + 1] = (float)(pI * m[1] + pI1 * m[3] + m[5]);
            }
        }
    }

    /// <summary>The list of operations of a page, form or pattern (pdf.js <c>OperatorList</c>).</summary>
    public class OperatorList
    {
        private readonly NullOptimizer _optimizer;

        /// <summary>An operator list that does not optimize (pdf.js without a stream sink).</summary>
        public OperatorList()
            : this(false)
        {
        }

        /// <summary>With <paramref name="optimize"/> the QueueOptimizer folds operator sequences while ops are added.</summary>
        public OperatorList(bool optimize)
        {
            FnArray = new List<int>();
            ArgsArray = new List<object[]>();
            Dependencies = new HashSet<string>();
            _optimizer = optimize ? new QueueOptimizer(this) : new NullOptimizer(this);
        }

        /// <summary>The operation codes (<see cref="Ops"/>).</summary>
        public List<int> FnArray { get; private set; }

        /// <summary>The arguments of each operation; null for an operation without arguments.</summary>
        public List<object[]> ArgsArray { get; private set; }

        public HashSet<string> Dependencies { get; private set; }

        /// <summary>The number of operations currently in the list.</summary>
        public int Length { get { return ArgsArray.Count; } }

        /// <summary>
        /// The number of operations added so far, counted before the optimizer folds any (pdf.js <c>weight</c>; this
        /// port never flushes chunks, so it only grows).
        /// </summary>
        public int TotalLength { get; private set; }

        public virtual void AddOp(int fn, object[] args)
        {
            _optimizer.Push(fn, args);
            TotalLength++;
        }

        public void AddOp(int fn)
        {
            AddOp(fn, null);
        }

        public void AddImageOps(int fn, object[] args, object optionalContent, bool hasMask)
        {
            if (hasMask)
            {
                AddOp(Ops.Save);
                AddOp(Ops.SetGState, new object[] { new object[] { new object[] { "SMask", false } } });
            }
            if (optionalContent != null)
            {
                AddOp(Ops.BeginMarkedContentProps, new object[] { "OC", optionalContent });
            }
            AddOp(fn, args);
            if (optionalContent != null)
            {
                AddOp(Ops.EndMarkedContent, new object[0]);
            }
            if (hasMask)
            {
                AddOp(Ops.Restore);
            }
        }

        public void AddDependency(string dependency)
        {
            if (!Dependencies.Add(dependency))
            {
                return;
            }
            AddOp(Ops.Dependency, new object[] { dependency });
        }

        public void AddDependencies(IEnumerable<string> dependencies)
        {
            foreach (string dependency in dependencies)
            {
                AddDependency(dependency);
            }
        }

        public void AddOpList(OperatorList opList)
        {
            if (opList == null)
            {
                return;
            }
            foreach (string dependency in opList.Dependencies)
            {
                Dependencies.Add(dependency);
            }
            for (int i = 0, ii = opList.Length; i < ii; i++)
            {
                AddOp(opList.FnArray[i], opList.ArgsArray[i]);
            }
        }

        /// <summary>Completes a pending optimization (what pdf.js does at the start of flush). Call once the list is complete.</summary>
        public void Flush()
        {
            _optimizer.Flush();
        }
    }

    /// <summary>What a beginGroup argument tells about the isolation of a nested group (added to the contract: pdf.js passes a groupOptions object, not an operator list).</summary>
    public interface IIsolationInfo
    {
        bool NeedsIsolation { get; }
        bool HasSoftMask { get; }
    }

    /// <summary>
    /// An OperatorList that records whether the group or pattern needs isolation (a non-default blend mode or a soft
    /// mask) and whether it uses a soft mask (pdf.js <c>CheckedOperatorList</c>).
    /// </summary>
    public sealed class CheckedOperatorList : OperatorList, IIsolationInfo
    {
        public CheckedOperatorList()
        {
        }

        public CheckedOperatorList(bool optimize)
            : base(optimize)
        {
        }

        public bool NeedsIsolation { get; set; }
        public bool HasSoftMask { get; set; }

        /// <summary>
        /// The setGState args are { object[] of object[] { key, value } }; the beginGroup args[0] is a
        /// <see cref="CheckedOperatorList"/>.
        /// </summary>
        public override void AddOp(int fn, object[] args)
        {
            if (!NeedsIsolation || !HasSoftMask)
            {
                if (fn == Ops.BeginGroup)
                {
                    IIsolationInfo group = args[0] as IIsolationInfo;
                    if (group != null)
                    {
                        NeedsIsolation |= group.NeedsIsolation;
                        HasSoftMask |= group.HasSoftMask;
                    }
                }
                else if (fn == Ops.SetGState)
                {
                    foreach (object entry in (object[])args[0])
                    {
                        object[] kv = (object[])entry;
                        string key = kv[0] as string;
                        object val = kv[1];
                        if (key == "BM" && !"source-over".Equals(val))
                        {
                            NeedsIsolation = true;
                        }
                        else if (key == "SMask" && !(val is bool && !(bool)val))
                        {
                            NeedsIsolation = true;
                            HasSoftMask = true;
                        }
                    }
                }
            }
            base.AddOp(fn, args);
        }
    }
}
