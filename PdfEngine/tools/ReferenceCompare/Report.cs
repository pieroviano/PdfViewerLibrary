// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;
using System.Collections.Generic;

namespace PdfEngine.ReferenceCompare
{
    public enum CheckStatus { Pass, Fail, Skip }

    public sealed class CheckResult
    {
        public CheckResult() { Metrics = new SortedDictionary<string, double>(); KnownDefects = new List<string>(); Details = new List<string>(); }

        /// <summary>open, document, text or image.</summary>
        public string Kind { get; set; }
        /// <summary>1-based page, 0 for document-level checks.</summary>
        public int Page { get; set; }
        /// <summary>For images, e.g. "150-aa".</summary>
        public string Variant { get; set; }
        public CheckStatus Status { get; set; }
        public string Message { get; set; }
        public SortedDictionary<string, double> Metrics { get; private set; }
        /// <summary>Path of the diff image relative to the report folder.</summary>
        public string DiffImage { get; set; }
        /// <summary>Ids of known defects that explained differences in this check (not failures).</summary>
        public List<string> KnownDefects { get; private set; }
        /// <summary>Individual differences or diff text (document and text checks).</summary>
        public List<string> Details { get; private set; }
    }

    public sealed class DocumentResult
    {
        public DocumentResult() { Checks = new List<CheckResult>(); }
        public string File { get; set; }
        public double Seconds { get; set; }
        public List<CheckResult> Checks { get; private set; }

        public CheckStatus Status
        {
            get
            {
                bool pass = false;
                foreach (var c in Checks)
                {
                    if (c.Status == CheckStatus.Fail) return CheckStatus.Fail;
                    if (c.Status == CheckStatus.Pass) pass = true;
                }
                return pass ? CheckStatus.Pass : CheckStatus.Skip;
            }
        }
    }

    public sealed class RunReport
    {
        public RunReport() { Documents = new List<DocumentResult>(); Distributions = new List<string>(); }
        public DateTime Generated { get; set; }
        public string Engine { get; set; }
        public ComparisonOptions Options { get; set; }
        public List<DocumentResult> Documents { get; private set; }
        /// <summary>Text lines describing the distribution of each image metric.</summary>
        public List<string> Distributions { get; private set; }

        public int Count(CheckStatus status)
        {
            int n = 0;
            foreach (var d in Documents) foreach (var c in d.Checks) if (c.Status == status) n++;
            return n;
        }

        public int CountDocuments(CheckStatus status)
        {
            int n = 0;
            foreach (var d in Documents) if (d.Status == status) n++;
            return n;
        }
    }
}
