// Part of PdfViewerLibrary.Engine, the C# PDF engine. Original code. The semantics follow the IPdfWrapper search members
// (FindText, FindFirst, FindNext, FindPrevious) as observed through PdfWrapperSearchTests.
using System;
using System.Collections.Generic;
using System.Text;

namespace PdfViewerLibrary.Engine.Text
{
    /// <summary>Where a document search starts (PdfSearchOrder).</summary>
    public enum TextSearchStart
    {
        /// <summary>From the first page, or the last one when searching backward.</summary>
        FromBegin,

        /// <summary>From the given page.</summary>
        FromCurrent
    }

    /// <summary>One occurrence of the searched text.</summary>
    public sealed class TextSearchHit
    {
        internal TextSearchHit(int page, int x, int y, int width, int height, int firstWord, int wordCount)
        {
            Page = page;
            X = x;
            Y = y;
            Width = width;
            Height = height;
            FirstWord = firstWord;
            WordCount = wordCount;
        }

        /// <summary>1-based page number.</summary>
        public int Page { get; private set; }

        /// <summary>Bounds (page space, integer points) of the words the match touches: the bounds of the found word for a match inside one word.</summary>
        public int X { get; private set; }
        public int Y { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }

        /// <summary>Index in <see cref="TextPageLayout.Words"/> of the first word of the match.</summary>
        public int FirstWord { get; private set; }

        public int WordCount { get; private set; }

        public override string ToString()
        {
            return "page " + Page + " [" + X + "," + Y + "," + Width + "," + Height + "]";
        }
    }

    /// <summary>
    /// Text search over laid out pages. The text of a page is its words in reading order separated by one space; a match
    /// may span several words. Case-insensitive search compares ordinally ignoring case; whole word search requires that
    /// the characters before and after the match are not letters or digits. Matches do not overlap.
    /// </summary>
    public sealed class TextSearcher
    {
        private readonly IList<TextPageLayout> _pages;
        private readonly List<TextSearchHit> _results = new List<TextSearchHit>();
        private List<TextSearchHit> _navigation = new List<TextSearchHit>();
        private int _cursor = -1;

        public TextSearcher(IList<TextPageLayout> pages)
        {
            if (pages == null) throw new ArgumentNullException("pages");
            _pages = pages;
            CaseSensitive = false;
        }

        /// <summary>Case sensitivity used by <see cref="FindFirst"/>.</summary>
        public bool CaseSensitive { get; set; }

        /// <summary>The hits of the last <see cref="FindText"/> / <see cref="FindFirst"/>, in document order.</summary>
        public IList<TextSearchHit> Results { get { return _results; } }

        /// <summary>
        /// Searches. Pages searched: only <paramref name="page"/> unless <paramref name="wholeDocument"/>; then all pages
        /// from the first (the last when backward) with <see cref="TextSearchStart.FromBegin"/>, or from
        /// <paramref name="page"/> to the end (to the first page when backward) with FromCurrent. Without
        /// <paramref name="markAll"/> only the first match in the search direction is kept. With
        /// <paramref name="stopOnFirstPageResults"/> the search ends after the first page with matches.
        /// </summary>
        /// <returns>The number of hits, also in <see cref="Results"/>.</returns>
        public int FindText(string text, int page, TextSearchStart start, bool caseSensitive, bool backward, bool markAll,
            bool wholeDocument, bool wholeWord, bool stopOnFirstPageResults)
        {
            _results.Clear();
            _navigation = new List<TextSearchHit>();
            _cursor = -1;
            if (string.IsNullOrEmpty(text) || _pages.Count == 0) return 0;
            int count = _pages.Count;
            int first, last, step = backward ? -1 : 1;
            if (!wholeDocument)
            {
                first = last = page;
            }
            else if (start == TextSearchStart.FromBegin)
            {
                first = backward ? count : 1;
                last = backward ? 1 : count;
            }
            else
            {
                first = page;
                last = backward ? 1 : count;
            }
            if (first < 1 || first > count) return 0;
            List<TextSearchHit> found = new List<TextSearchHit>();
            for (int p = first; backward ? p >= last : p <= last; p += step)
            {
                List<TextSearchHit> onPage = FindInPage(_pages[p - 1], p, text, caseSensitive, wholeWord);
                if (onPage.Count == 0) continue;
                if (backward) onPage.Reverse();
                found.AddRange(onPage);
                if (!markAll || stopOnFirstPageResults) break;
            }
            if (!markAll && found.Count > 1) found.RemoveRange(1, found.Count - 1);
            if (backward) found.Reverse();
            _results.AddRange(found);
            _navigation = new List<TextSearchHit>(found);
            _cursor = found.Count == 0 ? -1 : (backward ? found.Count - 1 : 0);
            return _results.Count;
        }

        public int FindText(string text, int page, TextSearchStart start, bool caseSensitive, bool backward, bool markAll,
            bool wholeDocument)
        {
            return FindText(text, page, start, caseSensitive, backward, markAll, wholeDocument, false, false);
        }

        /// <summary>
        /// Starts a navigable search of the whole document (the hits are all kept, the first one in the search direction
        /// is current). Returns 1 when something was found, else 0.
        /// </summary>
        public int FindFirst(string text, int currentPage, TextSearchStart start, bool backward, bool wholeWord)
        {
            int n = FindText(text, currentPage, start, CaseSensitive, backward, true, true, wholeWord, false);
            return n > 0 ? 1 : 0;
        }

        /// <summary>Moves to the next hit (wrapping to the first one). Returns 1 when there is a current hit.</summary>
        public int FindNext()
        {
            if (_navigation.Count == 0) return 0;
            _cursor = (_cursor + 1) % _navigation.Count;
            return 1;
        }

        /// <summary>Moves to the previous hit (wrapping to the last one). Returns 1 when there is a current hit.</summary>
        public int FindPrevious()
        {
            if (_navigation.Count == 0) return 0;
            _cursor = (_cursor - 1 + _navigation.Count) % _navigation.Count;
            return 1;
        }

        /// <summary>The hit selected by FindFirst/FindNext/FindPrevious, or null.</summary>
        public TextSearchHit Current
        {
            get { return _cursor >= 0 && _cursor < _navigation.Count ? _navigation[_cursor] : null; }
        }

        /// <summary>All matches of a page.</summary>
        public static List<TextSearchHit> FindInPage(TextPageLayout layout, int pageNumber, string text, bool caseSensitive, bool wholeWord)
        {
            List<TextSearchHit> hits = new List<TextSearchHit>();
            if (string.IsNullOrEmpty(text)) return hits;
            IList<TextWord> words = layout.Words;
            StringBuilder sb = new StringBuilder();
            int[] wordStart = new int[words.Count];
            for (int i = 0; i < words.Count; i++)
            {
                if (i > 0) sb.Append(' ');
                wordStart[i] = sb.Length;
                sb.Append(words[i].Text);
            }
            string haystack = sb.ToString();
            StringComparison cmp = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            int pos = 0;
            while (pos <= haystack.Length - text.Length)
            {
                int at = haystack.IndexOf(text, pos, cmp);
                if (at < 0) break;
                int end = at + text.Length;
                if (wholeWord && !IsWholeWord(haystack, at, end))
                {
                    pos = at + 1;
                    continue;
                }
                TextSearchHit hit = MakeHit(words, wordStart, pageNumber, at, end);
                if (hit != null) hits.Add(hit);
                pos = end;
            }
            return hits;
        }

        private static bool IsWholeWord(string s, int start, int end)
        {
            if (start > 0 && char.IsLetterOrDigit(s[start - 1]) && char.IsLetterOrDigit(s[start])) return false;
            if (end < s.Length && char.IsLetterOrDigit(s[end]) && char.IsLetterOrDigit(s[end - 1])) return false;
            return true;
        }

        private static TextSearchHit MakeHit(IList<TextWord> words, int[] wordStart, int page, int start, int end)
        {
            int first = -1, lastWord = -1;
            // Binary search for the first word that ends after start (word ends increase with the starts).
            int lo = 0, hi = words.Count;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (wordStart[mid] + words[mid].Text.Length <= start) lo = mid + 1; else hi = mid;
            }
            for (int i = lo; i < words.Count; i++)
            {
                int ws = wordStart[i], we = ws + words[i].Text.Length;
                if (we <= start) continue;
                if (ws >= end) break;
                if (first < 0) first = i;
                lastWord = i;
            }
            if (first < 0) return null;
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            for (int i = first; i <= lastWord; i++)
            {
                TextWord w = words[i];
                minX = Math.Min(minX, w.BoundsX);
                minY = Math.Min(minY, w.BoundsY);
                maxX = Math.Max(maxX, w.BoundsX + w.BoundsWidth);
                maxY = Math.Max(maxY, w.BoundsY + w.BoundsHeight);
            }
            return new TextSearchHit(page, minX, minY, maxX - minX, maxY - minY, first, lastWord - first + 1);
        }
    }
}
