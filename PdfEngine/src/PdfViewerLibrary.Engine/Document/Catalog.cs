// Ported from pdf.js src/core/catalog.js (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
//
// Synchronous port (pdf.js's async fetches become plain calls). Codes against IXRef/Dict only: the catalog
// dictionary and the xref come from the caller. Left out: attachments/GoToE actions, structure-tree
// destinations (/SE), optional content, viewer preferences, JavaScript collection, fonts/caches cleanup,
// the metadata XML parser (the raw stream bytes are exposed instead) and getAllPageDicts (recovery fallback).
using System;
using System.Collections.Generic;
using System.Globalization;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Forms;

namespace PdfViewerLibrary.Engine.Document
{
    /// <summary>The page index is beyond the pages of the page tree (the /Count of the tree claims more pages than it holds).</summary>
    public sealed class PageIndexNotFoundException : PdfException
    {
        public PageIndexNotFoundException(string message) : base(message) { }
    }

    /// <summary>A page dictionary together with the reference it was fetched through (null when inlined).</summary>
    public sealed class PageDictResult
    {
        public PageDictResult(Dict dict, Ref reference)
        {
            Dict = dict;
            Ref = reference;
        }

        public Dict Dict { get; private set; }
        public Ref Ref { get; private set; }
    }

    public sealed class Catalog
    {
        private readonly Dict _catDict;
        private readonly bool _encryptMetadata;
        private readonly string _docBaseUrl;
        private int? _actualNumPages;

        private readonly RefMap<int> _pageKidsCountCache = new RefMap<int>();
        private readonly RefMap<int> _pageIndexCache = new RefMap<int>();

        private Dict _toplevelPagesDict;
        private int? _pagesCount;
        private bool _outlineRead;
        private List<OutlineItem> _outline;
        private Dictionary<string, object> _destinations;
        private bool _pageLabelsRead;
        private string[] _pageLabels;
        private bool _metadataRead;
        private byte[] _metadata;
        private bool _baseUrlRead;
        private string _baseUrl;

        /// <param name="catDict">The document catalog dictionary (pdf.js <c>xref.getCatalogObj()</c>).</param>
        /// <param name="xref">The cross-reference table.</param>
        /// <param name="encryptMetadata">False when the encryption dictionary has /EncryptMetadata false.</param>
        /// <param name="docBaseUrl">Base URL of the document itself, used to resolve relative links (may be null).</param>
        /// <param name="permissions">The /P permission bits of the encryption dictionary, or null when the document is not encrypted.</param>
        public Catalog(Dict catDict, IXRef xref, bool encryptMetadata = true, string docBaseUrl = null, int? permissions = null)
        {
            if (catDict == null) throw new FormatError("Catalog object is not a dictionary.");
            _catDict = catDict;
            Xref = xref;
            _encryptMetadata = encryptMetadata;
            _docBaseUrl = docBaseUrl;
            Permissions = permissions;
            // Validates /Pages up front, like the pdf.js constructor.
            Dict unused = ToplevelPagesDict;
        }

        public IXRef Xref { get; private set; }

        public Dict CatalogDict { get { return _catDict; } }

        /// <summary>The /P permission bits of the encryption dictionary (see <c>PermissionFlag</c>), or null for an unencrypted document.</summary>
        public int? Permissions { get; private set; }

        private readonly object _acroFormSync = new object();
        private bool _acroFormRead;
        private AcroForm _acroForm;

        /// <summary>
        /// The interactive form (/AcroForm of the catalog), created on first use; null when the entry is absent, empty
        /// or not a dictionary (pdf.js Catalog.acroForm).
        /// </summary>
        public AcroForm AcroForm
        {
            get
            {
                lock (_acroFormSync)
                {
                    if (_acroFormRead) return _acroForm;
                    AcroForm form = null;
                    try
                    {
                        var obj = _catDict.Get("AcroForm") as Dict;
                        if (obj != null && obj.Size > 0) form = new AcroForm(this, obj, _catDict.GetRaw("AcroForm") as Ref, Permissions);
                    }
                    catch (MissingDataException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        PdfLog.Information("Cannot fetch AcroForm entry; assuming no forms are present: \"" + ex.Message + "\".");
                    }
                    _acroForm = form;
                    _acroFormRead = true;
                    return form;
                }
            }
        }

        public Dict ToplevelPagesDict
        {
            get
            {
                if (_toplevelPagesDict == null)
                {
                    var pagesObj = _catDict.Get("Pages") as Dict;
                    if (pagesObj == null) throw new FormatError("Invalid top-level pages dictionary.");
                    _toplevelPagesDict = pagesObj;
                }
                return _toplevelPagesDict;
            }
        }

        /// <summary>The raw XML bytes of the /Metadata stream, or null (absent, not a reference, or invalid).</summary>
        public byte[] Metadata
        {
            get
            {
                if (_metadataRead) return _metadata;
                byte[] metadata = null;
                var streamRef = _catDict.GetRaw("Metadata") as Ref;
                if (streamRef != null)
                {
                    try
                    {
                        var stream = Xref.Fetch(streamRef, !_encryptMetadata) as BaseStream;
                        if (stream != null && Primitives.IsDict(stream.Dict, "Metadata")
                            && Primitives.IsName(stream.Dict.Get("Subtype"), "XML"))
                        {
                            metadata = stream.GetBytes();
                        }
                    }
                    catch (MissingDataException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        PdfLog.Information("Skipping invalid Metadata: \"" + ex.Message + "\".");
                    }
                }
                _metadata = metadata;
                _metadataRead = true;
                return metadata;
            }
        }

        public string BaseUrl
        {
            get
            {
                if (_baseUrlRead) return _baseUrl;
                string result = _docBaseUrl;
                var uri = _catDict.Get("URI") as Dict;
                if (uri != null)
                {
                    var bas = uri.Get("Base") as string;
                    if (bas != null)
                    {
                        string absolute = DocumentUtils.CreateValidAbsoluteUrl(bas, null, false, true);
                        if (absolute != null) result = absolute;
                    }
                }
                _baseUrl = result;
                _baseUrlRead = true;
                return result;
            }
        }

        #region Document outline

        /// <summary>The outline (bookmark) tree, or null when absent or unreadable.</summary>
        public List<OutlineItem> DocumentOutline
        {
            get
            {
                if (_outlineRead) return _outline;
                List<OutlineItem> obj = null;
                try
                {
                    obj = ReadDocumentOutline();
                }
                catch (MissingDataException)
                {
                    throw;
                }
                catch (Exception)
                {
                    PdfLog.Warn("Unable to read document outline.");
                }
                _outline = obj;
                _outlineRead = true;
                return obj;
            }
        }

        private List<OutlineItem> ReadDocumentOutline()
        {
            var outlines = _catDict.Get("Outlines") as Dict;
            if (outlines == null) return null;
            object obj = outlines.GetRaw("First");
            if (!(obj is Ref)) return null;

            var rootItems = new List<OutlineItem>();
            var queue = new List<OutlineQueueEntry> { new OutlineQueueEntry(obj, rootItems) };
            // To avoid recursion, keep track of the already processed items.
            var processed = new RefSet();
            processed.Put(obj);

            // Breadth-first, like the queue.shift() loop of pdf.js.
            for (int q = 0; q < queue.Count; q++)
            {
                OutlineQueueEntry entry = queue[q];
                object fetched = Xref.FetchIfRef(entry.Obj);
                if (fetched == null) continue;
                var outlineDict = fetched as Dict;
                if (outlineDict == null) throw new FormatError("Invalid outline item encountered.");
                if (!outlineDict.Has("Title")) PdfLog.Warn("Invalid outline item encountered.");

                var item = new OutlineItem();
                ParseDestDictionary(outlineDict, item, BaseUrl);
                object title = outlineDict.Get("Title");
                object flagsObj = outlineDict.Get("F");
                int flags = PdfNumber.IsNumber(flagsObj) ? ToInt32(PdfNumber.ToDouble(flagsObj)) : 0;
                object count = outlineDict.Get("Count");

                item.Title = title is string ? PdfStringUtils.StringToPdfString((string)title) : "";
                item.Color = ReadOutlineColor(outlineDict.GetArray("C"));
                item.Count = PdfNumber.IsInteger(count) ? (int?)PdfNumber.ToInt(count) : null;
                item.Bold = (flags & 2) != 0;
                item.Italic = (flags & 1) != 0;

                entry.Parent.Add(item);
                obj = outlineDict.GetRaw("First");
                if (obj is Ref && !processed.Has(obj))
                {
                    queue.Add(new OutlineQueueEntry(obj, item.Items));
                    processed.Put(obj);
                }
                obj = outlineDict.GetRaw("Next");
                if (obj is Ref && !processed.Has(obj))
                {
                    queue.Add(new OutlineQueueEntry(obj, entry.Parent));
                    processed.Put(obj);
                }
            }
            return rootItems.Count > 0 ? rootItems : null;
        }

        private sealed class OutlineQueueEntry
        {
            public OutlineQueueEntry(object obj, List<OutlineItem> parent)
            {
                Obj = obj;
                Parent = parent;
            }

            public object Obj { get; private set; }
            public List<OutlineItem> Parent { get; private set; }
        }

        // JS ToInt32 of a number (used for the bit tests on /F and /Flags).
        private static int ToInt32(double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) return 0;
            double t = Math.Truncate(d);
            double m = t % 4294967296.0;
            if (m < 0) m += 4294967296.0;
            return unchecked((int)(uint)m);
        }

        // DeviceRGB through a Uint8ClampedArray: clamp(c * 255), rounded half to even.
        private static byte[] ReadOutlineColor(object color)
        {
            var rgb = new byte[3];
            if (DocumentUtils.IsNumberArray(color, 3))
            {
                var l = (List<object>)color;
                double c0 = PdfNumber.ToDouble(l[0]), c1 = PdfNumber.ToDouble(l[1]), c2 = PdfNumber.ToDouble(l[2]);
                if (c0 != 0 || c1 != 0 || c2 != 0)
                {
                    rgb[0] = ToClamped(c0 * 255);
                    rgb[1] = ToClamped(c1 * 255);
                    rgb[2] = ToClamped(c2 * 255);
                }
            }
            return rgb;
        }

        private static byte ToClamped(double v)
        {
            if (double.IsNaN(v) || v <= 0) return 0;
            if (v >= 255) return 255;
            return (byte)Math.Round(v, MidpointRounding.ToEven);
        }

        #endregion

        #region Pages

        public void SetActualNumPages(int? num)
        {
            _actualNumPages = num;
        }

        public bool HasActualNumPages { get { return _actualNumPages.HasValue; } }

        private int PagesCount
        {
            get
            {
                if (!_pagesCount.HasValue)
                {
                    object obj = ToplevelPagesDict.Get("Count");
                    if (!PdfNumber.IsInteger(obj))
                    {
                        throw new FormatError("Page count in top-level pages dictionary is not an integer.");
                    }
                    _pagesCount = PdfNumber.ToInt(obj);
                }
                return _pagesCount.Value;
            }
        }

        public int NumPages
        {
            get { return _actualNumPages.HasValue ? _actualNumPages.Value : PagesCount; }
        }

        /// <summary>
        /// Finds the page dictionary at <paramref name="pageIndex"/> by walking the /Pages tree, skipping
        /// subtrees by their /Count. Throws <see cref="FormatError"/> on circular references or malformed nodes.
        /// </summary>
        public PageDictResult GetPageDict(int pageIndex)
        {
            var nodesToVisit = new List<object> { ToplevelPagesDict };
            var visitedNodes = new RefSet();

            var pagesRef = _catDict.GetRaw("Pages") as Ref;
            if (pagesRef != null) visitedNodes.Put(pagesRef);
            int currentPageIndex = 0;

            while (nodesToVisit.Count > 0)
            {
                object currentNode = nodesToVisit[nodesToVisit.Count - 1];
                nodesToVisit.RemoveAt(nodesToVisit.Count - 1);

                var nodeRef = currentNode as Ref;
                if (nodeRef != null)
                {
                    // Skip nodes where the page can't be.
                    if (_pageKidsCountCache.Has(nodeRef))
                    {
                        int cached = _pageKidsCountCache.Get(nodeRef);
                        if (cached >= 0 && currentPageIndex + cached <= pageIndex)
                        {
                            currentPageIndex += cached;
                            continue;
                        }
                    }
                    // Prevent circular references in the /Pages tree.
                    if (visitedNodes.Has(nodeRef))
                    {
                        throw new FormatError("Pages tree contains circular reference.");
                    }
                    visitedNodes.Put(nodeRef);

                    object fetched = Xref.Fetch(nodeRef);
                    var obj = fetched as Dict;
                    if (obj != null)
                    {
                        object type = obj.GetRaw("Type");
                        if (type is Ref) type = Xref.Fetch((Ref)type);
                        if (Primitives.IsName(type, "Page") || !obj.Has("Kids"))
                        {
                            if (!_pageKidsCountCache.Has(nodeRef)) _pageKidsCountCache.Put(nodeRef, 1);
                            if (!_pageIndexCache.Has(nodeRef)) _pageIndexCache.Put(nodeRef, currentPageIndex);

                            if (currentPageIndex == pageIndex) return new PageDictResult(obj, nodeRef);
                            currentPageIndex++;
                            continue;
                        }
                    }
                    nodesToVisit.Add(fetched);
                    continue;
                }

                // Must be a child page dictionary.
                var node = currentNode as Dict;
                if (node == null)
                {
                    throw new FormatError("Page dictionary kid reference points to wrong type of object.");
                }
                string objId = node.ObjId;

                object count = node.GetRaw("Count");
                if (count is Ref) count = Xref.Fetch((Ref)count);
                if (PdfNumber.IsInteger(count) && PdfNumber.ToDouble(count) >= 0)
                {
                    int countValue = PdfNumber.ToInt(count);
                    Ref objIdRef = objId != null ? Ref.FromString(objId) : null;
                    if (objIdRef != null && !_pageKidsCountCache.Has(objIdRef))
                    {
                        _pageKidsCountCache.Put(objIdRef, countValue);
                    }
                    if (currentPageIndex + countValue <= pageIndex)
                    {
                        currentPageIndex += countValue;
                        continue;
                    }
                }

                object kidsObj = node.GetRaw("Kids");
                if (kidsObj is Ref) kidsObj = Xref.Fetch((Ref)kidsObj);
                var kids = kidsObj as List<object>;
                if (kids == null)
                {
                    // Corrupt documents may inline Page dicts directly in the Kids array.
                    object type = node.GetRaw("Type");
                    if (type is Ref) type = Xref.Fetch((Ref)type);
                    if (Primitives.IsName(type, "Page") || !node.Has("Kids"))
                    {
                        if (currentPageIndex == pageIndex) return new PageDictResult(node, null);
                        currentPageIndex++;
                        continue;
                    }
                    throw new FormatError("Page dictionary kids object is not an array.");
                }

                // Always check all Kids nodes, so empty nodes further down the tree cannot hide the page.
                for (int last = kids.Count - 1; last >= 0; last--) nodesToVisit.Add(kids[last]);
            }

            throw new PageIndexNotFoundException("Page index " + pageIndex.ToString(CultureInfo.InvariantCulture) + " not found.");
        }

        /// <summary>Zero-based index of the page <paramref name="pageRef"/>, by walking up /Parent links.</summary>
        public int GetPageIndex(Ref pageRef)
        {
            if (_pageIndexCache.Has(pageRef)) return _pageIndexCache.Get(pageRef);

            int total = 0;
            Ref reference = pageRef;
            var visited = new RefSet();
            visited.Put(pageRef);

            while (true)
            {
                object nodeObj = Xref.Fetch(reference);
                if (Primitives.IsRefsEqual(reference, pageRef)
                    && !Primitives.IsDict(nodeObj, "Page")
                    && !(nodeObj is Dict && !((Dict)nodeObj).Has("Type") && ((Dict)nodeObj).Has("Contents")))
                {
                    throw new FormatError("The reference does not point to a /Page dictionary.");
                }
                if (nodeObj == null) break;
                var node = nodeObj as Dict;
                if (node == null) throw new FormatError("Node must be a dictionary.");

                object parentRaw = node.GetRaw("Parent");
                var parentRef = parentRaw as Ref;
                if (parentRef != null)
                {
                    if (visited.Has(parentRef)) throw new FormatError("Pages tree contains circular reference.");
                    visited.Put(parentRef);
                }

                object parentObj = node.Get("Parent");
                if (parentObj == null) break;
                var parent = parentObj as Dict;
                if (parent == null) throw new FormatError("Parent must be a dictionary.");

                object kidsObj = parent.Get("Kids");
                if (kidsObj == null) break;
                var kids = kidsObj as List<object>;
                if (kids == null) throw new FormatError("Kids must be an array.");

                bool found = false;
                foreach (object kidObj in kids)
                {
                    var kid = kidObj as Ref;
                    if (kid == null) throw new FormatError("Kid must be a reference.");
                    if (Primitives.IsRefsEqual(kid, reference))
                    {
                        found = true;
                        break;
                    }
                    var kidDict = Xref.Fetch(kid) as Dict;
                    if (kidDict == null) throw new FormatError("Kid node must be a dictionary.");
                    if (kidDict.Has("Count"))
                    {
                        object c = kidDict.Get("Count");
                        if (PdfNumber.IsInteger(c) && PdfNumber.ToDouble(c) >= 0)
                        {
                            total += PdfNumber.ToInt(c);
                            continue;
                        }
                        throw new FormatError("Count must be a (positive) integer.");
                    }
                    total++; // Page leaf node.
                }
                if (!found) throw new FormatError("Kid reference not found in parent's kids.");
                if (parentRef == null) throw new FormatError("Parent must be a reference.");
                reference = parentRef;
            }

            _pageIndexCache.Put(pageRef, total);
            return total;
        }

        /// <summary>Creates the <see cref="Page"/> at <paramref name="pageIndex"/>.</summary>
        public Page GetPage(int pageIndex)
        {
            PageDictResult r = GetPageDict(pageIndex);
            return new Page(this, r.Dict, r.Ref, pageIndex);
        }

        #endregion

        #region Destinations

        private List<object> ReadDests()
        {
            var names = _catDict.Get("Names") as Dict;
            var rawDests = new List<object>();
            if (names != null && names.Has("Dests")) rawDests.Add(new NameTree(names.GetRaw("Dests"), Xref));
            if (_catDict.Has("Dests")) rawDests.Add(_catDict.Get("Dests")); // Simple destination dictionary.
            return rawDests;
        }

        private static object FetchDest(object dest)
        {
            var d = dest as Dict;
            if (d != null) dest = d.Get("D");
            return DocumentUtils.IsValidExplicitDest(dest) ? dest : null;
        }

        /// <summary>
        /// All named destinations of the /Dests entry and of the /Names /Dests name tree (the tree wins),
        /// keyed by the decoded name.
        /// </summary>
        public Dictionary<string, object> Destinations
        {
            get
            {
                if (_destinations != null) return _destinations;
                var dests = new Dictionary<string, object>();
                foreach (object obj in ReadDests())
                {
                    var tree = obj as NameTree;
                    var dict = obj as Dict;
                    if (tree != null)
                    {
                        foreach (var kv in tree.GetAll())
                        {
                            object dest = FetchDest(kv.Value);
                            var key = kv.Key as string;
                            if (dest != null && key != null)
                            {
                                dests[PdfStringUtils.StringToPdfString(key, true)] = dest;
                            }
                        }
                    }
                    else if (dict != null)
                    {
                        foreach (var kv in dict)
                        {
                            object dest = FetchDest(kv.Value);
                            if (dest != null)
                            {
                                // Always let the NameTree take precedence.
                                string key = PdfStringUtils.StringToPdfString(kv.Key, true);
                                if (!dests.ContainsKey(key)) dests[key] = dest;
                            }
                        }
                    }
                }
                _destinations = dests;
                return dests;
            }
        }

        /// <summary>The explicit destination array named <paramref name="id"/>, or null.</summary>
        public object GetDestination(string id)
        {
            object cached;
            if (_destinations != null) return _destinations.TryGetValue(id, out cached) ? cached : null;

            foreach (object obj in ReadDests())
            {
                var tree = obj as NameTree;
                var dict = obj as Dict;
                object dest = null;
                if (tree != null) dest = FetchDest(tree.Get(id));
                else if (dict != null) dest = FetchDest(dict.Get(id));
                if (dest != null) return dest;
            }

            // Fall back to all destinations: out-of-order name trees and PDFDocEncoding keys.
            return Destinations.TryGetValue(id, out cached) ? cached : null;
        }

        #endregion

        #region Page labels

        /// <summary>The raw /PageLabels number tree entries (page index to label dictionary), or null.</summary>
        public PdfMap RawPageLabels
        {
            get
            {
                object obj = _catDict.GetRaw("PageLabels");
                if (obj == null) return null;
                return new NumberTree(obj, Xref).GetAll();
            }
        }

        /// <summary>One label per page, or null when there are no (valid) page labels.</summary>
        public string[] PageLabels
        {
            get
            {
                if (_pageLabelsRead) return _pageLabels;
                string[] obj = null;
                try
                {
                    obj = ReadPageLabels();
                }
                catch (MissingDataException)
                {
                    throw;
                }
                catch (Exception)
                {
                    PdfLog.Warn("Unable to read page labels.");
                }
                _pageLabels = obj;
                _pageLabelsRead = true;
                return obj;
            }
        }

        private string[] ReadPageLabels()
        {
            PdfMap nums = RawPageLabels;
            if (nums == null) return null;

            int numPages = NumPages;
            var pageLabels = new string[numPages];
            string style = null, prefix = "";
            string currentLabel = "";
            int currentIndex = 1;

            for (int i = 0; i < numPages; i++)
            {
                object labelObj = nums.Get(i);
                if (labelObj != null)
                {
                    var labelDict = labelObj as Dict;
                    if (labelDict == null) throw new FormatError("PageLabel is not a dictionary.");

                    if (labelDict.Has("Type") && !Primitives.IsName(labelDict.Get("Type"), "PageLabel"))
                    {
                        throw new FormatError("Invalid type in PageLabel dictionary.");
                    }

                    if (labelDict.Has("S"))
                    {
                        var s = labelDict.Get("S") as Name;
                        if (s == null) throw new FormatError("Invalid style in PageLabel dictionary.");
                        style = s.Value;
                    }
                    else
                    {
                        style = null;
                    }

                    if (labelDict.Has("P"))
                    {
                        var p = labelDict.Get("P") as string;
                        if (p == null) throw new FormatError("Invalid prefix in PageLabel dictionary.");
                        prefix = PdfStringUtils.StringToPdfString(p);
                    }
                    else
                    {
                        prefix = "";
                    }

                    if (labelDict.Has("St"))
                    {
                        object st = labelDict.Get("St");
                        if (!(PdfNumber.IsInteger(st) && PdfNumber.ToDouble(st) >= 1))
                        {
                            throw new FormatError("Invalid start in PageLabel dictionary.");
                        }
                        currentIndex = PdfNumber.ToInt(st);
                    }
                    else
                    {
                        currentIndex = 1;
                    }
                }

                switch (style)
                {
                    case "D":
                        currentLabel = currentIndex.ToString(CultureInfo.InvariantCulture);
                        break;
                    case "R":
                    case "r":
                        currentLabel = DocumentUtils.ToRomanNumerals(currentIndex, style == "r");
                        break;
                    case "A":
                    case "a":
                        const int Limit = 26; // Use only the characters A-Z, or a-z.
                        int letterIndex = currentIndex - 1;
                        char character = (char)(style[0] + (letterIndex % Limit));
                        currentLabel = new string(character, letterIndex / Limit + 1);
                        break;
                    default:
                        if (style != null)
                        {
                            throw new FormatError("Invalid style \"" + style + "\" in PageLabel dictionary.");
                        }
                        currentLabel = "";
                        break;
                }

                pageLabels[i] = prefix + currentLabel;
                currentIndex++;
            }
            return pageLabels;
        }

        #endregion

        #region Destination dictionaries (outline items and links)

        /// <summary>
        /// Parses the /A, /Dest or /AA entry of an outline item or link annotation into <paramref name="resultObj"/>
        /// (GoTo, GoToR, Launch, URI, Named, JavaScript URL recovery, SetOCGState and ResetForm actions).
        /// </summary>
        public static void ParseDestDictionary(Dict destDict, LinkTarget resultObj, string docBaseUrl = null)
        {
            if (destDict == null)
            {
                PdfLog.Warn("parseDestDictionary: `destDict` must be a dictionary.");
                return;
            }

            object action = destDict.Get("A");
            string url = null;
            object dest = null;
            if (!(action is Dict))
            {
                if (destDict.Has("Dest"))
                {
                    // A /Dest entry should only contain a Name or an Array, but some bad generators treat it as /A.
                    action = destDict.Get("Dest");
                }
                else
                {
                    action = destDict.Get("AA");
                    var aa = action as Dict;
                    if (aa != null)
                    {
                        if (aa.Has("D")) action = aa.Get("D"); // MouseDown
                        else if (aa.Has("U")) action = aa.Get("U"); // MouseUp
                    }
                }
            }

            var actionDict = action as Dict;
            if (actionDict != null)
            {
                var actionType = actionDict.Get("S") as Name;
                if (actionType == null)
                {
                    PdfLog.Warn("parseDestDictionary: Invalid type in Action dictionary.");
                    return;
                }
                string actionName = actionType.Value;
                resultObj.ActionType = actionName;

                switch (actionName)
                {
                    case "ResetForm":
                        object flags = actionDict.Get("Flags");
                        bool include = ((PdfNumber.IsNumber(flags) ? ToInt32(PdfNumber.ToDouble(flags)) : 0) & 1) == 0;
                        var fields = new List<string>();
                        var refs = new List<string>();
                        var fieldList = actionDict.Get("Fields") as List<object>;
                        if (fieldList != null)
                        {
                            foreach (object o in fieldList)
                            {
                                if (o is Ref) refs.Add(o.ToString());
                                else if (o is string) fields.Add(PdfStringUtils.StringToPdfString((string)o));
                            }
                        }
                        resultObj.ResetForm = new ResetFormAction { Fields = fields, Refs = refs, Include = include };
                        break;

                    case "URI":
                        object uri = actionDict.Get("URI");
                        if (uri is Name)
                        {
                            // Some bad PDFs do not put parentheses around relative URLs.
                            url = "/" + ((Name)uri).Value;
                        }
                        else
                        {
                            url = uri as string;
                        }
                        break;

                    case "GoTo":
                        dest = actionDict.Get("D");
                        break;

                    case "Launch": // Mostly used to link to other PDF files; handled like GoToR.
                    case "GoToR":
                        object urlObj = actionDict.Get("F");
                        var urlDict = urlObj as Dict;
                        if (urlDict != null) url = GetFileSpecFilename(urlDict);
                        else if (urlObj is string) url = (string)urlObj;
                        else break;

                        // The destination is relative to the remote document.
                        string remoteDest = FetchRemoteDest(actionDict);
                        if (remoteDest != null)
                        {
                            int hash = url.IndexOf('#');
                            url = (hash >= 0 ? url.Substring(0, hash) : url) + "#" + remoteDest;
                        }
                        object newWindow = actionDict.Get("NewWindow");
                        if (newWindow is bool) resultObj.NewWindow = (bool)newWindow;
                        break;

                    case "GoToE":
                        PdfLog.Warn("parseDestDictionary - unimplemented \"GoToE\" action.");
                        break;

                    case "Named":
                        var namedAction = actionDict.Get("N") as Name;
                        if (namedAction != null) resultObj.Action = namedAction.Value;
                        break;

                    case "SetOCGState":
                        var state = actionDict.Get("State") as List<object>;
                        object preserveRB = actionDict.Get("PreserveRB");
                        if (state == null || state.Count == 0) break;
                        var stateArr = new List<string>();
                        foreach (object elem in state)
                        {
                            var n = elem as Name;
                            if (n != null)
                            {
                                if (n.Value == "ON" || n.Value == "OFF" || n.Value == "Toggle") stateArr.Add(n.Value);
                            }
                            else if (elem is Ref)
                            {
                                stateArr.Add(elem.ToString());
                            }
                        }
                        if (stateArr.Count != state.Count) break; // Some of the original entries are not valid.
                        resultObj.SetOcgState = new SetOcgState
                        {
                            State = stateArr,
                            PreserveRB = !(preserveRB is bool && !(bool)preserveRB)
                        };
                        break;

                    case "JavaScript":
                        object jsAction = actionDict.Get("JS");
                        string js = null;
                        var jsStream = jsAction as BaseStream;
                        if (jsStream != null) js = jsStream.GetString();
                        else if (jsAction is string) js = (string)jsAction;

                        JsUrl jsUrl = string.IsNullOrEmpty(js)
                            ? null
                            : DocumentUtils.RecoverJsUrl(PdfStringUtils.StringToPdfString(js, true));
                        if (jsUrl != null)
                        {
                            url = jsUrl.Url;
                            resultObj.NewWindow = jsUrl.NewWindow;
                        }
                        // Other JavaScript actions need scripting support and are not reported.
                        break;

                    case "SubmitForm":
                        break;

                    default:
                        PdfLog.Warn("parseDestDictionary - unsupported action: \"" + actionName + "\".");
                        break;
                }
            }
            else if (destDict.Has("Dest"))
            {
                // Simple destination.
                dest = destDict.Get("Dest");
            }

            if (url != null)
            {
                string absolute = DocumentUtils.CreateValidAbsoluteUrl(url, docBaseUrl, true, true);
                if (absolute != null) resultObj.Url = absolute;
                resultObj.UnsafeUrl = url;
            }

            var destName = dest as Name;
            if (destName != null) dest = destName.Value;
            var destString = dest as string;
            if (destString != null)
            {
                if (destString.Length > 0 || destName != null)
                {
                    resultObj.Dest = PdfStringUtils.StringToPdfString(destString, true);
                }
            }
            else if (DocumentUtils.IsValidExplicitDest(dest))
            {
                resultObj.Dest = dest;
            }
        }

        private static string FetchRemoteDest(Dict action)
        {
            object dest = action.Get("D");
            if (dest == null) return null;
            var n = dest as Name;
            if (n != null) dest = n.Value;
            var s = dest as string;
            if (s != null) return PdfStringUtils.StringToPdfString(s, true);
            if (DocumentUtils.IsValidExplicitDest(dest)) return DocumentUtils.DestToJson(dest);
            return null;
        }

        // FileSpec.filename: the first of /UF, /F, /Unix, /Mac, /DOS, with escaped separators normalised.
        private static string GetFileSpecFilename(Dict root)
        {
            foreach (string key in new[] { "UF", "F", "Unix", "Mac", "DOS" })
            {
                if (!root.Has(key)) continue;
                var item = root.Get(key) as string;
                if (!string.IsNullOrEmpty(item))
                {
                    return PdfStringUtils.StringToPdfString(item, true)
                        .Replace("\\\\", "\\").Replace("\\/", "/").Replace("\\", "/");
                }
                return "";
            }
            return "";
        }

        #endregion
    }
}
