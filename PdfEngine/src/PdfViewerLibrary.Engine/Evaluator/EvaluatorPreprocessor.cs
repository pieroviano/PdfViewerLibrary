// Ported from pdf.js src/core/evaluator.js (EvaluatorPreprocessor) (PDF.js, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Reads operators and their operands from a content stream. Numeric operands are returned as boxed double.
// The args array is always a new list (the "reuse one array" mode of pdf.js is an allocation optimisation only).
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Evaluator
{
    internal sealed class OpSpec
    {
        public OpSpec(int id, int numArgs, bool variableArgs)
        {
            Id = id;
            NumArgs = numArgs;
            VariableArgs = variableArgs;
        }

        public int Id;
        public int NumArgs;
        public bool VariableArgs;
    }

    internal sealed class EvaluatorPreprocessor
    {
        public const int MaxInvalidPathOps = 10;

        private static Dictionary<string, OpSpec> _opMap;
        private static Dictionary<string, KnownCommand> _knownCommands;

        private static void Add(Dictionary<string, OpSpec> map, string cmd, int id, int numArgs, bool variableArgs = false)
        {
            map[cmd] = new OpSpec(id, numArgs, variableArgs);
        }

        /// <summary>Properties of each command: with variable args [0, numArgs] are expected, else exactly numArgs.</summary>
        public static Dictionary<string, OpSpec> OpMap
        {
            get
            {
                if (_opMap != null)
                {
                    return _opMap;
                }
                var m = new Dictionary<string, OpSpec>();
                // Graphic state
                Add(m, "w", Ops.SetLineWidth, 1);
                Add(m, "J", Ops.SetLineCap, 1);
                Add(m, "j", Ops.SetLineJoin, 1);
                Add(m, "M", Ops.SetMiterLimit, 1);
                Add(m, "d", Ops.SetDash, 2);
                Add(m, "ri", Ops.SetRenderingIntent, 1);
                Add(m, "i", Ops.SetFlatness, 1);
                Add(m, "gs", Ops.SetGState, 1);
                Add(m, "q", Ops.Save, 0);
                Add(m, "Q", Ops.Restore, 0);
                Add(m, "cm", Ops.Transform, 6);

                // Path
                Add(m, "m", Ops.MoveTo, 2);
                Add(m, "l", Ops.LineTo, 2);
                Add(m, "c", Ops.CurveTo, 6);
                Add(m, "v", Ops.CurveTo2, 4);
                Add(m, "y", Ops.CurveTo3, 4);
                Add(m, "h", Ops.ClosePath, 0);
                Add(m, "re", Ops.Rectangle, 4);
                Add(m, "S", Ops.Stroke, 0);
                Add(m, "s", Ops.CloseStroke, 0);
                Add(m, "f", Ops.Fill, 0);
                Add(m, "F", Ops.Fill, 0);
                Add(m, "f*", Ops.EoFill, 0);
                Add(m, "B", Ops.FillStroke, 0);
                Add(m, "B*", Ops.EoFillStroke, 0);
                Add(m, "b", Ops.CloseFillStroke, 0);
                Add(m, "b*", Ops.CloseEOFillStroke, 0);
                Add(m, "n", Ops.EndPath, 0);

                // Clipping
                Add(m, "W", Ops.Clip, 0);
                Add(m, "W*", Ops.EoClip, 0);

                // Text
                Add(m, "BT", Ops.BeginText, 0);
                Add(m, "ET", Ops.EndText, 0);
                Add(m, "Tc", Ops.SetCharSpacing, 1);
                Add(m, "Tw", Ops.SetWordSpacing, 1);
                Add(m, "Tz", Ops.SetHScale, 1);
                Add(m, "TL", Ops.SetLeading, 1);
                Add(m, "Tf", Ops.SetFont, 2);
                Add(m, "Tr", Ops.SetTextRenderingMode, 1);
                Add(m, "Ts", Ops.SetTextRise, 1);
                Add(m, "Td", Ops.MoveText, 2);
                Add(m, "TD", Ops.SetLeadingMoveText, 2);
                Add(m, "Tm", Ops.SetTextMatrix, 6);
                Add(m, "T*", Ops.NextLine, 0);
                Add(m, "Tj", Ops.ShowText, 1);
                Add(m, "TJ", Ops.ShowSpacedText, 1);
                Add(m, "'", Ops.NextLineShowText, 1);
                Add(m, "\"", Ops.NextLineSetSpacingShowText, 3);

                // Type3 fonts
                Add(m, "d0", Ops.SetCharWidth, 2);
                Add(m, "d1", Ops.SetCharWidthAndBounds, 6);

                // Color
                Add(m, "CS", Ops.SetStrokeColorSpace, 1);
                Add(m, "cs", Ops.SetFillColorSpace, 1);
                Add(m, "SC", Ops.SetStrokeColor, 4, true);
                Add(m, "SCN", Ops.SetStrokeColorN, 33, true);
                Add(m, "sc", Ops.SetFillColor, 4, true);
                Add(m, "scn", Ops.SetFillColorN, 33, true);
                Add(m, "G", Ops.SetStrokeGray, 1);
                Add(m, "g", Ops.SetFillGray, 1);
                Add(m, "RG", Ops.SetStrokeRGBColor, 3);
                Add(m, "rg", Ops.SetFillRGBColor, 3);
                Add(m, "K", Ops.SetStrokeCMYKColor, 4);
                Add(m, "k", Ops.SetFillCMYKColor, 4);

                // Shading
                Add(m, "sh", Ops.ShadingFill, 1);

                // Images
                Add(m, "BI", Ops.BeginInlineImage, 0);
                Add(m, "ID", Ops.BeginImageData, 0);
                Add(m, "EI", Ops.EndInlineImage, 1);

                // XObjects
                Add(m, "Do", Ops.PaintXObject, 1);
                Add(m, "MP", Ops.MarkPoint, 1);
                Add(m, "DP", Ops.MarkPointProps, 2);
                Add(m, "BMC", Ops.BeginMarkedContent, 1);
                Add(m, "BDC", Ops.BeginMarkedContentProps, 2);
                Add(m, "EMC", Ops.EndMarkedContent, 0);

                // Compatibility
                Add(m, "BX", Ops.BeginCompat, 0);
                Add(m, "EX", Ops.EndCompat, 0);

                // (reserved partial commands for the lexer)
                foreach (string partial in new[] { "BM", "BD", "true", "fa", "fal", "fals", "false", "nu", "nul", "null" })
                {
                    m[partial] = null;
                }

                _opMap = m;
                return m;
            }
        }

        /// <summary>The opMap as the lexer's known commands (the reserved partial commands have a null entry).</summary>
        public static Dictionary<string, KnownCommand> KnownCommands
        {
            get
            {
                if (_knownCommands != null)
                {
                    return _knownCommands;
                }
                var k = new Dictionary<string, KnownCommand>();
                foreach (KeyValuePair<string, OpSpec> kv in OpMap)
                {
                    k[kv.Key] = kv.Value == null ? null : new KnownCommand(kv.Value.NumArgs, kv.Value.VariableArgs);
                }
                _knownCommands = k;
                return k;
            }
        }

        private readonly Parser _parser;
        private readonly List<object> _nonProcessedArgs = new List<object>();
        private bool _isPathOp;
        private int _numInvalidPathOps;

        public EvaluatorPreprocessor(BaseStream stream, IXRef xref, StateManager stateManager)
        {
            _parser = new Parser(new Lexer(stream, KnownCommands), xref);
            StateManager = stateManager;
        }

        public StateManager StateManager { get; private set; }

        /// <summary>The operator read by the last successful <see cref="Read"/>.</summary>
        public int Fn { get; private set; }

        /// <summary>Its operands (null without operands).</summary>
        public List<object> Args { get; private set; }

        public int SavedStatesDepth
        {
            get { return StateManager.StateStack.Count; }
        }

        /// <summary>Reads the next operation into <see cref="Fn"/> and <see cref="Args"/>; false at the end of the stream.</summary>
        public bool Read()
        {
            List<object> args = null;
            while (true)
            {
                object obj = _parser.GetObj();
                var cmdObj = obj as Cmd;
                if (cmdObj != null)
                {
                    string cmd = cmdObj.Value;
                    // Check that the command is valid.
                    OpSpec opSpec;
                    if (!OpMap.TryGetValue(cmd, out opSpec) || opSpec == null)
                    {
                        PdfLog.Warn("Unknown command \"" + cmd + "\".");
                        continue;
                    }

                    int fn = opSpec.Id;
                    int numArgs = opSpec.NumArgs;
                    int argsLength = args != null ? args.Count : 0;

                    // If the *previous* command wasn't a path operator, reset the heuristic used with incomplete path
                    // operators below (fixes issue14917.pdf).
                    if (!_isPathOp)
                    {
                        _numInvalidPathOps = 0;
                    }
                    _isPathOp = fn >= Ops.MoveTo && fn <= Ops.EndPath;

                    if (!opSpec.VariableArgs)
                    {
                        // Postscript commands can be nested, e.g. /F2 /GS2 gs 5.711 Tf
                        if (argsLength != numArgs)
                        {
                            List<object> nonProcessedArgs = _nonProcessedArgs;
                            while (argsLength > numArgs)
                            {
                                nonProcessedArgs.Add(args[0]);
                                args.RemoveAt(0);
                                argsLength--;
                            }
                            while (argsLength < numArgs && nonProcessedArgs.Count != 0)
                            {
                                if (args == null)
                                {
                                    args = new List<object>();
                                }
                                args.Insert(0, nonProcessedArgs[nonProcessedArgs.Count - 1]);
                                nonProcessedArgs.RemoveAt(nonProcessedArgs.Count - 1);
                                argsLength++;
                            }
                        }

                        if (argsLength < numArgs)
                        {
                            string partialMsg = "command " + cmd + ": expected " + numArgs + " args, but received " +
                                argsLength + " args.";

                            // Incomplete path operators, in particular, can result in fairly chaotic rendering
                            // artifacts. Hence the following heuristics is used to error, rather than just warn, once
                            // a number of invalid path operators have been encountered (fixes bug1443140.pdf).
                            if (_isPathOp && ++_numInvalidPathOps > MaxInvalidPathOps)
                            {
                                throw new FormatError("Invalid " + partialMsg);
                            }
                            // If we receive too few arguments, it's not possible to execute the command, hence we skip
                            // the command.
                            PdfLog.Warn("Skipping " + partialMsg);
                            if (args != null)
                            {
                                args.Clear();
                            }
                            continue;
                        }
                    }
                    else if (argsLength > numArgs)
                    {
                        PdfLog.Information("Command " + cmd + ": expected [0, " + numArgs + "] args, but received " +
                            argsLength + " args.");
                    }

                    PreprocessCommand(fn, args);

                    Fn = fn;
                    Args = args;
                    return true;
                }
                if (ReferenceEquals(obj, Primitives.EOF))
                {
                    return false; // no more commands
                }
                // argument
                if (obj != null)
                {
                    if (args == null)
                    {
                        args = new List<object>();
                    }
                    args.Add(PdfNumber.IsNumber(obj) ? (object)PdfNumber.ToDouble(obj) : obj);
                    if (args.Count > 33)
                    {
                        throw new FormatError("Too many arguments");
                    }
                }
            }
        }

        private void PreprocessCommand(int fn, List<object> args)
        {
            switch (fn)
            {
                case Ops.Save:
                    StateManager.Save();
                    break;
                case Ops.Restore:
                    StateManager.Restore();
                    break;
                case Ops.Transform:
                    StateManager.Transform(args);
                    break;
            }
        }
    }
}
