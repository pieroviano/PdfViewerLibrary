// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;
using System.Collections.Generic;

namespace PdfEngine.ReferenceCompare
{
    /// <summary>A defect of today's native engine that the new engine must not copy (ACCEPTANCE.md).</summary>
    public sealed class KnownDefect
    {
        public KnownDefect(string id, string area, string referenceBehaviour, string rule)
        {
            Id = id; Area = area; ReferenceBehaviour = referenceBehaviour; Rule = rule;
        }

        public string Id { get; private set; }
        public string Area { get; private set; }
        public string ReferenceBehaviour { get; private set; }
        public string Rule { get; private set; }
    }

    /// <summary>The known-defects table of ACCEPTANCE.md as data.</summary>
    public static class KnownDefects
    {
        public const string WordListFirstWord = "wordlist-first-word";
        public const string ExtractTextRectangle = "extracttext-rectangle";
        public const string GetBitmap = "getbitmap";
        public const string LoadThumbnail = "loadthumbnail";
        public const string MetadataCrash = "metadata-crash";
        public const string EncryptionUnsupported = "encryption-unsupported";
        public const string PageSizeIgnoresRotate = "pagesize-ignores-rotate";
        public const string MetadataBom = "metadata-bom";
        public const string DateTimeZone = "date-timezone";
        public const string LinksLastPage = "links-last-page";
        public const string OutlineNoAction = "outline-no-action";

        public static readonly KnownDefect[] All =
        {
            new KnownDefect(WordListFirstWord, "IPdfPage.WordList",
                "The first word of the page is missing and an empty word is appended; AccessViolation on some Type 3 pages.",
                "Compare the words the reference returns, ignoring the empty trailing word; the missing first word is not a failure."),
            new KnownDefect(ExtractTextRectangle, "IPdfPage.ExtractText(Rectangle)",
                "Returns an empty string for any rectangle.", "No reference; test against Page.Text of the same area."),
            new KnownDefect(GetBitmap, "IPdfPage.GetBitmap",
                "AccessViolationException, any overload.", "No reference; test against the HDC reference images."),
            new KnownDefect(LoadThumbnail, "LoadThumbnail", "Blank bitmap of the requested size.", "No reference."),
            new KnownDefect(MetadataCrash, "Metadata getters",
                "Heap corruption on some documents (crashedSteps contains metadata.*).", "No reference for those fields."),
            new KnownDefect(EncryptionUnsupported, "Encryption",
                "Opens RC4 documents only; AES-128/256 fail to load.",
                "The new engine must open them with the manifest password; a load failure in the reference is not a failure."),
            new KnownDefect(PageSizeIgnoresRotate, "PageWidth/PageHeight",
                "Ignore /Rotate.", "Expected pixel size swaps width and height for rotation 90/270."),
            new KnownDefect(MetadataBom, "Metadata strings",
                "UTF-16 strings keep their byte order mark (U+FEFF).", "Compare after stripping a leading U+FEFF from the reference."),
            new KnownDefect(DateTimeZone, "CreationDate/LastModifiedDate",
                "The time zone offset is ignored.", "The reference still applies (dates as written, to the second)."),
            new KnownDefect(LinksLastPage, "IPdfWrapper.GetLinks",
                "No links for the last page of any document.", "Do not compare links on the last page; the new engine returns them."),
            new KnownDefect(OutlineNoAction, "IOutlineItem without an action",
                "Kind -1 and destination page 1.", "The new engine returns ActionUnknown and page 0.")
        };

        public static IEnumerable<string> AllIds
        {
            get { foreach (var d in All) yield return d.Id; }
        }

        public static KnownDefect Get(string id)
        {
            foreach (var d in All) if (d.Id == id) return d;
            return null;
        }
    }

    /// <summary>One discrepancy found by a comparer, optionally explained by a known defect of the reference.</summary>
    public sealed class Difference
    {
        public Difference(string path, string message, string knownDefectId = null)
        {
            Path = path; Message = message; KnownDefectId = knownDefectId;
        }

        /// <summary>Where, e.g. "pages[2].links".</summary>
        public string Path { get; private set; }
        public string Message { get; private set; }
        /// <summary>Id from <see cref="KnownDefects"/>, or null for a genuine difference.</summary>
        public string KnownDefectId { get; private set; }

        /// <summary>True when the difference counts as a failure with the given options.</summary>
        public bool IsFailure(ComparisonOptions options)
        {
            return KnownDefectId == null || !options.EnabledKnownDefects.Contains(KnownDefectId);
        }

        public override string ToString()
        {
            return Path + ": " + Message + (KnownDefectId != null ? " [known defect " + KnownDefectId + "]" : "");
        }

        public static List<Difference> Failures(IEnumerable<Difference> all, ComparisonOptions options)
        {
            var list = new List<Difference>();
            foreach (var d in all) if (d.IsFailure(options)) list.Add(d);
            return list;
        }
    }
}
