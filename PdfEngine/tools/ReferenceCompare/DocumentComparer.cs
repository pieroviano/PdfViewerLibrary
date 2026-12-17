// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PdfEngine.ReferenceCompare
{
    /// <summary>
    /// Compares document-level data (page count, page sizes, metadata, links, outline) of the engine under test
    /// with the reference <c>document.json</c>. Differences explained by a known defect of the reference carry its id.
    /// Link bounds are not compared (the coordinate space of the reference bounds is not defined yet).
    /// </summary>
    public static class DocumentComparer
    {
        /// <param name="metadataCrashed">The reference run lost its metadata getters (crashedSteps contains metadata.*).</param>
        public static List<Difference> Compare(DocumentData reference, DocumentData actual, ComparisonOptions options,
            bool metadataCrashed = false)
        {
            var diffs = new List<Difference>();
            if (reference.PageCount != actual.PageCount)
                diffs.Add(new Difference("pageCount", Fmt("expected {0}, got {1}", reference.PageCount, actual.PageCount)));

            CompareMetadata(reference, actual, metadataCrashed, diffs);
            ComparePages(reference, actual, options, diffs);
            CompareOutline(reference.Outline, actual.Outline, "outline", diffs);
            return diffs;
        }

        static void CompareMetadata(DocumentData reference, DocumentData actual, bool crashed, List<Difference> diffs)
        {
            foreach (string key in DocumentData.MetadataKeys)
            {
                string r, a;
                reference.Metadata.TryGetValue(key, out r);
                actual.Metadata.TryGetValue(key, out a);
                bool isDate = key.EndsWith("Date", StringComparison.Ordinal);
                r = r ?? (isDate ? null : string.Empty);
                a = a ?? (isDate ? null : string.Empty);
                if (r != null && r.Length > 0 && r[0] == '\uFEFF') r = r.Substring(1);
                if (r == a) continue;
                diffs.Add(new Difference("metadata." + key, Fmt("expected \"{0}\", got \"{1}\"", r, a),
                    crashed ? KnownDefects.MetadataCrash : null));
            }
        }

        static void ComparePages(DocumentData reference, DocumentData actual, ComparisonOptions options, List<Difference> diffs)
        {
            int lastPage = reference.PageCount;
            foreach (PageData rp in reference.Pages)
            {
                string path = "pages[" + rp.Index + "]";
                PageData ap = actual.Pages.Find(p => p.Index == rp.Index);
                if (ap == null) { diffs.Add(new Difference(path, "page missing")); continue; }
                if (ap.Error != null) { diffs.Add(new Difference(path, "page could not be read: " + ap.Error)); continue; }
                if (Math.Abs(rp.WidthPoints - ap.WidthPoints) > options.PageSizeTolerancePoints ||
                    Math.Abs(rp.HeightPoints - ap.HeightPoints) > options.PageSizeTolerancePoints)
                    diffs.Add(new Difference(path + ".size", Fmt("expected {0:0.##} x {1:0.##} pt, got {2:0.##} x {3:0.##}",
                        rp.WidthPoints, rp.HeightPoints, ap.WidthPoints, ap.HeightPoints)));
                if (Norm(rp.Rotation) != Norm(ap.Rotation))
                    diffs.Add(new Difference(path + ".rotation", Fmt("expected {0}, got {1}", rp.Rotation, ap.Rotation)));

                if (rp.Links.Count != ap.Links.Count)
                {
                    diffs.Add(new Difference(path + ".links", Fmt("expected {0} links, got {1}", rp.Links.Count, ap.Links.Count),
                        rp.Index == lastPage ? KnownDefects.LinksLastPage : null));
                    continue;
                }
                if (rp.Index == lastPage) continue; // reference returns no links here; nothing to compare
                for (int i = 0; i < rp.Links.Count; i++)
                {
                    LinkData rl = rp.Links[i], al = ap.Links[i];
                    string lp = path + ".links[" + i + "]";
                    if (rl.Kind != al.Kind) diffs.Add(new Difference(lp + ".kind", Fmt("expected {0}, got {1}", rl.Kind, al.Kind)));
                    if (!string.IsNullOrEmpty(rl.Url) && rl.Url != al.Url)
                        diffs.Add(new Difference(lp + ".url", Fmt("expected {0}, got {1}", rl.Url, al.Url)));
                }
            }
        }

        static void CompareOutline(List<OutlineData> r, List<OutlineData> a, string path, List<Difference> diffs)
        {
            if (r.Count != a.Count)
            {
                diffs.Add(new Difference(path, Fmt("expected {0} items, got {1}", r.Count, a.Count)));
                return;
            }
            for (int i = 0; i < r.Count; i++)
            {
                string p = path + "[" + i + "]";
                OutlineData ri = r[i], ai = a[i];
                if ((ri.Title ?? "") != (ai.Title ?? ""))
                    diffs.Add(new Difference(p + ".title", Fmt("expected \"{0}\", got \"{1}\"", ri.Title, ai.Title)));
                if (ri.Kind == "-1")
                {
                    if (ai.Kind != "ActionUnknown" || ai.Page != 0)
                        diffs.Add(new Difference(p + ".kind", Fmt("reference has no action (-1, page {0}); engine returned {1}, page {2}",
                            ri.Page, ai.Kind, ai.Page), KnownDefects.OutlineNoAction));
                }
                else
                {
                    if (ri.Kind != ai.Kind) diffs.Add(new Difference(p + ".kind", Fmt("expected {0}, got {1}", ri.Kind, ai.Kind)));
                    if (ri.Page != ai.Page) diffs.Add(new Difference(p + ".page", Fmt("expected {0}, got {1}", ri.Page, ai.Page)));
                }
                CompareOutline(ri.Children, ai.Children, p + ".children", diffs);
            }
        }

        static int Norm(int rotation) { return ((rotation % 360) + 360) % 360; }

        static string Fmt(string f, params object[] args) { return string.Format(CultureInfo.InvariantCulture, f, args); }
    }
}
