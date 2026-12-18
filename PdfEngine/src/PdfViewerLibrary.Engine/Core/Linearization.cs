// Ported from pdf.js src/core/parser.js (Linearization) (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Core
{
    public sealed class LinearizationInfo
    {
        public int Length { get; set; }
        public List<int> Hints { get; set; }
        public int ObjectNumberFirst { get; set; }
        public int EndFirst { get; set; }
        public int NumPages { get; set; }
        public int MainXRefEntriesOffset { get; set; }
        public int PageFirst { get; set; }
    }

    public static class Linearization
    {
        /// <summary>Returns the linearization info, null when there is no linearization dictionary; throws when it is invalid.</summary>
        public static LinearizationInfo Create(BaseStream stream)
        {
            var parser = new Parser(new Lexer(stream), null);
            object obj1 = parser.GetObj();
            object obj2 = parser.GetObj();
            object obj3 = parser.GetObj();
            var linDict = parser.GetObj() as Dict;
            if (!(PdfNumber.IsInteger(obj1) && PdfNumber.IsInteger(obj2) && Primitives.IsCmd(obj3, "obj") &&
                  linDict != null))
            {
                return null;
            }
            object lin = linDict.Get("Linearized");
            if (!(PdfNumber.IsNumber(lin) && PdfNumber.ToDouble(lin) > 0)) return null;

            int length = GetInt(linDict, "L");
            if (length != stream.Length)
            {
                throw new PdfException("The \"L\" parameter in the linearization dictionary does not equal the stream length.");
            }
            return new LinearizationInfo
            {
                Length = length,
                Hints = GetHints(linDict),
                ObjectNumberFirst = GetInt(linDict, "O"),
                EndFirst = GetInt(linDict, "E"),
                NumPages = GetInt(linDict, "N"),
                MainXRefEntriesOffset = GetInt(linDict, "T"),
                PageFirst = linDict.Has("P") ? GetInt(linDict, "P", true) : 0,
            };
        }

        private static int GetInt(Dict linDict, string name, bool allowZeroValue = false)
        {
            object obj = linDict.Get(name);
            if (PdfNumber.IsInteger(obj))
            {
                int v = PdfNumber.ToInt(obj);
                if (allowZeroValue ? v >= 0 : v > 0) return v;
            }
            throw new PdfException("The \"" + name + "\" parameter in the linearization dictionary is invalid.");
        }

        private static List<int> GetHints(Dict linDict)
        {
            var hints = linDict.Get("H") as List<object>;
            if (hints != null && (hints.Count == 2 || hints.Count == 4))
            {
                var result = new List<int>();
                for (int index = 0; index < hints.Count; index++)
                {
                    object hint = hints[index];
                    if (!(PdfNumber.IsInteger(hint) && PdfNumber.ToInt(hint) > 0))
                    {
                        throw new PdfException("Hint (" + index + ") in the linearization dictionary is invalid.");
                    }
                    result.Add(PdfNumber.ToInt(hint));
                }
                return result;
            }
            throw new PdfException("Hint array in the linearization dictionary is invalid.");
        }
    }
}
