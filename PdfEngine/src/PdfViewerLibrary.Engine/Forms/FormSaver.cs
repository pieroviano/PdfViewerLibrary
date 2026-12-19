// Ported from pdf.js src/core/annotation.js (WidgetAnnotation.save, setValue, _setMKDict, #createAppearanceStream,
// ChoiceWidgetAnnotation.amendSavedDict, ButtonWidgetAnnotation.save, _saveCheckbox, _saveRadioButton), src/core/document.js
// (Page.save), src/core/worker.js (saveDocument: the needAppearances decision) and src/core/writer.js (updateAcroform)
// (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// What it does: turns the values set through <see cref="AcroForm.SetValue(string, object)"/> into the objects of an incremental
// update: the field dictionary with /V (on the field when the widget is a kid), /AS for buttons, /I for choices, /MK, /M, and a
// new /AP /N appearance stream (a new object) with the field resources. When a text cannot be encoded by the font of a field
// the appearance is left out and /NeedAppearances true is written to the AcroForm. The Writing/ classes write the update.
//
// Deviation: when the last radio button of a group is switched off pdf.js leaves the group's /V as it was; here /V becomes /Off.
// Left out: the XFA datasets, noView/noPrint flags of the storage (the flattening is in FormFlattener.cs), signatures. Deviation: pdf.js only updates
// the AcroForm when it is an indirect object; an inlined /AcroForm is updated through a new catalog object here.
using System;
using System.Collections.Generic;
using System.IO;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Writing;

namespace PdfViewerLibrary.Engine.Forms
{
    public sealed partial class AcroForm
    {
        /// <summary>
        /// The incremental update for the values set through the API: new and replaced objects, with a reference allocator that
        /// starts after the objects of <paramref name="file"/>. Empty (Count 0) when nothing was changed. The widgets are
        /// saved in the order of the field tree.
        /// </summary>
        public PdfChangeSet CreateChangeSet(PdfFile file)
        {
            return CreateChangeSet(file, null);
        }

        /// <summary>As <see cref="CreateChangeSet(PdfFile)"/>, optionally flattening the form (see <see cref="FormSaveOptions"/>).</summary>
        public PdfChangeSet CreateChangeSet(PdfFile file, FormSaveOptions options)
        {
            if (file == null) throw new ArgumentNullException("file");
            if (!ReferenceEquals(file.Catalog, Catalog)) throw new ArgumentException("The file is not the document of this form.", "file");
            var changes = new PdfChangeSet(file);
            CreateChanges(file, changes, options);
            return changes;
        }

        /// <summary>Adds the changes of the form to <paramref name="changes"/> (the document must be the one of the form).</summary>
        public void CreateChanges(PdfFile file, PdfChangeSet changes)
        {
            CreateChanges(file, changes, null);
        }

        /// <summary>As <see cref="CreateChanges(PdfFile, PdfChangeSet)"/>, optionally flattening the form (see <see cref="FormSaveOptions"/>).</summary>
        public void CreateChanges(PdfFile file, PdfChangeSet changes, FormSaveOptions options)
        {
            if (file == null) throw new ArgumentNullException("file");
            if (changes == null) throw new ArgumentNullException("changes");
            if (!ReferenceEquals(file.Catalog, Catalog)) throw new ArgumentException("The file is not the document of this form.", "file");

            FlattenPlan plan = options != null && options.Flatten ? FormFlattener.Plan(this, file, options) : null;
            CreateValueChanges(file, changes, plan != null ? plan.FlattenedIds : null);
            if (plan != null) FormFlattener.Apply(this, file, changes, plan, options);
        }

        // The values of the store as changed objects; widgets in `skip` are flattened and need no saved value.
        private void CreateValueChanges(PdfFile file, PdfChangeSet changes, HashSet<string> skip)
        {
            var remaining = new Dictionary<string, FormValueEntry>();
            foreach (KeyValuePair<string, FormValueEntry> kv in Entries()) remaining[kv.Key] = kv.Value;
            if (remaining.Count == 0) return;

            bool needAppearances = false;
            foreach (AcroFormField field in Fields)
            {
                foreach (FieldWidget w in field.Widgets)
                {
                    WidgetAnnotation a = w.Annotation;
                    FormValueEntry entry;
                    if (a == null || !remaining.TryGetValue(a.Id, out entry)) continue;
                    remaining.Remove(a.Id);
                    if (skip != null && skip.Contains(a.Id)) continue;
                    needAppearances |= a.SaveInto(changes, entry, file.Xref);
                }
            }
            if (remaining.Count > 0)
            {
                foreach (FieldWidget w in OrphanWidgets)
                {
                    WidgetAnnotation a = w.Annotation;
                    FormValueEntry entry;
                    if (a == null || !remaining.TryGetValue(a.Id, out entry)) continue;
                    remaining.Remove(a.Id);
                    if (skip != null && skip.Contains(a.Id)) continue;
                    needAppearances |= a.SaveInto(changes, entry, file.Xref);
                }
            }
            if (changes.Count == 0 || !needAppearances) return;

            // pdf.js updateAcroform: /NeedAppearances true, so the viewers that open the file draw the fields themselves.
            Dict updated = Dict.Clone();
            updated.Set("NeedAppearances", true);
            if (Ref != null)
            {
                changes.Put(Ref, updated);
                return;
            }
            Ref catalogRef = file.Trailer.GetRaw("Root") as Ref;
            Dict catalogDict = file.Root;
            if (catalogRef == null || catalogDict == null) return;
            Dict catalogCopy = catalogDict.Clone();
            catalogCopy.Set("AcroForm", updated);
            changes.Put(catalogRef, catalogCopy);
        }

        /// <summary>The document bytes with the changes of the form appended as an incremental update (the original bytes when there are none).</summary>
        public byte[] Save(PdfFile file)
        {
            return Save(file, (FormSaveOptions)null);
        }

        /// <summary>As <see cref="Save(PdfFile)"/>, optionally flattening the form.</summary>
        public byte[] Save(PdfFile file, FormSaveOptions options)
        {
            PdfChangeSet changes = CreateChangeSet(file, options);
            return PdfDocumentWriter.SaveIncremental(file, PdfDocumentWriter.GetOriginalBytes(file), changes);
        }

        /// <summary>Saves the document with the changes of the form to <paramref name="path"/> (see <see cref="PdfDocumentWriter.SaveToFile(PdfFile, PdfChangeSet, string)"/>).</summary>
        public void Save(PdfFile file, string path)
        {
            Save(file, path, null);
        }

        /// <summary>As <see cref="Save(PdfFile, string)"/>, optionally flattening the form.</summary>
        public void Save(PdfFile file, string path, FormSaveOptions options)
        {
            PdfChangeSet changes = CreateChangeSet(file, options);
            PdfDocumentWriter.SaveToFile(file, PdfDocumentWriter.GetOriginalBytes(file), changes, path);
        }
    }

    public partial class WidgetAnnotation
    {
        private static Func<DateTime> _clock = () => DateTime.UtcNow;

        /// <summary>The clock of the /M modification dates the saved dictionaries get (replaced by tests).</summary>
        internal static Func<DateTime> Clock
        {
            get { return _clock; }
            set { _clock = value ?? (() => DateTime.UtcNow); }
        }

        private static string NewModificationDate()
        {
            return "D:" + FormUtils.GetModificationDate(_clock());
        }

        /// <summary>
        /// pdf.js save of the widget types: adds the changed objects to <paramref name="changes"/>; true when the appearance could
        /// not be written and /NeedAppearances must be set on the AcroForm.
        /// </summary>
        internal bool SaveInto(PdfChangeSet changes, FormValueEntry entry, IXRef xref)
        {
            if (entry == null || Ref == null) return false;
            var button = this as ButtonWidgetAnnotation;
            if (button != null)
            {
                if (button.CheckBox) SaveCheckbox(button, changes, entry, xref);
                else if (button.RadioButton) SaveRadioButton(button, changes, entry, xref);
                return false;
            }
            if (!HasText) return false;
            return SaveText(changes, entry, xref);
        }

        // pdf.js WidgetAnnotation.setValue: the value goes to the field dictionary; a widget that is a kid of a field gives it to
        // the parent (once). Returns the dictionary of the parent when this call changed it.
        private Dict SetValueInto(Dict dict, object value, IXRef xref, PdfChangeSet changes)
        {
            Ref parentRef;
            Dict parentDict = FormUtils.GetParentToUpdate(dict, Ref, xref, out parentRef);
            if (parentDict == null)
            {
                dict.Set("V", value);
            }
            else if (!changes.Contains(parentRef))
            {
                Dict newParentDict = parentDict.Clone();
                newParentDict.Set("V", value);
                changes.Put(parentRef, newParentDict);
                return newParentDict;
            }
            return null;
        }

        // pdf.js _setMKDict: the rotation and the colours of /MK (the other entries, /CA for example, are kept).
        private void SetMKDict(Dict dict, int rotation)
        {
            var oldMK = dict.Get("MK") as Dict;
            Dict mk = oldMK != null ? oldMK.Clone() : new Dict(null);
            if (rotation != 0) mk.Set("R", rotation);
            else mk.Delete("R");
            mk.SetIfArray("BC", DefaultAppearanceUtils.GetPdfColorArray(BorderColor));
            mk.SetIfArray("BG", DefaultAppearanceUtils.GetPdfColorArray(BackgroundColor));
            if (mk.Size > 0) dict.Set("MK", mk);
            else dict.Delete("MK");
        }

        private static object EncodeValue(object value)
        {
            var s = value as string;
            if (s != null) return FormUtils.StringToAsciiOrUtf16BE(s);
            var list = new List<object>();
            foreach (string item in ValuesOf(value)) list.Add(FormUtils.StringToAsciiOrUtf16BE(item));
            return list;
        }

        // pdf.js ChoiceWidgetAnnotation.amendSavedDict: /I when it was there or when the selection is not the first matches of the value.
        private void AmendSavedDict(FormValueEntry entry, Dict dict)
        {
            var choice = this as ChoiceWidgetAnnotation;
            if (choice == null) return;
            IList<int> indices = GetSelectedIndices(choice, entry);
            object value = entry != null && entry.Value != null ? entry.Value : choice.FieldValue;
            IList<int> byValue = ChoiceWidgetAnnotation.GetOptionIndices(choice.Options, ValuesOf(value), null);
            if (choice.HasIndices || !SameInts(indices, byValue))
            {
                var list = new List<object>();
                foreach (int i in indices) list.Add(i);
                dict.Set("I", list);
            }
        }

        private static bool SameInts(IList<int> a, IList<int> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
            return true;
        }

        private bool SaveText(PdfChangeSet changes, FormValueEntry entry, IXRef xref)
        {
            int? entryRotation = entry.Rotation;
            // The value is what the file already says: nothing to save.
            if (AcroForm.MatchesDocument(this, entry)) return false;
            object value = entry.Value ?? FieldValue;
            int rotation = entryRotation.HasValue ? entryRotation.Value : Rotation;

            AppearanceResult appearance = null;
            bool needAppearances = false;
            if (!NeedAppearances)
            {
                appearance = GetAppearance(entry, true);
                if (appearance == null) return false; // The appearance didn't change.
            }
            else
            {
                // No need to create an appearance: the pdf has the flag /NeedAppearances which means that it is up to the reader to produce one.
            }
            if (appearance != null && appearance.NeedAppearances)
            {
                needAppearances = true;
                appearance = null;
            }

            var originalDict = xref.FetchIfRef(Ref) as Dict;
            if (originalDict == null) return false;

            var dict = new Dict(xref);
            foreach (KeyValuePair<string, object> kv in originalDict.GetRawEntries())
            {
                if (kv.Key != "AP") dict.Set(kv.Key, kv.Value);
            }

            Dict newParentDict = SetValueInto(dict, EncodeValue(value), xref, changes);
            AmendSavedDict(entry, newParentDict ?? dict);
            SetMKDict(dict, rotation);

            changes.Put(Ref, dict);
            if (appearance != null)
            {
                Ref newRef = changes.AllocateRef();
                var ap = new Dict(xref);
                dict.Set("AP", ap);
                ap.Set("N", newRef);
                changes.Put(newRef, CreateAppearanceStream(appearance.Content, xref, entry, rotation));
            }
            dict.Set("M", NewModificationDate());
            return needAppearances;
        }

        // pdf.js #createAppearanceStream.
        private BaseStream CreateAppearanceStream(string appearance, IXRef xref, FormValueEntry entry, int rotation)
        {
            EnsureDefaultAppearance();
            DefaultAppearanceData da = GetDefaultAppearanceData();
            var appearanceDict = new Dict(xref);
            appearanceDict.Set("Subtype", Name.Get("Form"));
            appearanceDict.Set("Resources", GetSaveFieldResources(xref, da.FontName));
            double[] bbox = rotation % 180 == 0 ? new[] { 0, 0, Width, Height } : new[] { 0, 0, Height, Width };
            appearanceDict.Set("BBox", new List<object> { bbox[0], bbox[1], bbox[2], bbox[3] });

            var appearanceStream = new StringStream(appearance, appearanceDict);
            double[] rotationMatrix = GetRotationMatrix(entry);
            if (!ReferenceEquals(rotationMatrix, FormUtils.IdentityMatrix))
            {
                var m = new List<object>();
                foreach (double d in rotationMatrix) m.Add(d);
                appearanceDict.Set("Matrix", m);
            }
            return appearanceStream;
        }

        private void SaveCheckbox(ButtonWidgetAnnotation button, PdfChangeSet changes, FormValueEntry entry, IXRef xref)
        {
            bool? stored = entry.Value is bool ? (bool?)(bool)entry.Value : null;
            if (!entry.Rotation.HasValue)
            {
                if (!stored.HasValue) return;
                if (button.IsChecked == stored.Value) return;
            }
            var original = xref.FetchIfRef(Ref) as Dict;
            if (original == null) return;
            Dict dict = original.Clone();
            int rotation = entry.Rotation.HasValue ? entry.Rotation.Value : Rotation;
            bool value = stored.HasValue ? stored.Value : button.IsChecked;

            Name name = Name.Get(value ? button.OnStateName : "Off");
            SetValueInto(dict, name, xref, changes);
            dict.Set("AS", name);
            dict.Set("M", NewModificationDate());
            SetMKDict(dict, rotation);
            changes.Put(Ref, dict);
        }

        private void SaveRadioButton(ButtonWidgetAnnotation button, PdfChangeSet changes, FormValueEntry entry, IXRef xref)
        {
            if (button.OnStateName == null) return;
            bool? stored = entry.Value is bool ? (bool?)(bool)entry.Value : null;
            if (!entry.Rotation.HasValue)
            {
                if (!stored.HasValue) return;
                if (button.IsChecked == stored.Value) return;
            }
            var original = xref.FetchIfRef(Ref) as Dict;
            if (original == null) return;
            Dict dict = original.Clone();
            bool value = stored.HasValue ? stored.Value : button.IsChecked;
            int rotation = entry.Rotation.HasValue ? entry.Rotation.Value : Rotation;

            Name name = Name.Get(value ? button.OnStateName : "Off");
            if (value) SetValueInto(dict, name, xref, changes);
            else if (Form != null && !Form.IsAnyButtonOn(this)) SetValueInto(dict, Name.Get("Off"), xref, changes);
            dict.Set("AS", name);
            dict.Set("M", NewModificationDate());
            SetMKDict(dict, rotation);
            changes.Put(Ref, dict);
        }
    }
}
