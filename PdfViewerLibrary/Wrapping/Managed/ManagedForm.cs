using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using PdfViewerLibrary.Args;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document.Annotations;
using PdfViewerLibrary.Engine.Forms;
using PdfViewerLibrary.Engine.Writing;
using PdfViewerLibrary.Enums;

namespace PdfViewerLibrary.Wrapping.Managed
{
    /// <summary>
    /// The <see cref="IPdfForm" /> of one <see cref="PdfWrapper" />, over the engine's <see cref="AcroForm" />. The object
    /// lives as long as the wrapper: it is bound to the loaded document and rebound when the document is reloaded after a
    /// save or another document is loaded. Fields and widgets handed out earlier find their engine objects again after a
    /// reload (<see cref="Generation" />) and refuse to work after another document was loaded (<see cref="Epoch" />).
    /// Every engine access takes the gate and then <see cref="ManagedPages.SyncRoot" /> of the document, as rendering does;
    /// events are raised after both are released.
    /// </summary>
    internal sealed class ManagedForm : IPdfForm
    {
        // Field flags that PdfFormFieldKind already expresses: Radio, PushButton, Combo.
        private const int KindFlags = (1 << 15) | (1 << 16) | (1 << 17);

        private readonly object _gate = new object();
        private readonly PdfWrapper _wrapper;
        private ManagedDocument _document;
        private int _generation;
        private int _epoch;
        private List<AcroFormField> _engineFields;
        private List<ManagedFormField> _fields;

        public ManagedForm(PdfWrapper wrapper)
        {
            _wrapper = wrapper;
        }

        public event EventHandler<PdfFormFieldChangedArgs> FieldChanged;

        public event EventHandler<PdfFormSubmitArgs> SubmitRequested;

        /// <summary>
        /// Raised after a save and after a reset, outside every lock: both can change <see cref="IsModified" /> without a
        /// field change event, and the control follows it to keep the Save button and the dirty state right.
        /// </summary>
        internal event EventHandler ModifiedStateChanged;

        internal int Generation => _generation;

        internal int Epoch => _epoch;

        public bool HasForm
        {
            get { return Read(form => form != null && FieldsOf(form).Count > 0, false); }
        }

        public bool IsModified
        {
            get { return Read(form => form != null && form.IsModified, false); }
        }

        public bool HasXfa
        {
            get { return Read(form => form != null && form.HasXfa, false); }
        }

        public IList<IPdfFormField> Fields
        {
            get { return Read(form => form == null ? new List<IPdfFormField>() : FieldWrappers(form).Cast<IPdfFormField>().ToList(), new List<IPdfFormField>()); }
        }

        public IPdfFormField GetField(string fullName)
        {
            if (fullName == null)
            {
                return null;
            }

            return Read(form => form == null ? null : FieldWrappers(form).FirstOrDefault(f => f.FullNameCache == fullName), null);
        }

        /// <summary>The /Tabs entry of a page (<c>R</c>, <c>C</c> or <c>S</c>), or <c>null</c> without one. The viewer follows it for Tab.</summary>
        internal string GetPageTabOrder(int page)
        {
            return Read(form =>
            {
                if (_document == null || page < 1 || page > _document.PageCount)
                {
                    return null;
                }

                try
                {
                    var name = _document.Catalog.GetPage(page - 1).PageDict.Get("Tabs") as Name;
                    return name == null ? null : name.Value;
                }
                catch (Exception ex) when (ManagedDocument.IsRecoverable(ex))
                {
                    return null;
                }
            }, null);
        }

        public IList<IPdfFormWidget> GetWidgets(int page)
        {
            return Read(form => WidgetsOfPage(form, page), new List<IPdfFormWidget>());
        }

        public void Reset()
        {
            ResetFields(null, false);
        }

        public void Reset(IEnumerable<string> fullNames, bool exclude)
        {
            if (fullNames == null)
            {
                throw new ArgumentNullException(nameof(fullNames));
            }

            ResetFields(fullNames.ToList(), exclude);
        }

        public bool ActivateWidget(IPdfFormWidget widget)
        {
            if (widget == null)
            {
                throw new ArgumentNullException(nameof(widget));
            }

            var managed = widget as ManagedFormWidget;
            if (managed == null || managed.Owner != this)
            {
                throw new ArgumentException("The widget does not belong to this form.", nameof(widget));
            }

            PdfFormSubmitArgs submit = null;
            List<Change> changes = null;
            var carriedOut = false;
            lock (_gate)
            {
                var field = Resolve(managed.FieldWrapper);
                if (field.Kind != AcroFormFieldKind.PushButton)
                {
                    return false;
                }

                lock (_document.Pages.SyncRoot)
                {
                    var form = _document.File.AcroForm;
                    var action = FormActions.ParseWidget(field.Widgets[managed.Index].Dict);
                    if (action.Kind == FormActionKind.ResetForm)
                    {
                        carriedOut = true;
                        if (form.FormFillingAllowed)
                        {
                            changes = ApplyReset(form, action.Fields, !action.Include);
                        }
                    }
                    else if (action.Kind == FormActionKind.SubmitForm)
                    {
                        carriedOut = true;
                        submit = new PdfFormSubmitArgs(action.Url, action.Flags, CollectSubmitValues(form, action));
                    }
                }
            }

            Publish(changes);
            if (submit != null)
            {
                SubmitRequested?.Invoke(this, submit);
            }

            return carriedOut;
        }

        public void Save(string fileName, PdfFormSaveOptions options)
        {
            if (string.IsNullOrEmpty(fileName))
            {
                throw new ArgumentException("The file name is missing.", nameof(fileName));
            }

            SaveCore(options, bytes => WriteFile(fileName, bytes));
        }

        public void Save(System.IO.Stream stream, PdfFormSaveOptions options)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            SaveCore(options, bytes =>
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush();
            });
        }

        /// <summary>Binds the form to a loaded document (or to none); a different document invalidates the old fields.</summary>
        internal void Rebind(ManagedDocument document, bool sameDocument)
        {
            lock (_gate)
            {
                _document = document;
                _generation++;
                if (!sameDocument)
                {
                    _epoch++;
                }

                _engineFields = null;
                _fields = null;
            }
        }

        // ---- access ----

        // Runs the read with the engine form (null without one) under the gate and the document lock.
        private T Read<T>(Func<AcroForm, T> read, T fallback)
        {
            lock (_gate)
            {
                var document = _document;
                if (document == null)
                {
                    return fallback;
                }

                lock (document.Pages.SyncRoot)
                {
                    return read(FormOf(document));
                }
            }
        }

        private static AcroForm FormOf(ManagedDocument document)
        {
            try
            {
                return document.File.AcroForm;
            }
            catch (Exception ex) when (ManagedDocument.IsRecoverable(ex))
            {
                return null;
            }
        }

        // The terminal fields of the engine that the library can show: those with a known type.
        private List<AcroFormField> FieldsOf(AcroForm form)
        {
            if (_engineFields == null)
            {
                _engineFields = form.Fields.Where(f => f.Kind != AcroFormFieldKind.Unknown).ToList();
            }

            return _engineFields;
        }

        private List<ManagedFormField> FieldWrappers(AcroForm form)
        {
            if (_fields == null)
            {
                var engine = FieldsOf(form);
                _fields = new List<ManagedFormField>();
                for (var i = 0; i < engine.Count; i++)
                {
                    _fields.Add(new ManagedFormField(this, i, engine[i], _generation, _epoch));
                }
            }

            return _fields;
        }

        // The engine field of a wrapper, found again after a reload of the same document. Called under the gate.
        internal AcroFormField Resolve(ManagedFormField field)
        {
            if (field.Generation == _generation)
            {
                return field.Engine;
            }

            if (field.Epoch != _epoch || _document == null)
            {
                throw new InvalidOperationException("The field belongs to a document that is no longer loaded.");
            }

            lock (_document.Pages.SyncRoot)
            {
                var form = FormOf(_document);
                var list = form == null ? null : FieldsOf(form);
                if (list == null || field.Index >= list.Count || list[field.Index].FullName != field.FullNameCache)
                {
                    throw new InvalidOperationException("The field is no longer in the document.");
                }

                field.Rebind(list[field.Index], _generation);
                return field.Engine;
            }
        }

        internal T ReadField<T>(ManagedFormField field, Func<AcroForm, AcroFormField, T> read)
        {
            lock (_gate)
            {
                var engine = Resolve(field);
                lock (_document.Pages.SyncRoot)
                {
                    return read(_document.File.AcroForm, engine);
                }
            }
        }

        internal T ReadWidget<T>(ManagedFormWidget widget, Func<AcroForm, FieldWidget, T> read)
        {
            return ReadField(widget.FieldWrapper, (form, field) => read(form, field.Widgets[widget.Index]));
        }

        private List<IPdfFormWidget> WidgetsOfPage(AcroForm form, int page)
        {
            var result = new List<IPdfFormWidget>();
            if (form == null || page < 1 || page > _document.PageCount)
            {
                return result;
            }

            // The order of the page's annotations; widgets without a reference (inline) come last, in field order.
            var order = new Dictionary<string, int>();
            foreach (var annotation in _document.Catalog.GetPage(page - 1).Annotations)
            {
                var reference = annotation as Ref;
                if (reference != null && !order.ContainsKey(reference.ToString()))
                {
                    order.Add(reference.ToString(), order.Count);
                }
            }

            var found = new List<KeyValuePair<int, IPdfFormWidget>>();
            foreach (var field in FieldWrappers(form))
            {
                var widgets = field.EngineWidgetsUnderLock();
                for (var i = 0; i < widgets.Count; i++)
                {
                    if (widgets[i].PageIndex != page - 1)
                    {
                        continue;
                    }

                    int position;
                    var key = widgets[i].Ref == null ? null : widgets[i].Ref.ToString();
                    if (key == null || !order.TryGetValue(key, out position))
                    {
                        position = int.MaxValue;
                    }

                    found.Add(new KeyValuePair<int, IPdfFormWidget>(position, field.WidgetWrapper(i)));
                }
            }

            result.AddRange(found.OrderBy(pair => pair.Key).Select(pair => pair.Value));
            return result;
        }

        // ---- values ----

        /// <summary>The selected values of a field as the library shows them: one per selection, none for "".</summary>
        internal static List<string> ValuesOf(AcroForm form, AcroFormField field)
        {
            var value = form.GetValue(field);
            var many = value as string[];
            if (many != null)
            {
                return new List<string>(many);
            }

            var text = value as string;
            return string.IsNullOrEmpty(text) ? new List<string>() : new List<string> { text };
        }

        internal static bool IsReadOnly(AcroForm form, AcroFormField field)
        {
            return field.ReadOnly || !form.FormFillingAllowed;
        }

        /// <summary>Changes a field and raises FieldChanged when its values differ afterwards.</summary>
        internal void SetField(ManagedFormField field, Action<AcroForm, AcroFormField> set)
        {
            List<string> before;
            List<string> after;
            HashSet<int> pages;
            lock (_gate)
            {
                var engine = Resolve(field);
                lock (_document.Pages.SyncRoot)
                {
                    var form = _document.File.AcroForm;
                    if (IsReadOnly(form, engine))
                    {
                        throw new InvalidOperationException("The field \"" + engine.FullName + "\" is read-only.");
                    }

                    before = ValuesOf(form, engine);
                    set(form, engine);
                    after = ValuesOf(form, engine);
                    pages = PagesOf(engine);
                }
            }

            if (!before.SequenceEqual(after))
            {
                Publish(new List<Change> { new Change(field, before, after, pages) });
            }
        }

        private static HashSet<int> PagesOf(AcroFormField engine)
        {
            var pages = new HashSet<int>();
            foreach (var widget in engine.Widgets)
            {
                if (widget.PageIndex >= 0)
                {
                    pages.Add(widget.PageIndex + 1);
                }
            }

            return pages;
        }

        private sealed class Change
        {
            public Change(ManagedFormField field, List<string> before, List<string> after, HashSet<int> pages)
            {
                Field = field;
                Before = before;
                After = after;
                Pages = pages;
            }

            public ManagedFormField Field { get; }

            public List<string> Before { get; }

            public List<string> After { get; }

            public HashSet<int> Pages { get; }
        }

        private void ResetFields(List<string> names, bool exclude)
        {
            List<Change> changes = null;
            lock (_gate)
            {
                if (_document == null)
                {
                    return;
                }

                lock (_document.Pages.SyncRoot)
                {
                    var form = FormOf(_document);
                    if (form != null && form.FormFillingAllowed)
                    {
                        changes = ApplyReset(form, names, exclude);
                    }
                }
            }

            Publish(changes);
            ModifiedStateChanged?.Invoke(this, EventArgs.Empty);
        }

        // Called under the gate and the document lock. Returns what changed; the caller publishes it after unlocking.
        private List<Change> ApplyReset(AcroForm form, List<string> names, bool exclude)
        {
            var wrappers = FieldWrappers(form);
            var engine = FieldsOf(form);
            var before = engine.Select(f => ValuesOf(form, f)).ToList();
            form.ResetForm(names, exclude);
            var changes = new List<Change>();
            for (var i = 0; i < engine.Count; i++)
            {
                var after = ValuesOf(form, engine[i]);
                if (!before[i].SequenceEqual(after))
                {
                    changes.Add(new Change(wrappers[i], before[i], after, PagesOf(engine[i])));
                }
            }

            return changes;
        }

        // Drops the render caches of the pages, then raises FieldChanged for each change; outside every lock.
        private void Publish(List<Change> changes)
        {
            if (changes == null || changes.Count == 0)
            {
                return;
            }

            _wrapper?.InvalidatePages(changes.SelectMany(c => c.Pages));
            var handler = FieldChanged;
            if (handler == null)
            {
                return;
            }

            foreach (var change in changes)
            {
                handler(this, new PdfFormFieldChangedArgs(change.Field, change.Before, change.After));
            }
        }

        private static IDictionary<string, IList<string>> CollectSubmitValues(AcroForm form, FormAction action)
        {
            var result = new Dictionary<string, IList<string>>();
            foreach (var field in form.Fields)
            {
                if (field.Kind == AcroFormFieldKind.Unknown || field.Kind == AcroFormFieldKind.PushButton
                    || field.Kind == AcroFormFieldKind.Signature
                    || (field.Flags & (int) PdfFormFieldFlags.NoExport) != 0
                    || result.ContainsKey(field.FullName))
                {
                    continue;
                }

                if (action.Fields != null && IsListed(field.FullName, action.Fields) != action.Include)
                {
                    continue;
                }

                var values = ValuesOf(form, field);
                if (values.Count == 0)
                {
                    if (!action.IncludeNoValueFields)
                    {
                        continue;
                    }

                    values.Add(string.Empty);
                }

                result.Add(field.FullName, values);
            }

            return result;
        }

        private static bool IsListed(string fullName, List<string> names)
        {
            return names.Any(n => fullName == n || fullName.StartsWith(n + ".", StringComparison.Ordinal));
        }

        // ---- saving ----

        private void SaveCore(PdfFormSaveOptions options, Action<byte[]> write)
        {
            options = options ?? new PdfFormSaveOptions();
            lock (_gate)
            {
                var document = _document;
                if (document == null)
                {
                    throw new InvalidOperationException("No document is loaded.");
                }

                byte[] bytes;
                lock (document.Pages.SyncRoot)
                {
                    var form = FormOf(document);
                    if (form == null)
                    {
                        bytes = (byte[]) PdfDocumentWriter.GetOriginalBytes(document.File).Clone();
                    }
                    else if (options.Flatten)
                    {
                        bytes = form.Save(document.File, new FormSaveOptions { Flatten = true, IncludeSignatures = options.IncludeSignatures });
                    }
                    else
                    {
                        bytes = form.Save(document.File);
                    }
                }

                write(bytes);
                _wrapper?.ReloadSaved(bytes);
            }

            ModifiedStateChanged?.Invoke(this, EventArgs.Empty);
        }

        // Writes through a temporary file in the same folder, then replaces the target (as the engine writer does).
        private static void WriteFile(string fileName, byte[] bytes)
        {
            var full = Path.GetFullPath(fileName);
            var temp = Path.Combine(Path.GetDirectoryName(full), Path.GetFileName(full) + "." + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllBytes(temp, bytes);
                if (File.Exists(full))
                {
                    File.Replace(temp, full, null);
                }
                else
                {
                    File.Move(temp, full);
                }
            }
            catch
            {
                try
                {
                    if (File.Exists(temp))
                    {
                        File.Delete(temp);
                    }
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }

                throw;
            }
        }
    }
}
