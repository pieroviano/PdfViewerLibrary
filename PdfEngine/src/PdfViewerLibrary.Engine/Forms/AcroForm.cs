// Ported from pdf.js src/core/document.js (PDFDocument.formInfo, #hasOnlyDocumentSignatures, #collectFieldObjects,
// fieldObjects, the orphan field handling), src/core/catalog.js (acroForm, #readPermissions), src/core/annotation.js
// (AnnotationFactory._getPageIndex, Annotation._constructFieldName, Annotation.getFieldObject) and
// src/core/core_utils.js (getInheritableProperty) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77),
// Apache-2.0. Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Left out: field actions, XFA datasets/streams (only the presence of /XFA is recorded), the async worker plumbing,
// annotation storage. The terminal field list (<see cref="AcroForm.Fields"/>) has no pdf.js counterpart: pdf.js only
// builds field objects per /Fields tree entry (<see cref="AcroForm.GetFieldObjects"/>).
//
// Like pdf.js, a widget that is listed in /Fields without a /Parent gets the field that lists it as its parent (the
// dictionary is changed in memory, never written).
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Document.Annotations;

namespace PdfViewerLibrary.Engine.Forms
{
    /// <summary>A widget annotation of a field: where it is, and (on demand) its annotation model.</summary>
    public sealed class FieldWidget
    {
        private readonly AcroForm _form;
        private volatile int _pageIndex;
        private volatile WidgetAnnotation _annotation;

        internal FieldWidget(AcroForm form, AcroFormField field, Ref reference, Dict dict, int pageIndex)
        {
            _form = form;
            Field = field;
            Ref = reference;
            Dict = dict;
            _pageIndex = pageIndex;
        }

        /// <summary>The field the widget belongs to; null for a widget that no field of /Fields lists.</summary>
        public AcroFormField Field { get; private set; }

        /// <summary>The widget reference, or null when the dictionary is inlined.</summary>
        public Ref Ref { get; private set; }

        public Dict Dict { get; private set; }

        /// <summary>The index of the page that shows the widget (/P, else the page whose /Annots lists it), or -1.</summary>
        public int PageIndex
        {
            get
            {
                int index = _pageIndex;
                if (index != -2) return index;
                lock (_form.Sync)
                {
                    if (_pageIndex == -2) _pageIndex = _form.FindPageIndex(Ref, Dict);
                    return _pageIndex;
                }
            }
        }

        /// <summary>The widget annotation, as the form's own copy of the page parses it.</summary>
        public WidgetAnnotation Annotation
        {
            get
            {
                WidgetAnnotation a = _annotation;
                if (a != null) return a;
                lock (_form.Sync)
                {
                    a = _annotation;
                    if (a == null)
                    {
                        a = _form.CreateWidgetAnnotation(this);
                        _annotation = a;
                    }
                    return a;
                }
            }
        }

        internal void SetAnnotation(WidgetAnnotation annotation)
        {
            _annotation = annotation;
        }
    }

    /// <summary>
    /// A terminal field of the /Fields tree: a field without field children. Its kids are widget annotations (a radio
    /// group is one field with several widgets); a field that is its own widget has exactly that one widget.
    /// </summary>
    public sealed class AcroFormField
    {
        private readonly AcroForm _form;
        private readonly RefSet _widgetRefs = new RefSet();
        private readonly HashSet<object> _widgetDicts = new HashSet<object>(PdfViewerLibrary.Engine.Evaluator.ReferenceComparer.Instance);

        internal AcroFormField(AcroForm form, Ref reference, Dict dict, string fullName)
        {
            _form = form;
            Ref = reference;
            Dict = dict;
            FullName = fullName;
            Widgets = new List<FieldWidget>();

            var ft = DocumentUtils.GetInheritableProperty(dict, "FT") as Name;
            FieldType = ft != null ? ft.Value : null;
            object ff = DocumentUtils.GetInheritableProperty(dict, "Ff");
            Flags = PdfNumber.IsInteger(ff) && PdfNumber.ToDouble(ff) >= 0 ? WidgetAnnotation.ToInt32Bits(PdfNumber.ToDouble(ff)) : 0;
            Kind = KindOf(FieldType, Flags);
        }

        public Ref Ref { get; private set; }

        public Dict Dict { get; private set; }

        /// <summary>The /T names of the field and its ancestors joined with ".".</summary>
        public string FullName { get; private set; }

        /// <summary>The inherited /FT name ("Tx", "Btn", "Ch", "Sig"), or null.</summary>
        public string FieldType { get; private set; }

        /// <summary>The inherited /Ff bits (<see cref="AnnotationFieldFlag"/>); 0 when absent or invalid.</summary>
        public int Flags { get; private set; }

        public AcroFormFieldKind Kind { get; private set; }

        public bool ReadOnly { get { return (Flags & AnnotationFieldFlag.ReadOnly) != 0; } }

        public bool Required { get { return (Flags & AnnotationFieldFlag.Required) != 0; } }

        /// <summary>The widgets of the field, in /Kids order.</summary>
        public IList<FieldWidget> Widgets { get; private set; }

        /// <summary>The page index of the first widget, or -1.</summary>
        public int PageIndex { get { return Widgets.Count > 0 ? Widgets[0].PageIndex : -1; } }

        /// <summary>The annotation model of the first widget, or null when the field has no widget.</summary>
        public WidgetAnnotation PrimaryAnnotation { get { return Widgets.Count > 0 ? Widgets[0].Annotation : null; } }

        /// <summary>The decoded field value (see <see cref="WidgetAnnotation.FieldValue"/>) of the first widget; without widget the decoded inherited /V.</summary>
        public object Value
        {
            get
            {
                WidgetAnnotation a = PrimaryAnnotation;
                return a != null ? a.FieldValue : WidgetAnnotation.DecodeFormValue(DocumentUtils.GetInheritableProperty(Dict, "V", true));
            }
        }

        /// <summary>The decoded default value (/DV) of the first widget.</summary>
        public object DefaultValue
        {
            get
            {
                WidgetAnnotation a = PrimaryAnnotation;
                return a != null ? a.DefaultFieldValue : WidgetAnnotation.DecodeFormValue(DocumentUtils.GetInheritableProperty(Dict, "DV", true));
            }
        }

        public AcroForm Form { get { return _form; } }

        // Whether the widget (by reference, or by dictionary identity) is one of the widgets already added.
        internal bool ContainsWidget(Ref r, Dict dict)
        {
            return _widgetDicts.Contains(dict) || (r != null && _widgetRefs.Has(r));
        }

        internal void AddWidget(FieldWidget widget)
        {
            Widgets.Add(widget);
            _widgetDicts.Add(widget.Dict);
            if (widget.Ref != null) _widgetRefs.Put(widget.Ref);
        }

        internal static AcroFormFieldKind KindOf(string fieldType, int flags)
        {
            switch (fieldType)
            {
                case "Tx": return AcroFormFieldKind.Text;
                case "Sig": return AcroFormFieldKind.Signature;
                case "Ch": return (flags & AnnotationFieldFlag.Combo) != 0 ? AcroFormFieldKind.ComboBox : AcroFormFieldKind.ListBox;
                case "Btn":
                    if ((flags & AnnotationFieldFlag.PushButton) != 0) return AcroFormFieldKind.PushButton;
                    return (flags & AnnotationFieldFlag.Radio) != 0 ? AcroFormFieldKind.RadioButton : AcroFormFieldKind.CheckBox;
                default: return AcroFormFieldKind.Unknown;
            }
        }
    }

    /// <summary>
    /// The interactive form of a document (the catalog's /AcroForm): document-wide defaults and the field tree. All
    /// lazily built data is computed once under a lock; the form is read only.
    /// </summary>
    public sealed partial class AcroForm
    {
        private readonly object _sync = new object();

        internal object Sync { get { return _sync; } }
        private readonly Catalog _catalog;
        private readonly int? _permissions;

        private bool _treeRead;
        private readonly List<AcroFormField> _fields = new List<AcroFormField>();
        private readonly List<CollectedField> _collected = new List<CollectedField>();
        private readonly RefMap<Ref> _orphanFields = new RefMap<Ref>();
        private RefSet _visited = new RefSet();
        private Dictionary<string, IList<FieldObject>> _fieldObjects;
        private List<FieldWidget> _orphanWidgets;
        private Dictionary<string, int> _annotationPages;
        private readonly Dictionary<int, Page> _pages = new Dictionary<int, Page>();
        private Page _detachedPage;
        private int _detachedCount;

        private sealed class CollectedField
        {
            public string Name;
            public Ref Ref;
            public Dict Dict;
        }

        internal AcroForm(Catalog catalog, Dict dict, Ref reference, int? permissions)
        {
            _catalog = catalog;
            Dict = dict;
            Ref = reference;
            _permissions = permissions;

            DefaultAppearance = dict.Get("DA") as string ?? string.Empty;
            DefaultResources = dict.Get("DR") as Dict;
            NeedAppearances = dict.Get("NeedAppearances") is bool && (bool)dict.Get("NeedAppearances");
            object sigFlags = dict.Get("SigFlags");
            SigFlags = PdfNumber.IsInteger(sigFlags) && PdfNumber.ToDouble(sigFlags) >= 0 ? WidgetAnnotation.ToInt32Bits(PdfNumber.ToDouble(sigFlags)) : 0;
            object q = dict.Get("Q");
            if (PdfNumber.IsInteger(q) && PdfNumber.ToDouble(q) >= 0 && PdfNumber.ToDouble(q) <= 2) DefaultAlignment = (int)PdfNumber.ToDouble(q);

            var co = dict.Get("CO") as List<object>;
            var order = new List<Ref>();
            if (co != null)
            {
                foreach (object o in co)
                {
                    var r = o as Ref;
                    if (r != null) order.Add(r);
                }
            }
            CalculationOrder = order;

            var fieldsArray = dict.Get("Fields") as List<object>;
            FieldsArray = fieldsArray;
            HasFields = fieldsArray != null && fieldsArray.Count > 0;

            object xfa = dict.Get("XFA");
            HasXfaEntry = dict.Has("XFA");
            var xfaList = xfa as List<object>;
            var xfaStream = xfa as BaseStream;
            HasXfa = (xfaList != null && xfaList.Count > 0) || (xfaStream != null && !xfaStream.IsEmpty);

            HasSignatures = (SigFlags & 1) != 0;
            AppendOnly = (SigFlags & 2) != 0;
            HasAcroForm = HasFields;
            if (HasFields && HasSignatures)
            {
                try
                {
                    HasAcroForm = !HasOnlyDocumentSignatures(fieldsArray, 0);
                }
                catch (MissingDataException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    PdfLog.Warn("Cannot fetch form information: \"" + ex.Message + "\".");
                }
            }
        }

        public Catalog Catalog { get { return _catalog; } }

        /// <summary>The /AcroForm dictionary.</summary>
        public Dict Dict { get; private set; }

        /// <summary>The reference of the /AcroForm dictionary, or null when it is inlined in the catalog.</summary>
        public Ref Ref { get; private set; }

        /// <summary>The document default appearance string (/DA), "" when absent.</summary>
        public string DefaultAppearance { get; private set; }

        /// <summary>The document default resources (/DR), or null.</summary>
        public Dict DefaultResources { get; private set; }

        /// <summary>The document default quadding (/Q 0..2), or null.</summary>
        public int? DefaultAlignment { get; private set; }

        /// <summary>/NeedAppearances is true: the viewer must generate the appearances of the fields.</summary>
        public bool NeedAppearances { get; private set; }

        /// <summary>The /SigFlags bits.</summary>
        public int SigFlags { get; private set; }

        /// <summary>SigFlags bit 1: the document has signature fields.</summary>
        public bool HasSignatures { get; private set; }

        /// <summary>SigFlags bit 2: the file must be saved incrementally to keep the signatures valid.</summary>
        public bool AppendOnly { get; private set; }

        /// <summary>The /CO calculation order (field references). Recorded only: calculations are not run.</summary>
        public IList<Ref> CalculationOrder { get; private set; }

        /// <summary>The raw /Fields array, or null when it is missing or not an array.</summary>
        public IList<object> FieldsArray { get; private set; }

        /// <summary>/Fields is a non-empty array (pdf.js formInfo.hasFields).</summary>
        public bool HasFields { get; private set; }

        /// <summary>
        /// The form has fields that are not only invisible document signatures (pdf.js formInfo.hasAcroForm): files with
        /// XFA data sometimes use /Fields for their signatures only.
        /// </summary>
        public bool HasAcroForm { get; private set; }

        private XfaDatasets _xfaDatasets;
        private bool _xfaDatasetsRead;

        /// <summary>The values of the /XFA datasets packet (pdf.js xfaDatasets), or null when there is none or it cannot be read.</summary>
        public XfaDatasets XfaDatasets
        {
            get
            {
                lock (_sync)
                {
                    if (!_xfaDatasetsRead)
                    {
                        _xfaDatasets = XfaDatasets.FromAcroForm(Dict, _catalog.Xref);
                        _xfaDatasetsRead = true;
                    }
                    return _xfaDatasets;
                }
            }
        }

        /// <summary>The /XFA entry is a non-empty array or stream (pdf.js formInfo.hasXfa).</summary>
        public bool HasXfa { get; private set; }

        /// <summary>The dictionary has an /XFA entry, even an empty one.</summary>
        public bool HasXfaEntry { get; private set; }

        /// <summary>The /P permission bits of the encryption dictionary, or null for an unencrypted document.</summary>
        public int? Permissions { get { return _permissions; } }

        /// <summary>The user may fill in form fields: /P bit 9 (FillInteractiveForms) or bit 6 (ModifyAnnotations) is set, or the document is not encrypted.</summary>
        public bool FormFillingAllowed
        {
            get
            {
                return !_permissions.HasValue
                    || (_permissions.Value & (PermissionFlag.FillInteractiveForms | PermissionFlag.ModifyAnnotations)) != 0;
            }
        }

        /// <summary>/P bit 9 (FillInteractiveForms) is set, or the document is not encrypted.</summary>
        public bool FillInteractiveFormsAllowed
        {
            get { return !_permissions.HasValue || (_permissions.Value & PermissionFlag.FillInteractiveForms) != 0; }
        }

        /// <summary>/P bit 6 (ModifyAnnotations) is set, or the document is not encrypted.</summary>
        public bool ModifyAnnotationsAllowed
        {
            get { return !_permissions.HasValue || (_permissions.Value & PermissionFlag.ModifyAnnotations) != 0; }
        }

        /// <summary>The terminal fields reachable from /Fields, in tree order.</summary>
        public IList<AcroFormField> Fields
        {
            get
            {
                EnsureTree();
                return _fields;
            }
        }

        /// <summary>The first terminal field named <paramref name="fullName"/>, or null.</summary>
        public AcroFormField FindField(string fullName)
        {
            foreach (AcroFormField f in Fields)
            {
                if (f.FullName == fullName) return f;
            }
            return null;
        }

        /// <summary>
        /// The widget annotations on the pages that no entry of /Fields reaches (a missing or invalid /Fields array,
        /// pdf.js issue 15597). Scans the /Annots of every page on first use.
        /// </summary>
        public IList<FieldWidget> OrphanWidgets
        {
            get
            {
                lock (_sync)
                {
                    EnsureTree();
                    if (_orphanWidgets == null) _orphanWidgets = FindOrphanWidgets();
                    return _orphanWidgets;
                }
            }
        }

        /// <summary>
        /// The field data for every entry of the /Fields tree, by name (pdf.js <c>fieldObjects.allFields</c>). The key of
        /// an entry is the name collected on the way down the tree. Empty when <see cref="HasFields"/> is false.
        /// </summary>
        public IDictionary<string, IList<FieldObject>> GetFieldObjects()
        {
            lock (_sync)
            {
                if (_fieldObjects != null) return _fieldObjects;
                EnsureTree();
                var result = new Dictionary<string, IList<FieldObject>>();
                foreach (CollectedField c in _collected)
                {
                    FieldObject fieldObject = null;
                    try
                    {
                        fieldObject = BuildFieldObject(c);
                    }
                    catch (MissingDataException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        PdfLog.Warn("#collectFieldObjects: \"" + ex.Message + "\".");
                    }
                    if (fieldObject == null) continue;
                    IList<FieldObject> list;
                    if (!result.TryGetValue(c.Name, out list))
                    {
                        list = new List<FieldObject>();
                        result[c.Name] = list;
                    }
                    list.Add(fieldObject);
                }
                _fieldObjects = result;
                return result;
            }
        }

        // pdf.js orphanFields: the field of /Fields that lists a widget without /Parent.
        internal Ref GetOrphanParent(Ref widgetRef)
        {
            EnsureTree();
            lock (_sync)
            {
                return _orphanFields.Has(widgetRef) ? _orphanFields.Get(widgetRef) : null;
            }
        }

        /// <summary>pdf.js Annotation._constructFieldName: the /T of the dictionary and its ancestors joined with ".".</summary>
        internal static string ConstructFieldName(Dict dict)
        {
            // /Parent and /T are optional; at least one should be there, but bad generators may provide neither.
            if (!dict.Has("T") && !dict.Has("Parent"))
            {
                PdfLog.Warn("Unknown field name, falling back to empty field name.");
                return string.Empty;
            }
            // Without parent the partial and the fully qualified names are equal.
            if (!dict.Has("Parent")) return PartialName(dict);

            var fieldName = new List<string>();
            if (dict.Has("T")) fieldName.Insert(0, PartialName(dict));

            Dict loopDict = dict;
            var visited = new RefSet();
            if (dict.ObjId != null) visited.Put(dict.ObjId);
            while (loopDict.Has("Parent"))
            {
                loopDict = loopDict.Get("Parent") as Dict;
                // A /Parent that is not a dictionary (pdf.js issue 8143) or one already visited (a loop) ends the chain.
                if (loopDict == null || (loopDict.ObjId != null && visited.Has(loopDict.ObjId))) break;
                if (loopDict.ObjId != null) visited.Put(loopDict.ObjId);
                if (loopDict.Has("T")) fieldName.Insert(0, PartialName(loopDict));
            }
            return string.Join(".", fieldName.ToArray());
        }

        private static string PartialName(Dict dict)
        {
            var t = dict.Get("T") as string;
            return t != null ? PdfStringUtils.StringToPdfString(t) : string.Empty;
        }

        // ---- the field tree ----

        private void EnsureTree()
        {
            lock (_sync)
            {
                if (_treeRead) return;
                _treeRead = true;
                var fieldsArray = FieldsArray as List<object>;
                if (fieldsArray == null) return;
                var seen = new RefSet();
                foreach (object entry in fieldsArray)
                {
                    try
                    {
                        Collect(string.Empty, null, entry, 0);
                    }
                    catch (MissingDataException)
                    {
                        ResetTree();
                        throw;
                    }
                    catch (Exception ex)
                    {
                        PdfLog.Warn("AcroForm: skipping an entry of /Fields: \"" + ex.Message + "\".");
                    }
                }
                foreach (object entry in fieldsArray)
                {
                    try
                    {
                        CollectTerminals(entry, string.Empty, 0, seen);
                    }
                    catch (MissingDataException)
                    {
                        ResetTree();
                        throw;
                    }
                    catch (Exception ex)
                    {
                        PdfLog.Warn("AcroForm: skipping an entry of /Fields: \"" + ex.Message + "\".");
                    }
                }
            }
        }

        // A retry after missing data starts clean.
        private void ResetTree()
        {
            _treeRead = false;
            _fields.Clear();
            _widgetParents.Clear();
            _collected.Clear();
            _orphanFields.Clear();
            _visited = new RefSet();
        }

        // pdf.js #collectFieldObjects: every reference of the tree once, with the name collected on the way.
        private void Collect(string name, Ref parentRef, object fieldRefObject, int depth)
        {
            var fieldRef = fieldRefObject as Ref;
            if (fieldRef == null || _visited.Has(fieldRef)) return;
            _visited.Put(fieldRef);
            if (depth > PdfLimits.MaxFieldTreeDepth)
            {
                PdfLog.Warn("AcroForm: the field tree is too deep, ignoring the rest of it.");
                return;
            }
            var field = _catalog.Xref.Fetch(fieldRef) as Dict;
            if (field == null) return;
            var subtype = field.Get("Subtype") as Name;
            // Skip unrelated annotation types (pdf.js issue 19281).
            if (subtype != null && subtype.Value == "Link") return;

            if (field.Has("T"))
            {
                string partName = PartialName(field);
                name = name == string.Empty ? partName : name + "." + partName;
            }
            else
            {
                object obj = field;
                // The /Parent chain can be cyclic, hence the local set.
                var walked = new RefSet();
                while (true)
                {
                    object next = ((Dict)obj).GetRaw("Parent") ?? parentRef;
                    var nextRef = next as Ref;
                    if (nextRef != null)
                    {
                        if (_visited.Has(nextRef) || walked.Has(nextRef)) break;
                        walked.Put(nextRef);
                        next = _catalog.Xref.Fetch(nextRef);
                    }
                    var nextDict = next as Dict;
                    if (nextDict == null) break;
                    if (nextDict.Has("T"))
                    {
                        string partName = PartialName(nextDict);
                        name = name == string.Empty ? partName : name + "." + partName;
                        break;
                    }
                    obj = nextDict;
                }
            }

            if (parentRef != null && !field.Has("Parent") && Primitives.IsName(field.Get("Subtype"), "Widget"))
            {
                // The field has a parent in /Fields, but does not say so itself.
                _orphanFields.Put(fieldRef, parentRef);
                field.Set("Parent", parentRef);
            }

            _collected.Add(new CollectedField { Name = name, Ref = fieldRef, Dict = field });

            var kids = field.Has("Kids") ? field.Get("Kids") as List<object> : null;
            if (kids != null)
            {
                foreach (object kid in kids) Collect(name, fieldRef, kid, depth + 1);
            }
        }

        // The terminal fields: a dictionary whose /Kids hold no field (a dictionary with /T); those kids are its widgets.
        private void CollectTerminals(object entry, string prefix, int depth, RefSet seen)
        {
            if (depth > PdfLimits.MaxFieldTreeDepth) return;
            var r = entry as Ref;
            if (r != null)
            {
                if (seen.Has(r)) return;
                seen.Put(r);
            }
            var dict = _catalog.Xref.FetchIfRef(entry) as Dict;
            if (dict == null) return;
            var subtype = dict.Get("Subtype") as Name;
            if (subtype != null && subtype.Value == "Link") return;

            string t = dict.Get("T") as string;
            string fullName = prefix;
            if (t != null)
            {
                string part = PdfStringUtils.StringToPdfString(t);
                fullName = prefix.Length > 0 ? prefix + "." + part : part;
            }
            else if (prefix.Length == 0 && dict.Has("Parent"))
            {
                // A widget listed in /Fields without /T: its name is the one of its field.
                fullName = ConstructFieldName(dict);
            }

            // A widget without /T listed in /Fields: its terminal field is the parent (a radio group lists its widgets).
            if (t == null && r != null && Primitives.IsName(dict.Get("Subtype"), "Widget") && dict.Has("Parent"))
            {
                object rawParent = dict.GetRaw("Parent");
                var parentRef = rawParent as Ref;
                var parentDict = _catalog.Xref.FetchIfRef(rawParent) as Dict;
                object key = parentDict == null ? null : parentRef != null ? (object)parentRef.ToString() : parentDict;
                AcroFormField existing = null;
                // A parent already in _widgetParents was verified to have no field kids.
                if (parentDict != null && (_widgetParents.TryGetValue(key, out existing) || !HasFieldKids(parentDict)))
                {
                    if (existing != null)
                    {
                        if (!existing.ContainsWidget(r, dict)) existing.AddWidget(new FieldWidget(this, existing, r, dict, -2));
                        return;
                    }
                    if (parentRef != null)
                    {
                        if (seen.Has(parentRef)) return;
                        seen.Put(parentRef);
                    }
                    var parentField = new AcroFormField(this, parentRef, parentDict, fullName);
                    AddWidgets(parentField, parentDict, parentRef, seen);
                    if (!parentField.ContainsWidget(r, dict)) parentField.AddWidget(new FieldWidget(this, parentField, r, dict, -2));
                    _widgetParents[key] = parentField;
                    _fields.Add(parentField);
                    return;
                }
            }

            var kids = dict.Get("Kids") as List<object>;
            if (HasFieldKids(dict))
            {
                foreach (object k in kids) CollectTerminals(k, fullName, depth + 1, seen);
                return;
            }

            var field = new AcroFormField(this, r, dict, fullName);
            AddWidgets(field, dict, r, seen);
            _fields.Add(field);
        }

        // Terminal fields created from a widget listed in /Fields, by parent reference (string) or inline parent dictionary.
        private readonly Dictionary<object, AcroFormField> _widgetParents = new Dictionary<object, AcroFormField>();

        private bool HasFieldKids(Dict dict)
        {
            var kids = dict.Get("Kids") as List<object>;
            if (kids == null) return false;
            foreach (object k in kids)
            {
                var kd = _catalog.Xref.FetchIfRef(k) as Dict;
                if (kd != null && kd.Has("T")) return true;
            }
            return false;
        }

        // The kids of a terminal field are its widgets (marked as seen); a field without kids that is a widget is its own.
        private void AddWidgets(AcroFormField field, Dict dict, Ref r, RefSet seen)
        {
            var kids = dict.Get("Kids") as List<object>;
            if (kids != null)
            {
                foreach (object k in kids)
                {
                    var kd = _catalog.Xref.FetchIfRef(k) as Dict;
                    if (kd == null) continue;
                    var kr = k as Ref;
                    if (kr != null) seen.Put(kr);
                    field.AddWidget(new FieldWidget(this, field, kr, kd, -2));
                }
            }
            else if (Primitives.IsName(dict.Get("Subtype"), "Widget"))
            {
                field.AddWidget(new FieldWidget(this, field, r, dict, -2));
            }
        }

        // pdf.js #hasOnlyDocumentSignatures: every field is an invisible signature field.
        private bool HasOnlyDocumentSignatures(object fields, int recursionDepth)
        {
            const int RecursionLimit = 10;
            var list = fields as List<object>;
            if (list == null) return false;
            foreach (object entry in list)
            {
                var field = _catalog.Xref.FetchIfRef(entry) as Dict;
                if (field == null) return false;
                if (field.Has("Kids"))
                {
                    if (++recursionDepth > RecursionLimit)
                    {
                        PdfLog.Warn("#hasOnlyDocumentSignatures: maximum recursion depth reached");
                        return false;
                    }
                    if (!HasOnlyDocumentSignatures(field.Get("Kids"), recursionDepth)) return false;
                    continue;
                }
                bool isSignature = Primitives.IsName(DocumentUtils.GetInheritableProperty(field, "FT"), "Sig");
                var rect = field.Get("Rect") as List<object>;
                bool isInvisible = rect != null && rect.TrueForAll(delegate(object v) { return PdfNumber.IsNumber(v) && PdfNumber.ToDouble(v) == 0; });
                if (!(isSignature && isInvisible)) return false;
            }
            return true;
        }

        // ---- field objects, pages and annotations ----

        private FieldObject BuildFieldObject(CollectedField c)
        {
            int pageIndex = FindPageIndex(c.Ref, c.Dict);
            if (Primitives.IsName(c.Dict.Get("Subtype"), "Widget"))
            {
                WidgetAnnotation widget = WidgetAnnotation.Create(DetachedPage(), c.Dict, c.Ref, c.Ref.ToString(), this);
                widget.FieldPageIndex = pageIndex;
                return widget.GetFieldObject();
            }

            // Any other dictionary (a non-terminal field): only the references of its kids are of interest.
            var kids = c.Dict.Get("Kids") as List<object>;
            if (kids == null) return null;
            var kidIds = new List<string>();
            foreach (object kid in kids)
            {
                var kidRef = kid as Ref;
                if (kidRef != null) kidIds.Add(kidRef.ToString());
            }
            if (kidIds.Count == 0) return null;
            var subtype = c.Dict.Get("Subtype") as Name;
            var annotation = new Annotation(DetachedPage(), c.Dict, c.Ref, c.Ref.ToString(), subtype != null ? subtype.Value : null, false);
            return new FieldObject
            {
                Id = annotation.Id,
                Name = ConstructFieldName(c.Dict),
                Type = string.Empty,
                KidIds = kidIds,
                Page = pageIndex,
                Rotation = annotation.Rotation,
                StrokeColor = annotation.BorderColor,
                FillColor = annotation.BackgroundColor,
            };
        }

        // The form keeps the pages it reads, so the annotations of a page are parsed once.
        private Page CachedPage(int index)
        {
            lock (_sync)
            {
                Page page;
                if (!_pages.TryGetValue(index, out page))
                {
                    page = _catalog.GetPage(index);
                    _pages[index] = page;
                }
                return page;
            }
        }

        private Page DetachedPage()
        {
            lock (_sync)
            {
                return _detachedPage ?? (_detachedPage = new Page(_catalog, new Dict(_catalog.Xref), null, -1));
            }
        }

        // pdf.js AnnotationFactory._getPageIndex: /P, else (not for a field container) the page whose /Annots lists it.
        internal int FindPageIndex(Ref reference, Dict dict)
        {
            try
            {
                var pageRef = dict.GetRaw("P") as Ref;
                if (pageRef != null)
                {
                    try
                    {
                        return _catalog.GetPageIndex(pageRef);
                    }
                    catch (MissingDataException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        PdfLog.Information("_getPageIndex -- not a valid page reference: \"" + ex.Message + "\".");
                    }
                }
                if (dict.Has("Kids")) return -1; // Not an annotation reference.
                if (reference == null) return -1;
                int index;
                return AnnotationPages().TryGetValue(reference.ToString(), out index) ? index : -1;
            }
            catch (MissingDataException)
            {
                throw;
            }
            catch (Exception ex)
            {
                PdfLog.Warn("_getPageIndex: \"" + ex.Message + "\".");
                return -1;
            }
        }

        // The first page that lists each annotation reference in /Annots.
        private Dictionary<string, int> AnnotationPages()
        {
            lock (_sync)
            {
                if (_annotationPages != null) return _annotationPages;
                var map = new Dictionary<string, int>();
                int numPages = _catalog.NumPages;
                for (int i = 0; i < numPages; i++)
                {
                    Page page;
                    try
                    {
                        page = CachedPage(i);
                    }
                    catch (MissingDataException)
                    {
                        throw;
                    }
                    catch (PageIndexNotFoundException)
                    {
                        break; // /Count claims more pages than the tree holds (it can claim billions)
                    }
                    catch (Exception ex)
                    {
                        PdfLog.Warn("AcroForm: cannot read page " + i + ": \"" + ex.Message + "\".");
                        continue;
                    }
                    foreach (object annot in page.Annotations)
                    {
                        var r = annot as Ref;
                        if (r != null && !map.ContainsKey(r.ToString())) map[r.ToString()] = i;
                    }
                }
                _annotationPages = map;
                return map;
            }
        }

        private List<FieldWidget> FindOrphanWidgets()
        {
            var result = new List<FieldWidget>();
            int numPages = _catalog.NumPages;
            for (int i = 0; i < numPages; i++)
            {
                IList<Annotation> annotations;
                try
                {
                    annotations = CachedPage(i).GetAnnotations();
                }
                catch (MissingDataException)
                {
                    throw;
                }
                catch (PageIndexNotFoundException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    PdfLog.Warn("AcroForm: cannot read the annotations of page " + i + ": \"" + ex.Message + "\".");
                    continue;
                }
                foreach (Annotation annotation in annotations)
                {
                    var widget = annotation as WidgetAnnotation;
                    if (widget == null) continue;
                    if (widget.Ref != null && _visited.Has(widget.Ref)) continue;
                    var fieldWidget = new FieldWidget(this, null, widget.Ref, widget.Dict, i);
                    fieldWidget.SetAnnotation(widget);
                    result.Add(fieldWidget);
                }
            }
            return result;
        }

        private sealed class PageWidgets
        {
            public readonly Dictionary<string, WidgetAnnotation> ByRef = new Dictionary<string, WidgetAnnotation>();
            public readonly List<WidgetAnnotation> Inline = new List<WidgetAnnotation>();
        }

        private readonly Dictionary<int, PageWidgets> _pageWidgets = new Dictionary<int, PageWidgets>();

        // One map per page, so reading N widgets costs O(N) lookups.
        private WidgetAnnotation FindPageWidget(int pageIndex, FieldWidget widget)
        {
            lock (_sync)
            {
                PageWidgets map;
                if (!_pageWidgets.TryGetValue(pageIndex, out map))
                {
                    map = new PageWidgets();
                    foreach (Annotation a in CachedPage(pageIndex).GetAnnotations())
                    {
                        var w = a as WidgetAnnotation;
                        if (w == null) continue;
                        if (w.Ref != null)
                        {
                            string key = w.Ref.ToString();
                            if (!map.ByRef.ContainsKey(key)) map.ByRef[key] = w;
                        }
                        else
                        {
                            map.Inline.Add(w);
                        }
                    }
                    _pageWidgets[pageIndex] = map;
                }
                WidgetAnnotation result;
                if (widget.Ref != null && map.ByRef.TryGetValue(widget.Ref.ToString(), out result)) return result;
                foreach (WidgetAnnotation w in map.Inline)
                {
                    if (ReferenceEquals(w.Dict, widget.Dict)) return w;
                }
                foreach (WidgetAnnotation w in map.ByRef.Values)
                {
                    if (ReferenceEquals(w.Dict, widget.Dict)) return w;
                }
                return null;
            }
        }

        internal WidgetAnnotation CreateWidgetAnnotation(FieldWidget widget)
        {
            int pageIndex = widget.PageIndex;
            if (pageIndex >= 0)
            {
                try
                {
                    WidgetAnnotation found = FindPageWidget(pageIndex, widget);
                    if (found != null) return found;
                }
                catch (MissingDataException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    PdfLog.Warn("AcroForm: cannot read the annotations of page " + pageIndex + ": \"" + ex.Message + "\".");
                }
            }
            string id;
            lock (_sync) id = widget.Ref != null ? widget.Ref.ToString() : "form_widget_" + (++_detachedCount);
            WidgetAnnotation created = WidgetAnnotation.Create(DetachedPage(), widget.Dict, widget.Ref, id, this);
            created.FieldPageIndex = pageIndex;
            return created;
        }
    }
}
