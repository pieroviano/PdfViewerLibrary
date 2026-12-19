// Ported from pdf.js src/core/flattener.js (PageAnnotationFlattener.flatten, #drawFlattenedAppearances, getUnbalancedOperators,
// finalizeFlattening, pruneFields), src/core/document.js (Page.flattenAnnotations) and src/core/worker.js (saveDocument with
// flattening) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// What it does: flattens the form widgets as an incremental update. For every page with widgets to flatten the page content
// is isolated (a new first stream "q", the old streams, a last stream that closes the open state and draws the widgets as
// "q matrix cm /FlatAnnotN Do Q"), the appearances are form XObjects in /Resources /XObject, the widgets leave /Annots, and the
// fields leave /AcroForm /Fields (the /AcroForm entry goes when no widget remains and no signature has to stay).
// Barcode (/PMD) widgets stay with their fields. Widgets that are hidden or have /NoView, and widgets without an appearance (pdf.js keeps those), are removed without drawing;
// signature widgets (unless IncludeSignatures), widgets whose text the font cannot encode, widgets that no page lists and pages
// whose content has a restore without a save are kept.
// Left out: the other annotation types (links, markups), popups, the structure tree update, the unmatched-restore rewriting of the
// page content (such a page is left alone), the pruning of changes of removed fields (their values are not saved at all).
using System;
using System.Collections.Generic;
using System.Text;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Writing;

namespace PdfViewerLibrary.Engine.Forms
{
    internal sealed class FlattenItem
    {
        public WidgetAnnotation Widget;
        public Ref WidgetRef;
        public int PageIndex;
        public FlattenedAppearance Appearance; // null: removed without drawing
        public Ref Oc;
    }

    internal sealed class PageIsolation
    {
        public int Saves;
        public bool InText;
        public int MarkedContent;
    }

    internal sealed class FlattenPlan
    {
        public readonly HashSet<string> FlattenedIds = new HashSet<string>();
        public readonly List<FlattenItem> Items = new List<FlattenItem>();
        public readonly Dictionary<int, PageIsolation> Pages = new Dictionary<int, PageIsolation>();
        public bool HadWidgets;
        public bool KeptWidgets;
    }

    internal static class FormFlattener
    {
        public static FlattenPlan Plan(AcroForm form, PdfFile file, FormSaveOptions options)
        {
            var plan = new FlattenPlan();
            var seen = new HashSet<string>();
            var badPages = new HashSet<int>();
            var listed = new Dictionary<int, HashSet<long>>();
            var all = new List<FieldWidget>();
            foreach (AcroFormField f in form.Fields) all.AddRange(f.Widgets);
            all.AddRange(form.OrphanWidgets);

            foreach (FieldWidget fw in all)
            {
                WidgetAnnotation a = fw.Annotation;
                plan.HadWidgets = true;
                if (a == null || a.Ref == null || !seen.Add(a.Ref.ToString())) { if (a == null || a.Ref == null) plan.KeptWidgets = true; continue; }
                if (a is SignatureWidgetAnnotation && !options.IncludeSignatures) { plan.KeptWidgets = true; continue; }
                if (a.Dict.Has("PMD")) { plan.KeptWidgets = true; continue; } // barcode widgets (hidden by TextWidgetAnnotation) stay

                int pageIndex = fw.PageIndex;
                if (pageIndex < 0 || pageIndex >= file.Catalog.NumPages || badPages.Contains(pageIndex)) { plan.KeptWidgets = true; continue; }
                Page page = file.Catalog.GetPage(pageIndex);
                if (page.Ref == null || !ListsAnnotation(listed, pageIndex, page, a.Ref)) { plan.KeptWidgets = true; continue; }

                FlattenItem item = null;
                try
                {
                    if (a.Hidden)
                    {
                        item = new FlattenItem { Widget = a, WidgetRef = a.Ref, PageIndex = pageIndex };
                    }
                    else
                    {
                        bool draw;
                        FlattenedAppearance appearance = a.GetFlattenedAppearance(form.GetEntry(a.Id), file.Xref, out draw);
                        if (appearance != null || !draw)
                        {
                            item = new FlattenItem { Widget = a, WidgetRef = a.Ref, PageIndex = pageIndex, Appearance = appearance, Oc = a.Dict.GetRaw("OC") as Ref };
                        }
                    }
                }
                catch (Exception ex)
                {
                    PdfLog.Warn("flattenAnnotations - cannot get the appearance: \"" + ex.Message + "\".");
                }
                if (item == null) { plan.KeptWidgets = true; continue; }

                if (item.Appearance != null && !plan.Pages.ContainsKey(pageIndex))
                {
                    PageIsolation isolation = Analyze(page);
                    if (isolation == null)
                    {
                        badPages.Add(pageIndex);
                        plan.KeptWidgets = true;
                        continue;
                    }
                    plan.Pages[pageIndex] = isolation;
                }
                plan.Items.Add(item);
                plan.FlattenedIds.Add(a.Id);
            }

            // A page with only removed (hidden) widgets needs no isolation, but a page that was found bad keeps all its widgets.
            plan.Items.RemoveAll(i => badPages.Contains(i.PageIndex));
            var itemIds = new HashSet<string>();
            foreach (FlattenItem i in plan.Items) itemIds.Add(i.Widget.Id);
            foreach (string id in new List<string>(plan.FlattenedIds))
            {
                if (!itemIds.Contains(id)) { plan.FlattenedIds.Remove(id); plan.KeptWidgets = true; }
            }
            return plan;
        }

        // Whether the page /Annots lists the reference; the set of each page is built once.
        // Exact for any generation: a damaged ref may carry a generation outside 0..65535.
        private static long RefKey(Ref r) { return ((long)r.Num << 32) | (uint)r.Gen; }

        private static bool ListsAnnotation(Dictionary<int, HashSet<long>> cache, int pageIndex, Page page, Ref r)
        {
            HashSet<long> set;
            if (!cache.TryGetValue(pageIndex, out set))
            {
                set = new HashSet<long>();
                foreach (object o in page.Annotations)
                {
                    var x = o as Ref;
                    if (x != null) set.Add(RefKey(x));
                }
                cache[pageIndex] = set;
            }
            return set.Contains(RefKey(r));
        }

        // pdf.js getUnbalancedOperators; null when the content has a restore without a save.
        private static PageIsolation Analyze(Page page)
        {
            var result = new PageIsolation();
            try
            {
                BaseStream content = page.GetContentStream();
                content.Reset();
                var preprocessor = new EvaluatorPreprocessor(content, page.Xref, new StateManager(new EvalState()));
                while (preprocessor.Read())
                {
                    switch (preprocessor.Fn)
                    {
                        case Ops.Save: result.Saves++; break;
                        case Ops.Restore:
                            if (result.Saves > 0) result.Saves--;
                            else return null;
                            break;
                        case Ops.BeginText: result.InText = true; break;
                        case Ops.EndText: result.InText = false; break;
                        case Ops.BeginMarkedContentProps:
                        case Ops.BeginMarkedContent: result.MarkedContent++; break;
                        case Ops.EndMarkedContent: if (result.MarkedContent > 0) result.MarkedContent--; break;
                    }
                }
                content.Reset();
                return result;
            }
            catch (Exception ex)
            {
                PdfLog.Warn("flattenAnnotations - cannot parse the page content: \"" + ex.Message + "\".");
                return null;
            }
        }

        private static Dict GetDict(object o, PdfChangeSet changes, IXRef xref)
        {
            var r = o as Ref;
            if (r == null) return o as Dict;
            ChangeEntry e = changes.Get(r);
            if (e != null) return e.Value as Dict;
            try { return xref.FetchIfRef(r) as Dict; }
            catch (Exception) { return null; }
        }

        public static void Apply(AcroForm form, PdfFile file, PdfChangeSet changes, FlattenPlan plan, FormSaveOptions options)
        {
            IXRef xref = file.Xref;
            var removed = new RefSet();
            var byPage = new SortedDictionary<int, List<FlattenItem>>();
            foreach (FlattenItem item in plan.Items)
            {
                List<FlattenItem> list;
                if (!byPage.TryGetValue(item.PageIndex, out list)) byPage[item.PageIndex] = list = new List<FlattenItem>();
                list.Add(item);
                removed.Put(item.WidgetRef);
            }
            foreach (KeyValuePair<int, List<FlattenItem>> kv in byPage) FlattenPage(file, changes, kv.Key, kv.Value, plan);

            if (plan.Items.Count == 0 && plan.KeptWidgets) return;
            UpdateAcroForm(form, file, changes, plan, removed, options);
        }

        private static void FlattenPage(PdfFile file, PdfChangeSet changes, int pageIndex, List<FlattenItem> items, FlattenPlan plan)
        {
            IXRef xref = file.Xref;
            Page page = file.Catalog.GetPage(pageIndex);
            ChangeEntry existing = changes.Get(page.Ref);
            Dict pageDict = ((existing != null ? existing.Value as Dict : null) ?? page.PageDict).Clone();

            var removedHere = new HashSet<string>();
            var drawn = new List<FlattenItem>();
            foreach (FlattenItem item in items)
            {
                removedHere.Add(item.WidgetRef.ToString());
                if (item.Appearance != null) drawn.Add(item);
            }
            var oldAnnots = pageDict.Get("Annots") as List<object>;
            if (oldAnnots != null && drawn.Count > 1)
            {
                // Draw in the order of the page /Annots (the z-order of the rendering).
                var order = new Dictionary<string, int>();
                for (int i = 0; i < oldAnnots.Count; i++)
                {
                    var r = oldAnnots[i] as Ref;
                    if (r != null && !order.ContainsKey(r.ToString())) order[r.ToString()] = i;
                }
                var keyed = new List<KeyValuePair<int, FlattenItem>>();
                foreach (FlattenItem item in drawn)
                {
                    int idx;
                    keyed.Add(new KeyValuePair<int, FlattenItem>(order.TryGetValue(item.WidgetRef.ToString(), out idx) ? idx : int.MaxValue, item));
                }
                // A stable insertion sort keeps the field order of ties.
                for (int i = 1; i < keyed.Count; i++)
                {
                    KeyValuePair<int, FlattenItem> cur = keyed[i];
                    int j = i - 1;
                    while (j >= 0 && keyed[j].Key > cur.Key) { keyed[j + 1] = keyed[j]; j--; }
                    keyed[j + 1] = cur;
                }
                drawn.Clear();
                foreach (KeyValuePair<int, FlattenItem> kv in keyed) drawn.Add(kv.Value);
            }
            var newAnnots = new List<object>();
            if (oldAnnots != null)
            {
                foreach (object o in oldAnnots)
                {
                    var r = o as Ref;
                    if (r == null || !removedHere.Contains(r.ToString())) newAnnots.Add(o);
                }
            }
            pageDict.Set("Annots", newAnnots);

            if (drawn.Count > 0)
            {
                PageIsolation isolation = plan.Pages[pageIndex];
                BaseStream contentStream = page.GetContentStream();
                Dict resources = page.GetMergedResources(contentStream.Dict).Clone();

                var xobjects = CloneSub(resources, "XObject", xref);
                Dict properties = null;
                var names = new Dictionary<string, string>();
                var buffer = new StringBuilder();
                foreach (FlattenItem item in drawn)
                {
                    Ref streamRef = item.Appearance.StreamRef ?? changes.PutNew(item.Appearance.NewStream);
                    string name = AddResource(xobjects, "FlatAnnot", streamRef, names, "X");
                    string ocName = null;
                    if (item.Oc != null)
                    {
                        if (properties == null) properties = CloneSub(resources, "Properties", xref);
                        ocName = AddResource(properties, "FlatOC", item.Oc, names, "P");
                    }
                    if (ocName != null) buffer.Append("/OC /").Append(ocName).Append(" BDC\n");
                    buffer.Append("q");
                    foreach (double d in item.Appearance.Transform) buffer.Append(' ').Append(PdfSerializer.NumberToPdfString(d));
                    buffer.Append(" cm /").Append(name).Append(" Do Q\n");
                    if (ocName != null) buffer.Append("EMC\n");
                }
                resources.Set("XObject", xobjects);
                if (properties != null) resources.Set("Properties", properties);
                pageDict.Set("Resources", resources);

                object raw = pageDict.GetRaw("Contents");
                object resolved = raw is Ref ? xref.FetchIfRef(raw) : raw;
                var contents = new List<object>();
                if (resolved is List<object>) contents.AddRange((List<object>)resolved);
                else if (raw != null) contents.Add(raw);

                var close = new StringBuilder("\n");
                if (isolation.InText) close.Append("ET\n");
                for (int i = 0; i < isolation.MarkedContent; i++) close.Append("EMC\n");
                for (int i = 0; i < isolation.Saves + 1; i++) close.Append("Q\n");
                close.Append(buffer);

                Ref saveRef = changes.PutNew(new StringStream("q\n", new Dict(xref)));
                Ref restoreRef = changes.PutNew(new StringStream(close.ToString(), new Dict(xref)));
                var newContents = new List<object> { saveRef };
                newContents.AddRange(contents);
                newContents.Add(restoreRef);
                pageDict.Set("Contents", newContents);
            }
            changes.Put(page.Ref, pageDict);
        }

        private static Dict CloneSub(Dict resources, string key, IXRef xref)
        {
            var old = resources.Get(key) as Dict;
            return old != null ? old.Clone() : new Dict(xref);
        }

        // pdf.js addResource: the name of a shared object is reused.
        private static string AddResource(Dict dict, string prefix, Ref value, Dictionary<string, string> names, string kind)
        {
            string id = kind + value;
            string name;
            if (names.TryGetValue(id, out name)) return name;
            int i = dict.Size;
            while (dict.Has(prefix + i)) i++;
            name = prefix + i;
            dict.Set(name, value);
            names[id] = name;
            return name;
        }

        // ---- AcroForm ----

        private static void UpdateAcroForm(AcroForm form, PdfFile file, PdfChangeSet changes, FlattenPlan plan, RefSet removed, FormSaveOptions options)
        {
            IXRef xref = file.Xref;
            Ref catalogRef = file.Trailer.GetRaw("Root") as Ref;
            Dict catalog = catalogRef != null ? GetDict(catalogRef, changes, xref) : null;
            if (catalog == null) return;

            bool signaturesStay = form.HasSignatures && !options.IncludeSignatures;
            if (plan.HadWidgets && !plan.KeptWidgets && !signaturesStay)
            {
                if (catalog.Has("AcroForm"))
                {
                    Dict newCatalog = catalog.Clone();
                    newCatalog.Delete("AcroForm");
                    changes.Put(catalogRef, newCatalog);
                }
                return;
            }

            Dict acroForm = form.Ref != null ? GetDict(form.Ref, changes, xref) : catalog.Get("AcroForm") as Dict;
            if (acroForm == null) return;
            var fields = acroForm.Get("Fields") as List<object>;
            if (fields == null) return;

            var visited = new RefSet();
            List<object> newFields = PruneKids(fields, removed, visited, changes, xref, options);
            var co = acroForm.Get("CO") as List<object>;
            List<object> newCo = null;
            if (co != null)
            {
                newCo = new List<object>();
                foreach (object o in co)
                {
                    var r = o as Ref;
                    if (!(r != null && removed.Has(r))) newCo.Add(o);
                }
            }
            if (ReferenceEquals(newFields, fields) && (newCo == null || newCo.Count == co.Count)) return;

            Dict updated = acroForm.Clone();
            updated.Set("Fields", newFields);
            if (newCo != null) updated.Set("CO", newCo);
            if (form.Ref != null)
            {
                changes.Put(form.Ref, updated);
            }
            else
            {
                Dict newCatalog = catalog.Clone();
                newCatalog.Set("AcroForm", updated);
                changes.Put(catalogRef, newCatalog);
            }
        }

        // pdf.js pruneKids: the removed widgets and the fields left without kids go; modified fields are changed objects.
        private static List<object> PruneKids(List<object> kids, RefSet removed, RefSet visited, PdfChangeSet changes, IXRef xref, FormSaveOptions options)
        {
            var newKids = new List<object>();
            bool modified = false;
            foreach (object kid in kids)
            {
                Dict dict = GetDict(kid, changes, xref);
                var kidRef = kid as Ref;
                if (kidRef != null)
                {
                    if (removed.Has(kidRef) && !(dict != null && !options.IncludeSignatures && IsSignature(dict, xref)))
                    {
                        modified = true;
                        continue;
                    }
                    if (visited.Has(kidRef))
                    {
                        newKids.Add(kid);
                        continue;
                    }
                    visited.Put(kidRef);
                }
                var grandKids = dict != null ? dict.Get("Kids") as List<object> : null;
                List<object> newGrandKids = grandKids != null && grandKids.Count > 0
                    ? PruneKids(grandKids, removed, visited, changes, xref, options) : grandKids;
                if (ReferenceEquals(newGrandKids, grandKids))
                {
                    newKids.Add(kid);
                    continue;
                }
                modified = true;
                if (newGrandKids.Count == 0)
                {
                    if (kidRef != null) removed.Put(kidRef);
                    continue;
                }
                Dict newDict = dict.Clone();
                newDict.Set("Kids", newGrandKids);
                if (kidRef != null)
                {
                    changes.Put(kidRef, newDict);
                    newKids.Add(kidRef);
                }
                else
                {
                    newKids.Add(newDict);
                }
            }
            return modified ? newKids : kids;
        }

        private static bool IsSignature(Dict dict, IXRef xref)
        {
            Dict d = dict;
            for (int depth = 0; d != null && depth < 64; depth++)
            {
                var ft = d.Get("FT") as Name;
                if (ft != null) return ft.Value == "Sig";
                d = d.Get("Parent") as Dict;
            }
            return false;
        }
    }
}
