// Test fixture code for the AcroForm work; original code, no pdf.js port.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    /// <summary>
    /// A field or widget object of a <see cref="FormPdfBuilder"/>. <see cref="Dict"/> can be edited freely
    /// (<see cref="With"/>, <see cref="Without"/>, <see cref="Hoist"/>) until <see cref="FormPdfBuilder.Build"/>.
    /// </summary>
    internal sealed class FormField
    {
        public int Num;
        public PDict Dict = new PDict();
        public string Name;
        public FormField Parent;
        public readonly List<FormField> Kids = new List<FormField>();
        public int Page = -1;
        /// <summary>The terminal widgets: the field itself when merged, else its widget kids.</summary>
        public readonly List<FormField> Widgets = new List<FormField>();
        internal bool IsTop = true;

        /// <summary>The full name, parts joined with ".".</summary>
        public string FullName
        {
            get
            {
                string parent = Parent != null ? Parent.FullName : null;
                if (string.IsNullOrEmpty(parent)) return Name;
                return Name != null ? parent + "." + Name : parent;
            }
        }

        public FormField With(string key, object value) { Dict.Set(key, value); return this; }
        public FormField Without(string key) { Dict.Remove(key); return this; }

        /// <summary>Moves entries to the parent, so the field inherits them.</summary>
        public FormField Hoist(params string[] keys)
        {
            if (Parent == null) throw new InvalidOperationException("no parent");
            foreach (string k in keys)
            {
                if (!Dict.Has(k)) continue;
                Parent.Dict.Set(k, Dict.Get(k));
                Dict.Remove(k);
            }
            return this;
        }

        /// <summary>Sets /F (annotation flags) on every widget.</summary>
        public FormField WidgetFlags(int f)
        {
            foreach (FormField w in Widgets) w.Dict.Set("F", f);
            return this;
        }

        /// <summary>Removes /AP and /AS from every widget.</summary>
        public FormField NoAppearance()
        {
            foreach (FormField w in Widgets) w.Dict.Remove("AP").Remove("AS");
            return this;
        }

        public FormField AddKid(FormField kid)
        {
            if (kid.Parent != null) throw new InvalidOperationException("already has a parent");
            kid.Parent = this;
            kid.IsTop = false;
            kid.Dict.Set("Parent", this);
            Kids.Add(kid);
            return this;
        }
    }

    /// <summary>
    /// Fluent builder of complete, valid PDFs with AcroForm fields, for the form phases of the engine. Output variants:
    /// xref table or xref stream (with object streams), and encrypted with RC4-40, RC4-128, AES-128 or AES-256.
    /// </summary>
    internal sealed class FormPdfBuilder
    {
        public const string DefaultDA = "/Helv 12 Tf 0 g";
        public const string UserPassword = "user-pw";
        public const string OwnerPassword = "owner-pw";

        private readonly SortedDictionary<int, object> _objects = new SortedDictionary<int, object>();
        private readonly List<FormField> _fields = new List<FormField>();
        private readonly List<int> _pageNums = new List<int>();
        private readonly List<double[]> _pageSizes = new List<double[]>();
        private readonly List<List<FormField>> _pageAnnots = new List<List<FormField>>();
        private int _nextNum = 3;
        private int _currentPage;
        private double _used;
        private int _column;
        private string _pageContent;
        private readonly int _helvNum, _zadbNum, _acroFormNum;

        private bool _xrefStream, _objectStreams;
        private FormEncryption _encryption;
        private string _userPassword = UserPassword, _ownerPassword = OwnerPassword;
        private bool _needAppearances, _documentResources = true;
        private string _documentDA = "/Helv 0 Tf 0 g";
        private int? _sigFlags;
        private bool _flateContent;

        public FormPdfBuilder()
        {
            _helvNum = Alloc();
            _zadbNum = Alloc();
            _acroFormNum = Alloc();
            AddPage();
        }

        // ---- document level ----

        /// <summary>Writes an xref stream instead of a table; with <paramref name="objectStreams"/> most objects go into an object stream.</summary>
        public FormPdfBuilder XrefStream(bool objectStreams = true) { _xrefStream = true; _objectStreams = objectStreams; return this; }

        public FormPdfBuilder Encrypt(FormEncryption kind, string userPassword = UserPassword, string ownerPassword = OwnerPassword)
        {
            _encryption = kind;
            _userPassword = userPassword;
            _ownerPassword = ownerPassword;
            return this;
        }

        public FormPdfBuilder NeedAppearances(bool value = true) { _needAppearances = value; return this; }

        /// <summary>Drops the document /DR (Helv and ZaDb resources); null also drops the document /DA.</summary>
        public FormPdfBuilder WithoutDocumentResources() { _documentResources = false; return this; }

        public FormPdfBuilder DocumentDA(string da) { _documentDA = da; return this; }
        public FormPdfBuilder SigFlags(int flags) { _sigFlags = flags; return this; }

        /// <summary>The content stream of every page (default: a caption).</summary>
        public FormPdfBuilder PageContent(string content) { _pageContent = content; return this; }
        /// <summary>Compresses the appearance streams and the page content with Flate.</summary>
        public FormPdfBuilder FlateContent() { _flateContent = true; return this; }

        /// <summary>The password that opens the encrypted output (null when not encrypted).</summary>
        public string Password { get { return _encryption == FormEncryption.None ? null : _userPassword; } }

        public bool IsXrefStream { get { return _xrefStream; } }
        public FormEncryption Encryption { get { return _encryption; } }

        public int AddPage(double width = 612, double height = 792)
        {
            _pageNums.Add(Alloc());
            _pageSizes.Add(new[] { width, height });
            _pageAnnots.Add(new List<FormField>());
            _currentPage = _pageNums.Count - 1;
            _used = 0;
            _column = 0;
            return _currentPage;
        }

        public int PageObjectNumber(int page) { return _pageNums[page]; }

        // ---- fields ----

        /// <summary>A non-terminal field (a /Kids container with a partial name).</summary>
        public FormField Group(string name)
        {
            var f = NewField(name);
            f.Dict.Set("Kids", new List<object>());
            return f;
        }

        public FormField Text(string name, double[] rect = null, string value = null, int ff = 0, int? maxLen = null,
            int? q = null, string da = DefaultDA, bool merged = true)
        {
            FormField f = NewTerminal("Tx", name, rect, merged);
            f.With("Ff", ff == 0 ? null : (object)ff).With("V", value).With("MaxLen", maxLen).With("Q", q).With("DA", da);
            double[] r = Rect(f);
            string shown = value ?? "";
            foreach (FormField w in f.Widgets) w.With("AP", new PDict().Set("N", TextAppearance(r, shown, 12)));
            return f;
        }

        public FormField CheckBox(string name, double[] rect = null, string onState = "Yes", bool on = false, bool merged = true)
        {
            FormField f = NewTerminal("Btn", name, rect, merged);
            f.With("V", Name.Get(on ? onState : "Off")).With("DA", "/ZaDb 0 Tf 0 g");
            double[] r = Rect(f);
            foreach (FormField w in f.Widgets)
            {
                w.With("AS", Name.Get(on ? onState : "Off")).With("MK", new PDict().Set("CA", "4"));
                w.With("AP", new PDict().Set("N", new PDict().Set(onState, ButtonAppearance(r, "4")).Set("Off", ButtonAppearance(r, null))));
            }
            return f;
        }

        /// <summary>A radio group. <paramref name="onStates"/>: one per widget; repeat a name for radios that turn on in unison.</summary>
        public FormField RadioGroup(string name, string[] onStates, string selected = null, bool unison = false, double[][] rects = null)
        {
            FormField f = NewField(name);
            f.Dict.Set("FT", Name.Get("Btn"));
            int ff = FormFlags.Radio | FormFlags.NoToggleToOff | (unison ? FormFlags.RadiosInUnison : 0);
            f.Dict.Set("Ff", ff).Set("V", Name.Get(selected ?? "Off")).Set("DA", "/ZaDb 0 Tf 0 g");
            for (int i = 0; i < onStates.Length; i++)
            {
                FormField w = NewWidget(rects != null ? rects[i] : null, 14, 14);
                double[] r = Rect(w);
                bool on = selected != null && selected == onStates[i];
                w.With("AS", Name.Get(on ? onStates[i] : "Off")).With("MK", new PDict().Set("CA", "l"));
                w.With("AP", new PDict().Set("N", new PDict().Set(onStates[i], ButtonAppearance(r, "l")).Set("Off", ButtonAppearance(r, null))));
                f.AddKid(w);
                f.Widgets.Add(w);
            }
            f.Dict.Set("Kids", f.Kids);
            return f;
        }

        public FormField PushButton(string name, double[] rect = null, string caption = "Push", bool merged = true)
        {
            FormField f = NewTerminal("Btn", name, rect, merged);
            f.With("Ff", FormFlags.PushButton).With("DA", DefaultDA);
            double[] r = Rect(f);
            foreach (FormField w in f.Widgets)
            {
                w.With("MK", new PDict().Set("CA", caption).Set("BG", new List<object> { 0.75 }));
                w.With("AP", new PDict().Set("N", TextAppearance(r, caption, 12)));
            }
            return f;
        }

        /// <param name="options">Each is a string (the export value) or a string[2] { export, display }.</param>
        public FormField ComboBox(string name, object[] options, string value = null, bool editable = false,
            double[] rect = null, int ff = 0, string da = DefaultDA, bool merged = true)
        {
            FormField f = NewTerminal("Ch", name, rect, merged);
            f.With("Ff", FormFlags.Combo | (editable ? FormFlags.Edit : 0) | ff).With("Opt", OptArray(options)).With("V", value).With("DA", da);
            double[] r = Rect(f);
            foreach (FormField w in f.Widgets) w.With("AP", new PDict().Set("N", TextAppearance(r, DisplayOf(options, value), 12)));
            return f;
        }

        public FormField ListBox(string name, object[] options, string[] selected = null, bool multiSelect = false,
            int? topIndex = null, double[] rect = null, string da = DefaultDA, bool merged = true)
        {
            FormField f = NewTerminal("Ch", name, rect, merged, 100, 60);
            f.With("Ff", multiSelect ? (object)FormFlags.MultiSelect : null).With("Opt", OptArray(options)).With("DA", da).With("TI", topIndex);
            if (selected != null && selected.Length > 0)
            {
                f.With("V", selected.Length == 1 && !multiSelect ? (object)selected[0] : new List<object>(selected));
                var idx = new List<object>();
                for (int i = 0; i < options.Length; i++) if (Array.IndexOf(selected, ExportOf(options[i])) >= 0) idx.Add(i);
                if (multiSelect) f.With("I", idx);
            }
            double[] r = Rect(f);
            foreach (FormField w in f.Widgets)
                w.With("AP", new PDict().Set("N", TextAppearance(r, selected != null && selected.Length > 0 ? DisplayOf(options, selected[0]) : "", 12)));
            return f;
        }

        public FormField Signature(string name, double[] rect = null, bool signed = false, bool merged = true)
        {
            FormField f = NewTerminal("Sig", name, rect, merged, 150, 40);
            if (signed)
            {
                f.With("V", new PDict().Set("Type", Name.Get("Sig")).Set("Filter", Name.Get("Adobe.PPKLite"))
                    .Set("SubFilter", Name.Get("adbe.pkcs7.detached")).Set("Name", "Test Signer")
                    .Set("M", "D:20240102030405Z").Set("Contents", new Raw("<" + new string('0', 64) + ">"))
                    .Set("ByteRange", new List<object> { 0, 10, 20, 30 }));
                double[] r = Rect(f);
                foreach (FormField w in f.Widgets) w.With("AP", new PDict().Set("N", TextAppearance(r, "Signed", 10)));
            }
            return f;
        }

        // ---- build ----

        /// <summary>The object number of a field or widget.</summary>
        public int NumberOf(FormField f) { return f.Num; }

        /// <summary>
        /// Builds the PDF. The builder is left as it was, so it can be built again: the bytes are identical for the same
        /// builder state, except with AES encryption (AES-128, AES-256), which uses a random IV for every string and stream.
        /// </summary>
        public byte[] Build()
        {
            int startNum = _nextNum;
            try
            {
                return BuildCore();
            }
            finally
            {
                for (int n = startNum; n < _nextNum; n++) _objects.Remove(n);
                _nextNum = startNum;
            }
        }

        private byte[] BuildCore()
        {
            byte[] id = new byte[16];
            for (int i = 0; i < 16; i++) id[i] = (byte)(0xa0 + i);
            FormEncryptionSetup enc = _encryption == FormEncryption.None
                ? null : FormEncryptionSetup.Create(_encryption, _userPassword, _ownerPassword, id);

            // Fixed objects.
            Put(_helvNum, new PDict().Set("Type", Name.Get("Font")).Set("Subtype", Name.Get("Type1"))
                .Set("BaseFont", Name.Get("Helvetica")).Set("Encoding", Name.Get("WinAnsiEncoding")));
            Put(_zadbNum, new PDict().Set("Type", Name.Get("Font")).Set("Subtype", Name.Get("Type1")).Set("BaseFont", Name.Get("ZapfDingbats")));

            var top = new List<object>();
            foreach (FormField f in _fields) if (f.IsTop) top.Add(f);
            var acro = new PDict().Set("Fields", top);
            if (_documentResources)
            {
                acro.Set("DR", new PDict().Set("Font", new PDict().Set("Helv", Ref.Get(_helvNum, 0)).Set("ZaDb", Ref.Get(_zadbNum, 0))));
                acro.Set("DA", _documentDA);
            }
            if (_needAppearances) acro.Set("NeedAppearances", true);
            if (_sigFlags.HasValue) acro.Set("SigFlags", _sigFlags.Value);
            Put(_acroFormNum, acro);

            var kids = new List<object>();
            for (int p = 0; p < _pageNums.Count; p++)
            {
                kids.Add(Ref.Get(_pageNums[p], 0));
                int contentNum = Alloc();
                Put(contentNum, new PStream(new PDict(), _pageContent ?? ("BT /F1 14 Tf 40 " + (_pageSizes[p][1] - 40).ToString(CultureInfo.InvariantCulture) +
                    " Td (Form fixture, page " + (p + 1) + ") Tj ET"), _flateContent));
                var page = new PDict().Set("Type", Name.Get("Page")).Set("Parent", Ref.Get(2, 0))
                    .Set("MediaBox", new List<object> { 0, 0, _pageSizes[p][0], _pageSizes[p][1] })
                    .Set("Resources", new PDict().Set("Font", new PDict().Set("F1", Ref.Get(_helvNum, 0))))
                    .Set("Contents", Ref.Get(contentNum, 0));
                if (_pageAnnots[p].Count > 0) page.Set("Annots", new List<object>(_pageAnnots[p]));
                Put(_pageNums[p], page);
            }
            Put(2, new PDict().Set("Type", Name.Get("Pages")).Set("Kids", kids).Set("Count", _pageNums.Count));
            Put(1, new PDict().Set("Type", Name.Get("Catalog")).Set("Pages", Ref.Get(2, 0)).Set("AcroForm", Ref.Get(_acroFormNum, 0)));
            foreach (FormField f in _fields)
            {
                // Kids lists hold the objects themselves; they are written as references.
                if (f.Dict.Has("Kids")) f.Dict.Set("Kids", new List<object>(f.Kids));
                Put(f.Num, f.Dict);
            }

            for (int n = 1; n < _nextNum; n++)
            {
                if (!_objects.ContainsKey(n)) throw new InvalidOperationException("object " + n + " was allocated but never defined");
            }

            return _xrefStream ? WriteXrefStream(enc, id) : WriteClassic(enc, id);
        }

        // ---- writing ----

        private byte[] WriteClassic(FormEncryptionSetup enc, byte[] id)
        {
            var ms = new MemoryStream();
            Emit(ms, "%PDF-1.7\n%\u00e2\u00e3\u00cf\u00d3\n");
            var offsets = new Dictionary<int, long>();
            foreach (KeyValuePair<int, object> kv in _objects)
            {
                offsets[kv.Key] = ms.Position;
                Emit(ms, kv.Key + " 0 obj\n");
                byte[] body = ObjectBytes(kv.Key, kv.Value, enc, true);
                ms.Write(body, 0, body.Length);
                Emit(ms, "\nendobj\n");
            }
            int size = _nextNum;
            long xref = ms.Position;
            var sb = new StringBuilder("xref\n0 " + size + "\n0000000000 65535 f\r\n");
            for (int n = 1; n < size; n++) sb.Append(offsets[n].ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n\r\n");
            sb.Append("trailer\n");
            PdfWriter.Write(sb, TrailerDict(size, id, enc), null);
            sb.Append("\nstartxref\n").Append(xref).Append("\n%%EOF\n");
            Emit(ms, sb.ToString());
            return ms.ToArray();
        }

        private byte[] WriteXrefStream(FormEncryptionSetup enc, byte[] id)
        {
            var ms = new MemoryStream();
            Emit(ms, "%PDF-1.7\n%\u00e2\u00e3\u00cf\u00d3\n");

            // Object stream members: every plain dictionary except the catalog and the page tree.
            var members = new List<int>();
            if (_objectStreams)
            {
                foreach (KeyValuePair<int, object> kv in _objects)
                    if (kv.Value is PDict && kv.Key > 2) members.Add(kv.Key);
            }
            int objStmNum = members.Count > 0 ? Alloc() : 0;
            int xrefNum = Alloc();
            int size = _nextNum;

            var entries = new long[size][];
            entries[0] = new long[] { 0, 0, 65535 };
            foreach (KeyValuePair<int, object> kv in _objects)
            {
                if (members.Contains(kv.Key))
                {
                    entries[kv.Key] = new long[] { 2, objStmNum, members.IndexOf(kv.Key) };
                    continue;
                }
                entries[kv.Key] = new long[] { 1, ms.Position, 0 };
                Emit(ms, kv.Key + " 0 obj\n");
                byte[] body = ObjectBytes(kv.Key, kv.Value, enc, true);
                ms.Write(body, 0, body.Length);
                Emit(ms, "\nendobj\n");
            }

            if (objStmNum > 0)
            {
                var header = new StringBuilder();
                var bodies = new StringBuilder();
                foreach (int m in members)
                {
                    header.Append(m).Append(' ').Append(bodies.Length).Append(' ');
                    PdfWriter.Write(bodies, _objects[m], null);
                    bodies.Append('\n');
                }
                string data = header.ToString() + bodies;
                var d = new PDict().Set("Type", Name.Get("ObjStm")).Set("N", members.Count).Set("First", header.Length);
                entries[objStmNum] = new long[] { 1, ms.Position, 0 };
                Emit(ms, objStmNum + " 0 obj\n");
                byte[] body = StreamBytes(objStmNum, new PStream(d, data, true), enc);
                ms.Write(body, 0, body.Length);
                Emit(ms, "\nendobj\n");
            }

            long xrefPos = ms.Position;
            entries[xrefNum] = new long[] { 1, xrefPos, 0 };
            var raw = new MemoryStream();
            foreach (long[] e in entries)
            {
                raw.WriteByte((byte)e[0]);
                raw.WriteByte((byte)(e[1] >> 24)); raw.WriteByte((byte)(e[1] >> 16)); raw.WriteByte((byte)(e[1] >> 8)); raw.WriteByte((byte)e[1]);
                raw.WriteByte((byte)(e[2] >> 8)); raw.WriteByte((byte)e[2]);
            }
            PDict xd = TrailerDict(size, id, enc);
            xd.Set("Type", Name.Get("XRef")).Set("W", new List<object> { 1, 4, 2 }).Set("Index", new List<object> { 0, size });
            byte[] z = PdfWriter.Zlib(raw.ToArray());
            xd.Set("Filter", Name.Get("FlateDecode")).Set("Length", z.Length);
            var sb = new StringBuilder(xrefNum + " 0 obj\n");
            PdfWriter.Write(sb, xd, null);
            sb.Append("\nstream\n");
            Emit(ms, sb.ToString());
            ms.Write(z, 0, z.Length);
            Emit(ms, "\nendstream\nendobj\nstartxref\n" + xrefPos + "\n%%EOF\n");
            return ms.ToArray();
        }

        private PDict TrailerDict(int size, byte[] id, FormEncryptionSetup enc)
        {
            var t = new PDict().Set("Size", size).Set("Root", Ref.Get(1, 0))
                .Set("ID", new List<object> { new Raw(PdfWriter.Hex(id)), new Raw(PdfWriter.Hex(id)) });
            if (enc != null) t.Set("Encrypt", enc.EncryptDict);
            return t;
        }

        private byte[] ObjectBytes(int num, object obj, FormEncryptionSetup enc, bool encryptStrings)
        {
            PStream s = obj as PStream;
            if (s != null) return StreamBytes(num, s, enc);
            Func<string, string> encrypt = null;
            if (enc != null && encryptStrings)
            {
                CipherTransform t = enc.Factory.CreateCipherTransform(num, 0);
                encrypt = delegate(string str) { return t.EncryptString(str); };
            }
            var sb = new StringBuilder();
            PdfWriter.Write(sb, obj, encrypt);
            return PdfWriter.Latin1(sb.ToString());
        }

        private byte[] StreamBytes(int num, PStream s, FormEncryptionSetup enc)
        {
            byte[] data = s.Flate ? PdfWriter.Zlib(s.Data) : s.Data;
            Func<string, string> encrypt = null;
            if (enc != null)
            {
                CipherTransform t = enc.Factory.CreateCipherTransform(num, 0);
                encrypt = delegate(string str) { return t.EncryptString(str); };
                data = PdfWriter.Latin1(t.EncryptStream(CoreUtils.BytesToString(data), new Dict(null)));
            }
            PDict d = new PDict();
            foreach (KeyValuePair<string, object> kv in s.Dict) d.Set(kv.Key, kv.Value);
            if (s.Flate) d.Set("Filter", Name.Get("FlateDecode"));
            d.Set("Length", data.Length);
            var sb = new StringBuilder();
            PdfWriter.Write(sb, d, encrypt);
            sb.Append("\nstream\n");
            byte[] head = PdfWriter.Latin1(sb.ToString());
            byte[] tail = PdfWriter.Latin1("\nendstream");
            var all = new byte[head.Length + data.Length + tail.Length];
            Buffer.BlockCopy(head, 0, all, 0, head.Length);
            Buffer.BlockCopy(data, 0, all, head.Length, data.Length);
            Buffer.BlockCopy(tail, 0, all, head.Length + data.Length, tail.Length);
            return all;
        }

        private static void Emit(System.IO.Stream ms, string latin1)
        {
            byte[] b = PdfWriter.Latin1(latin1);
            ms.Write(b, 0, b.Length);
        }

        // ---- helpers ----

        private int Alloc() { return _nextNum++; }
        private void Put(int num, object obj) { _objects[num] = obj; }

        private FormField NewField(string name)
        {
            var f = new FormField { Num = Alloc(), Name = name, Page = -1 };
            if (name != null) f.Dict.Set("T", name);
            _fields.Add(f);
            return f;
        }

        private FormField NewWidget(double[] rect, double w, double h)
        {
            var f = NewField(null);
            f.Dict.Set("Type", Name.Get("Annot")).Set("Subtype", Name.Get("Widget"))
                .Set("Rect", ToList(rect ?? NextRect(w, h))).Set("F", FormFlags.AnnotPrint)
                .Set("P", Ref.Get(_pageNums[_currentPage], 0));
            f.Page = _currentPage;
            f.IsTop = false;
            f.Widgets.Add(f);
            _pageAnnots[_currentPage].Add(f);
            return f;
        }

        private FormField NewTerminal(string ft, string name, double[] rect, bool merged, double w = 150, double h = 20)
        {
            if (merged)
            {
                FormField f = NewWidget(rect, w, h);
                f.IsTop = true;
                f.Name = name;
                f.Dict.Set("T", name).Set("FT", Name.Get(ft));
                return f;
            }
            FormField field = NewField(name);
            field.Dict.Set("FT", Name.Get(ft));
            FormField widget = NewWidget(rect, w, h);
            field.AddKid(widget);
            field.Widgets.Clear();
            field.Widgets.Add(widget);
            field.Dict.Set("Kids", field.Kids);
            return field;
        }

        private double[] NextRect(double w, double h)
        {
            // Fields go down the page, each below the one before it; when the next one would leave the bottom margin a new
            // column starts (180 points to the right).
            double top = _pageSizes[_currentPage][1] - 80;
            if (_used > 0 && top - _used - h < 40)
            {
                _column++;
                _used = 0;
            }
            double y = top - _used;
            _used += h + 14;
            double x = 40.0 + _column * 180;
            return new[] { x, y - h, x + w, y };
        }

        private static double[] Rect(FormField f)
        {
            FormField w = f.Widgets.Count > 0 ? f.Widgets[0] : f;
            var l = (List<object>)w.Dict.Get("Rect");
            return new[] { Convert.ToDouble(l[0]), Convert.ToDouble(l[1]), Convert.ToDouble(l[2]), Convert.ToDouble(l[3]) };
        }

        private static List<object> ToList(double[] a)
        {
            var l = new List<object>();
            foreach (double d in a) l.Add(d);
            return l;
        }

        private Ref TextAppearance(double[] r, string text, double size)
        {
            var d = new PDict().Set("Type", Name.Get("XObject")).Set("Subtype", Name.Get("Form"))
                .Set("BBox", new List<object> { 0, 0, r[2] - r[0], r[3] - r[1] })
                .Set("Resources", new PDict().Set("Font", new PDict().Set("Helv", Ref.Get(_helvNum, 0))));
            string content = "/Tx BMC q BT /Helv " + PdfWriter.Number(size) + " Tf 0 g 2 4 Td " + PdfWriter.String(text, null) + " Tj ET Q EMC";
            int sn = Alloc(); Put(sn, new PStream(d, content, _flateContent)); return Ref.Get(sn, 0);
        }

        private Ref ButtonAppearance(double[] r, string zapfChar)
        {
            var d = new PDict().Set("Type", Name.Get("XObject")).Set("Subtype", Name.Get("Form"))
                .Set("BBox", new List<object> { 0, 0, r[2] - r[0], r[3] - r[1] })
                .Set("Resources", new PDict().Set("Font", new PDict().Set("ZaDb", Ref.Get(_zadbNum, 0))));
            string content = zapfChar == null ? "q Q" : "q BT /ZaDb 12 Tf 0 g 2 2 Td (" + zapfChar + ") Tj ET Q";
            int sn = Alloc(); Put(sn, new PStream(d, content, _flateContent)); return Ref.Get(sn, 0);
        }

        private static List<object> OptArray(object[] options)
        {
            var l = new List<object>();
            foreach (object o in options)
            {
                string[] pair = o as string[];
                if (pair != null) l.Add(new List<object> { pair[0], pair[1] });
                else l.Add((string)o);
            }
            return l;
        }

        internal static string ExportOf(object option)
        {
            string[] pair = option as string[];
            return pair != null ? pair[0] : (string)option;
        }

        private static string DisplayOf(object[] options, string value)
        {
            if (value == null) return "";
            foreach (object o in options)
            {
                if (ExportOf(o) == value) { string[] p = o as string[]; return p != null ? p[1] : value; }
            }
            return value;
        }
    }
}
