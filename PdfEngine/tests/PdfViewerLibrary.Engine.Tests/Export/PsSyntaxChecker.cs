using System;
using System.Collections.Generic;
using System.Text;

namespace PdfViewerLibrary.Engine.Tests.Export
{
    /// <summary>
    /// A PostScript syntax check for the output of the PostScript writer: tokenises the program (comments, strings, hex strings,
    /// the ASCII85 data of images), balances procedures, arrays, dictionaries and strings, checks that every executable name
    /// is a known operator or was defined with /name ... def, and that save/restore and the DSC page structure are consistent.
    /// </summary>
    internal sealed class PsSyntaxChecker
    {
        // The operators the writer emits (PostScript level 2 and 3).
        private static readonly HashSet<string> KnownOperators = new HashSet<string>
        {
            "save", "restore", "gsave", "grestore", "newpath", "moveto", "lineto", "curveto", "closepath", "fill", "eofill",
            "stroke", "clip", "eoclip", "setrgbcolor", "setcmykcolor", "setlinecap", "setlinejoin", "setlinewidth",
            "setmiterlimit", "setdash", "imagemask", "show", "findfont", "scalefont", "setfont", "concat", "currentmatrix",
            "matrix", "setmatrix", "initmatrix", "load", "def", "dict", "begin", "end", "currentdict", "definefont", "pop",
            "exch", "get", "put", "known", "not", "exec", "bind", "array", "for", "if", "ifelse", "where", "colorimage",
            "filter", "currentfile", "setpagedevice", "showpage", "strokepath", "selectfont", "copy", "dup", "readonly",
            "setcachedevice", "forall", "index", "length", "true", "false", "null", "findresource", "defineresource",
            "setflat", "setgray", "rlineto", "neg", "roll", "astore", "currentcolorspace", "setcolorspace",
        };

        private readonly List<string> _errors = new List<string>();
        private readonly HashSet<string> _defined = new HashSet<string>(StringComparer.Ordinal);

        public IList<string> Errors { get { return _errors; } }

        public int ShowPageCount { get; private set; }

        public int PageComments { get; private set; }

        public int DeclaredPages { get; private set; }

        public int ImageCount { get; private set; }

        public int TokenCount { get; private set; }

        public static PsSyntaxChecker Check(byte[] data)
        {
            PsSyntaxChecker checker = new PsSyntaxChecker();
            checker.Run(Encoding.ASCII.GetString(data));
            return checker;
        }

        private void Run(string text)
        {
            if (!text.StartsWith("%!PS-Adobe-3.0", StringComparison.Ordinal)) _errors.Add("missing %!PS-Adobe-3.0 header");
            if (!text.TrimEnd().EndsWith("%%EOF", StringComparison.Ordinal)) _errors.Add("missing %%EOF");
            int pos = 0;
            Stack<char> nesting = new Stack<char>();
            int saveDepth = 0;
            bool sawEndComments = false;
            string previous = null;
            List<string> pending = new List<string>();
            bool afterCurrentFile = false;
            while (pos < text.Length)
            {
                char c = text[pos];
                if (char.IsWhiteSpace(c))
                {
                    pos++;
                    continue;
                }
                if (c == '%')
                {
                    int end = text.IndexOf('\n', pos);
                    if (end < 0) end = text.Length;
                    string line = text.Substring(pos, end - pos);
                    if (line.StartsWith("%%EndComments", StringComparison.Ordinal)) sawEndComments = true;
                    if (line.StartsWith("%%Pages:", StringComparison.Ordinal)) DeclaredPages = int.Parse(line.Substring(8).Trim());
                    if (line.StartsWith("%%Page:", StringComparison.Ordinal)) PageComments++;
                    pos = end;
                    continue;
                }
                if (c == '(')
                {
                    int depth = 0;
                    int i = pos;
                    for (; i < text.Length; i++)
                    {
                        if (text[i] == '\\') i++;
                        else if (text[i] == '(') depth++;
                        else if (text[i] == ')' && --depth == 0) break;
                    }
                    if (i >= text.Length) _errors.Add("unterminated string at " + pos);
                    pos = i + 1;
                    TokenCount++;
                    continue;
                }
                if (c == '<' && pos + 1 < text.Length && text[pos + 1] == '<')
                {
                    nesting.Push('d');
                    pos += 2;
                    TokenCount++;
                    continue;
                }
                if (c == '>' && pos + 1 < text.Length && text[pos + 1] == '>')
                {
                    if (nesting.Count == 0 || nesting.Pop() != 'd') _errors.Add("unbalanced >> at " + pos);
                    pos += 2;
                    TokenCount++;
                    continue;
                }
                if (c == '<')
                {
                    int end = text.IndexOf('>', pos);
                    if (end < 0) { _errors.Add("unterminated hex string at " + pos); break; }
                    for (int i = pos + 1; i < end; i++)
                    {
                        if (!Uri.IsHexDigit(text[i]) && !char.IsWhiteSpace(text[i])) _errors.Add("bad hex string at " + pos);
                    }
                    pos = end + 1;
                    TokenCount++;
                    continue;
                }
                if (c == '[' || c == '{')
                {
                    nesting.Push(c);
                    pos++;
                    TokenCount++;
                    continue;
                }
                if (c == ']' || c == '}')
                {
                    char open = c == ']' ? '[' : '{';
                    if (nesting.Count == 0 || nesting.Pop() != open) _errors.Add("unbalanced " + c + " at " + pos);
                    pos++;
                    TokenCount++;
                    continue;
                }
                // A name or number: up to a delimiter.
                int start = pos;
                pos++;
                while (pos < text.Length && !char.IsWhiteSpace(text[pos]) && "()<>[]{}/%".IndexOf(text[pos]) < 0) pos++;
                string token = text.Substring(start, pos - start);
                TokenCount++;
                if (token == "/")
                {
                    continue;
                }
                if (token[0] == '/')
                {
                    previous = token;
                    pending.Add(token.Substring(1));
                    continue;
                }
                double number;
                if (double.TryParse(token, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out number))
                {
                    previous = token;
                    continue;
                }
                if (token == "currentfile") afterCurrentFile = true;
                if ((token == "colorimage" || token == "iM" || token == "imagemask") && afterCurrentFile)
                {
                    afterCurrentFile = false;
                    ImageCount++;
                    int dataEnd = text.IndexOf("~>", pos, StringComparison.Ordinal);
                    if (dataEnd < 0) { _errors.Add("image data without ~> at " + pos); break; }
                    pos = dataEnd + 2;
                    previous = token;
                    continue;
                }
                if (token == "def")
                {
                    foreach (string name in pending) _defined.Add(name);
                    pending.Clear();
                }
                if (token == "save") saveDepth++;
                if (token == "restore")
                {
                    if (--saveDepth < 0) _errors.Add("restore without save at " + pos);
                }
                if (token == "showpage")
                {
                    ShowPageCount++;
                    if (saveDepth != 0) _errors.Add("showpage inside save at " + pos);
                }
                if (!KnownOperators.Contains(token) && !_defined.Contains(token))
                {
                    _errors.Add("unknown operator '" + token + "' at " + start);
                }
                previous = token;
            }
            if (nesting.Count != 0) _errors.Add("unclosed " + nesting.Peek());
            if (saveDepth != 0) _errors.Add("unbalanced save/restore: " + saveDepth);
            if (!sawEndComments) _errors.Add("missing %%EndComments");
            if (DeclaredPages != ShowPageCount) _errors.Add("%%Pages " + DeclaredPages + " but " + ShowPageCount + " showpage");
            if (PageComments != ShowPageCount) _errors.Add("%%Page comments " + PageComments + " but " + ShowPageCount + " showpage");
        }
    }
}
