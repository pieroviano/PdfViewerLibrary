// Ported from pdf.js src/core/xml_parser.js (XMLParserBase, SimpleDOMNode, SimpleXMLParser), src/core/dataset_reader.js
// (DatasetXMLParser, DatasetReader), src/core/core_utils.js (parseXFAPath) and src/core/document.js (_xfaStreams,
// xfaDatasets) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Left out: SimpleDOMNode.dump (serialisation) and nextSibling, the XFA template/config/connectionSet/localeSet
// streams and the XFA layout engine.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;

namespace PdfViewerLibrary.Engine.Forms
{
    /// <summary>A node of the lenient XML tree pdf.js reads XFA datasets with.</summary>
    internal sealed class SimpleDomNode
    {
        public SimpleDomNode(string nodeName, string nodeValue)
        {
            NodeName = nodeName;
            NodeValue = nodeValue;
        }

        public string NodeName { get; private set; }

        public string NodeValue { get; private set; }

        /// <summary>The children of an element; null for a text node.</summary>
        public List<SimpleDomNode> ChildNodes { get; set; }

        public SimpleDomNode ParentNode { get; set; }

        public SimpleDomNode FirstChild { get { return ChildNodes != null && ChildNodes.Count > 0 ? ChildNodes[0] : null; } }

        public string TextContent
        {
            get
            {
                if (ChildNodes == null) return NodeValue ?? string.Empty;
                var sb = new StringBuilder();
                foreach (SimpleDomNode child in ChildNodes) sb.Append(child.TextContent);
                return sb.ToString();
            }
        }

        public IList<SimpleDomNode> Children { get { return ChildNodes ?? new List<SimpleDomNode>(); } }

        /// <summary>The node of path foo.bar[nnn] (the nnn-th node named bar under a node named foo), or null.</summary>
        public SimpleDomNode SearchNode(IList<XfaPathComponent> paths, int pos)
        {
            if (pos >= paths.Count) return this;

            XfaPathComponent component = paths[pos];
            if (component.Name.StartsWith("#", StringComparison.Ordinal) && pos < paths.Count - 1)
            {
                // A class (#subform) is no concept of datasets elements.
                return SearchNode(paths, pos + 1);
            }
            var stack = new List<KeyValuePair<SimpleDomNode, int>>();
            SimpleDomNode node = this;

            while (true)
            {
                if (component.Name == node.NodeName)
                {
                    if (component.Pos == 0)
                    {
                        SimpleDomNode res = node.SearchNode(paths, pos + 1);
                        if (res != null) return res;
                    }
                    else if (stack.Count == 0)
                    {
                        return null;
                    }
                    else
                    {
                        SimpleDomNode parent = stack[stack.Count - 1].Key;
                        stack.RemoveAt(stack.Count - 1);
                        int siblingPos = 0;
                        foreach (SimpleDomNode child in parent.ChildNodes)
                        {
                            if (component.Name == child.NodeName)
                            {
                                if (siblingPos == component.Pos) return child.SearchNode(paths, pos + 1);
                                siblingPos++;
                            }
                        }
                        // The correct sibling is not there: take the first node found.
                        return node.SearchNode(paths, pos + 1);
                    }
                }

                if (node.ChildNodes != null && node.ChildNodes.Count > 0)
                {
                    stack.Add(new KeyValuePair<SimpleDomNode, int>(node, 0));
                    node = node.ChildNodes[0];
                }
                else if (stack.Count == 0)
                {
                    return null;
                }
                else
                {
                    while (stack.Count != 0)
                    {
                        KeyValuePair<SimpleDomNode, int> top = stack[stack.Count - 1];
                        stack.RemoveAt(stack.Count - 1);
                        int newPos = top.Value + 1;
                        if (newPos < top.Key.ChildNodes.Count)
                        {
                            stack.Add(new KeyValuePair<SimpleDomNode, int>(top.Key, newPos));
                            node = top.Key.ChildNodes[newPos];
                            break;
                        }
                    }
                    if (stack.Count == 0) return null;
                }
            }
        }
    }

    /// <summary>One component of an XFA path: a name and the position among the siblings of that name.</summary>
    internal struct XfaPathComponent
    {
        public string Name;
        public int Pos;
    }

    internal enum XmlParserErrorCode
    {
        NoError = 0,
        UnterminatedCdata = -2,
        UnterminatedXmlDeclaration = -3,
        UnterminatedDoctypeDeclaration = -4,
        UnterminatedComment = -5,
        MalformedElement = -6,
        UnterminatedElement = -9,
    }

    /// <summary>
    /// The lenient XML parser of pdf.js (XMLParserBase + SimpleXMLParser): no validation, entities resolved, one tree.
    /// </summary>
    internal class SimpleXmlParser
    {
        private static readonly Regex EntityRegex = new Regex("&(?:#x([^;&]+)|#([^;&]+)|([^;&]+));", RegexOptions.CultureInvariant);

        private List<SimpleDomNode> _currentFragment;
        private List<List<SimpleDomNode>> _stack;
        private XmlParserErrorCode _errorCode;

        /// <summary>The error of the last parse (NoError when it succeeded).</summary>
        internal XmlParserErrorCode ErrorCode { get { return _errorCode; } }

        /// <summary>The root element, or null when the text has none or is malformed.</summary>
        public SimpleDomNode ParseFromString(string data)
        {
            _currentFragment = new List<SimpleDomNode>();
            _stack = new List<List<SimpleDomNode>>();
            _errorCode = XmlParserErrorCode.NoError;

            ParseXml(data);

            if (_errorCode != XmlParserErrorCode.NoError) return null;
            return _currentFragment.Count > 0 ? _currentFragment[0] : null;
        }

        private static bool IsWhitespace(string s, int index)
        {
            char ch = s[index];
            return ch == ' ' || ch == '\n' || ch == '\r' || ch == '\t';
        }

        private static int At(string s, int index)
        {
            return index >= 0 && index < s.Length ? s[index] : -1;
        }

        // JavaScript substring: the indices are clamped to the string.
        private static string Sub(string s, int start, int end)
        {
            start = Math.Max(0, Math.Min(start, s.Length));
            end = Math.Max(0, Math.Min(end, s.Length));
            if (start > end)
            {
                int t = start;
                start = end;
                end = t;
            }
            return s.Substring(start, end - start);
        }

        // JavaScript parseInt on a string of digits (any radix 10 or 16): NaN when it has no digit.
        private static double ParseInt(string s, int radix)
        {
            int i = 0;
            while (i < s.Length && (char.IsWhiteSpace(s[i]) || s[i] == '\uFEFF')) i++;
            bool negative = false;
            if (i < s.Length && (s[i] == '+' || s[i] == '-'))
            {
                negative = s[i] == '-';
                i++;
            }
            if (radix == 16 && i + 1 < s.Length && s[i] == '0' && (s[i + 1] == 'x' || s[i + 1] == 'X')) i += 2;
            double value = 0;
            int digits = 0;
            for (; i < s.Length; i++)
            {
                int d = s[i] >= '0' && s[i] <= '9' ? s[i] - '0'
                    : s[i] >= 'a' && s[i] <= 'f' ? s[i] - 'a' + 10
                    : s[i] >= 'A' && s[i] <= 'F' ? s[i] - 'A' + 10 : -1;
                if (d < 0 || d >= radix) break;
                value = value * radix + d;
                digits++;
            }
            if (digits == 0) return double.NaN;
            return negative ? -value : value;
        }

        private string ResolveEntities(string s)
        {
            return EntityRegex.Replace(s, delegate(Match m)
            {
                string hex = m.Groups[1].Value, dec = m.Groups[2].Value, entity = m.Groups[3].Value;
                if (hex.Length > 0 || dec.Length > 0)
                {
                    double code = hex.Length > 0 ? ParseInt(hex, 16) : ParseInt(dec, 10);
                    // An out-of-range or unparsable code point is kept as-is.
                    if (!(code >= 0 && code <= 0x10ffff)) return m.Value;
                    int cp = (int)code;
                    if (cp >= 0xD800 && cp <= 0xDFFF) return ((char)cp).ToString();
                    return char.ConvertFromUtf32(cp);
                }
                switch (entity)
                {
                    case "lt": return "<";
                    case "gt": return ">";
                    case "amp": return "&";
                    case "quot": return "\"";
                    case "apos": return "'";
                }
                return OnResolveEntity(entity);
            });
        }

        private sealed class Content
        {
            public string Name;
            public int Parsed;
            public List<KeyValuePair<string, string>> Attributes = new List<KeyValuePair<string, string>>();
        }

        private Content ParseContent(string s, int start)
        {
            var content = new Content();
            int pos = start;

            while (pos < s.Length && !IsWhitespace(s, pos) && s[pos] != '>' && s[pos] != '/') ++pos;
            content.Name = s.Substring(start, pos - start);
            while (pos < s.Length && IsWhitespace(s, pos)) ++pos;
            while (pos < s.Length && s[pos] != '>' && s[pos] != '/' && s[pos] != '?')
            {
                while (pos < s.Length && IsWhitespace(s, pos)) ++pos;
                var attrName = new StringBuilder();
                while (pos < s.Length && !IsWhitespace(s, pos) && s[pos] != '=')
                {
                    attrName.Append(s[pos]);
                    ++pos;
                }
                while (pos < s.Length && IsWhitespace(s, pos)) ++pos;
                if (At(s, pos) != '=') return null;
                ++pos;
                while (pos < s.Length && IsWhitespace(s, pos)) ++pos;
                int attrEndChar = At(s, pos);
                if (attrEndChar != '"' && attrEndChar != '\'') return null;
                int attrEndIndex = s.IndexOf((char)attrEndChar, ++pos);
                if (attrEndIndex < 0) return null;
                string attrValue = s.Substring(pos, attrEndIndex - pos);
                content.Attributes.Add(new KeyValuePair<string, string>(attrName.ToString(), ResolveEntities(attrValue)));
                pos = attrEndIndex + 1;
                while (pos < s.Length && IsWhitespace(s, pos)) ++pos;
            }
            content.Parsed = pos - start;
            return content;
        }

        private static void ParseProcessingInstruction(string s, int start, out int parsed)
        {
            int pos = start;
            while (pos < s.Length && !IsWhitespace(s, pos) && s[pos] != '>' && s[pos] != '?' && s[pos] != '/') ++pos;
            while (pos < s.Length && IsWhitespace(s, pos)) ++pos;
            while (pos < s.Length && (s[pos] != '?' || At(s, pos + 1) != '>')) ++pos;
            parsed = pos - start;
        }

        private void ParseXml(string s)
        {
            int i = 0;
            while (i < s.Length)
            {
                char ch = s[i];
                int j = i;
                if (ch == '<')
                {
                    ++j;
                    int ch2 = At(s, j);
                    int q;
                    if (ch2 == '/')
                    {
                        ++j;
                        q = s.IndexOf('>', Math.Min(j, s.Length));
                        if (q < 0)
                        {
                            OnError(XmlParserErrorCode.UnterminatedElement);
                            return;
                        }
                        OnEndElement(s.Substring(j, q - j));
                        j = q + 1;
                    }
                    else if (ch2 == '?')
                    {
                        ++j;
                        int parsed;
                        ParseProcessingInstruction(s, j, out parsed);
                        if (Sub(s, j + parsed, j + parsed + 2) != "?>")
                        {
                            OnError(XmlParserErrorCode.UnterminatedXmlDeclaration);
                            return;
                        }
                        j += parsed + 2;
                    }
                    else if (ch2 == '!')
                    {
                        if (Sub(s, j + 1, j + 3) == "--")
                        {
                            q = s.IndexOf("-->", Math.Min(j + 3, s.Length), StringComparison.Ordinal);
                            if (q < 0)
                            {
                                OnError(XmlParserErrorCode.UnterminatedComment);
                                return;
                            }
                            j = q + 3;
                        }
                        else if (Sub(s, j + 1, j + 8) == "[CDATA[")
                        {
                            q = s.IndexOf("]]>", Math.Min(j + 8, s.Length), StringComparison.Ordinal);
                            if (q < 0)
                            {
                                OnError(XmlParserErrorCode.UnterminatedCdata);
                                return;
                            }
                            OnCdata(s.Substring(j + 8, q - (j + 8)));
                            j = q + 3;
                        }
                        else if (Sub(s, j + 1, j + 8) == "DOCTYPE")
                        {
                            int q2 = s.IndexOf('[', Math.Min(j + 8, s.Length));
                            bool complexDoctype = false;
                            q = s.IndexOf('>', Math.Min(j + 8, s.Length));
                            if (q < 0)
                            {
                                OnError(XmlParserErrorCode.UnterminatedDoctypeDeclaration);
                                return;
                            }
                            if (q2 > 0 && q > q2)
                            {
                                q = s.IndexOf("]>", Math.Min(j + 8, s.Length), StringComparison.Ordinal);
                                if (q < 0)
                                {
                                    OnError(XmlParserErrorCode.UnterminatedDoctypeDeclaration);
                                    return;
                                }
                                complexDoctype = true;
                            }
                            j = q + (complexDoctype ? 2 : 1);
                        }
                        else
                        {
                            OnError(XmlParserErrorCode.MalformedElement);
                            return;
                        }
                    }
                    else
                    {
                        Content content = ParseContent(s, Math.Min(j, s.Length));
                        if (content == null)
                        {
                            OnError(XmlParserErrorCode.MalformedElement);
                            return;
                        }
                        bool isClosed = false;
                        if (Sub(s, j + content.Parsed, j + content.Parsed + 2) == "/>") isClosed = true;
                        else if (Sub(s, j + content.Parsed, j + content.Parsed + 1) != ">")
                        {
                            OnError(XmlParserErrorCode.UnterminatedElement);
                            return;
                        }
                        OnBeginElement(content.Name, isClosed);
                        j += content.Parsed + (isClosed ? 2 : 1);
                    }
                }
                else
                {
                    while (j < s.Length && s[j] != '<') j++;
                    OnText(ResolveEntities(s.Substring(i, j - i)));
                }
                i = j;
            }
        }

        protected virtual string OnResolveEntity(string name)
        {
            return "&" + name + ";";
        }

        private void OnText(string text)
        {
            bool whitespace = true;
            for (int i = 0; i < text.Length; i++)
            {
                if (!IsWhitespace(text, i))
                {
                    whitespace = false;
                    break;
                }
            }
            if (whitespace) return;
            _currentFragment.Add(new SimpleDomNode("#text", text));
        }

        private void OnCdata(string text)
        {
            _currentFragment.Add(new SimpleDomNode("#text", text));
        }

        private void OnBeginElement(string name, bool isEmpty)
        {
            var node = new SimpleDomNode(name, null) { ChildNodes = new List<SimpleDomNode>() };
            _currentFragment.Add(node);
            if (isEmpty) return;
            _stack.Add(_currentFragment);
            _currentFragment = node.ChildNodes;
        }

        /// <summary>Closes the current element and returns it (null when there is none).</summary>
        protected virtual SimpleDomNode OnEndElement(string name)
        {
            if (_stack.Count > 0)
            {
                _currentFragment = _stack[_stack.Count - 1];
                _stack.RemoveAt(_stack.Count - 1);
            }
            else
            {
                _currentFragment = new List<SimpleDomNode>();
            }
            if (_currentFragment.Count == 0) return null;
            SimpleDomNode last = _currentFragment[_currentFragment.Count - 1];
            // A text node has no children to iterate: pdf.js throws a TypeError here.
            if (last.ChildNodes == null) throw new InvalidOperationException("The element to close is not an element.");
            foreach (SimpleDomNode child in last.ChildNodes) child.ParentNode = last;
            return last;
        }

        private void OnError(XmlParserErrorCode code)
        {
            _errorCode = code;
        }
    }

    /// <summary>pdf.js DatasetXMLParser: parses only up to the end of the xfa:datasets element.</summary>
    internal sealed class DatasetXmlParser : SimpleXmlParser
    {
        private sealed class AbortException : Exception
        {
        }

        public SimpleDomNode Node { get; private set; }

        protected override SimpleDomNode OnEndElement(string name)
        {
            SimpleDomNode node = base.OnEndElement(name);
            if (node != null && name == "xfa:datasets")
            {
                Node = node;
                // Nothing else is needed: stop the parser.
                throw new AbortException();
            }
            return node;
        }

        public void ParseUntilDatasets(string data)
        {
            try
            {
                ParseFromString(data);
            }
            catch (AbortException)
            {
            }
        }
    }

    /// <summary>The values of the XFA datasets (pdf.js DatasetReader), found by field path.</summary>
    public sealed class XfaDatasets
    {
        private readonly SimpleDomNode _node;

        private XfaDatasets(SimpleDomNode node)
        {
            _node = node;
        }

        /// <summary>Reads the text of a /datasets stream (<paramref name="isXdp"/> false) or of the whole xdp packet.</summary>
        internal static XfaDatasets Read(string text, bool isXdp)
        {
            if (!isXdp)
            {
                SimpleDomNode root = new SimpleXmlParser().ParseFromString(text);
                // pdf.js reads documentElement of undefined here: the caller treats it as "no datasets".
                if (root == null) throw new FormatException("The datasets are not valid XML.");
                return new XfaDatasets(root);
            }
            var parser = new DatasetXmlParser();
            try
            {
                parser.ParseUntilDatasets(text);
            }
            catch (Exception)
            {
                // Errors of the parser leave the node unset.
            }
            return new XfaDatasets(parser.Node);
        }

        internal static List<XfaPathComponent> ParseXfaPath(string path)
        {
            var result = new List<XfaPathComponent>();
            foreach (string component in path.Split('.'))
            {
                Match m = Regex.Match(component, @"^(.+)\[(\d+)\]\z");
                var c = new XfaPathComponent { Name = component, Pos = 0 };
                if (m.Success)
                {
                    c.Name = m.Groups[1].Value;
                    long pos;
                    c.Pos = long.TryParse(m.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out pos) && pos < int.MaxValue ? (int)pos : int.MaxValue;
                }
                result.Add(c);
            }
            return result;
        }

        private static string DecodeString(string str)
        {
            try
            {
                return PdfStringUtils.StringToUtf8String(str);
            }
            catch (FormatException)
            {
                PdfLog.Warn("UTF-8 decoding failed: \"URI malformed\".");
                return str;
            }
        }

        /// <summary>The value at <paramref name="path"/>: a string, or a list of strings for a multi-value node ("" when there is none).</summary>
        public object GetValue(string path)
        {
            if (_node == null || string.IsNullOrEmpty(path)) return string.Empty;
            SimpleDomNode node = _node.SearchNode(ParseXfaPath(path), 0);
            if (node == null) return string.Empty;

            SimpleDomNode first = node.FirstChild;
            if (first != null && first.NodeName == "value")
            {
                var values = new List<object>();
                foreach (SimpleDomNode child in node.Children) values.Add(DecodeString(child.TextContent));
                return values;
            }
            return DecodeString(node.TextContent);
        }

        /// <summary>pdf.js Document.xfaDatasets: the datasets of the form's /XFA entry, or null.</summary>
        internal static XfaDatasets FromAcroForm(Dict acroForm, IXRef xref)
        {
            object xfa = acroForm.Get("XFA");
            BaseStream datasets = null, xdp = null;
            var stream = xfa as BaseStream;
            var list = xfa as List<object>;
            if (stream != null && !stream.IsEmpty)
            {
                xdp = stream;
            }
            else if (list != null && list.Count > 0)
            {
                for (int i = 0, ii = list.Count; i < ii; i += 2)
                {
                    string name;
                    if (i == 0) name = "xdp:xdp";
                    else if (i == ii - 2) name = "/xdp:xdp";
                    else name = list[i] as string;
                    if (name != "xdp:xdp" && name != "datasets") continue;
                    var data = (i + 1 < ii ? xref.FetchIfRef(list[i + 1]) : null) as BaseStream;
                    if (data == null || data.IsEmpty) continue;
                    if (name == "xdp:xdp") xdp = data;
                    else datasets = data;
                }
            }
            else
            {
                return null;
            }

            for (int k = 0; k < 2; k++)
            {
                BaseStream s = k == 0 ? datasets : xdp;
                if (s == null) continue;
                try
                {
                    string text = PdfStringUtils.StringToUtf8String(s.GetString());
                    return Read(text, k == 1);
                }
                catch (Exception)
                {
                    PdfLog.Warn("XFA - Invalid utf-8 string.");
                    break;
                }
            }
            return null;
        }
    }
}
