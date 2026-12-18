using System.Linq;
using PdfViewerLibrary.Enums;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Functional tests of text search through the native wrapper. "Alpha" appears once on each page.
    /// </summary>
    public class PdfWrapperSearchTests
    {
        [Fact]
        public void FindText_InTheWholeDocument_FindsEveryOccurrenceIgnoringCase()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                var found = wrapper.FindText("alpha", 1, PdfSearchOrder.PdfSearchFromBegin, false, false, true, true);

                Assert.Equal(2, found);
                Assert.Equal(new long[] { 1, 2 }, wrapper.SearchResults.Select(r => r.Page));
            }
        }

        [Fact]
        public void SearchResults_PositionMatchesTheBoundsOfTheFoundWord()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                wrapper.FindText("Alpha", 1, PdfSearchOrder.PdfSearchFromBegin, false, false, true, true);
                var alpha = wrapper.Pages[1].WordList.Single(w => w.Word == "Alpha");

                Assert.Equal(alpha.Bounds, wrapper.SearchResults.Single(r => r.Page == 1).Position);
            }
        }

        [Fact]
        public void FindText_CaseSensitive_DoesNotMatchADifferentCase()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                Assert.Equal(0, wrapper.FindText("alpha", 1, PdfSearchOrder.PdfSearchFromBegin, true, false, true, true));
                Assert.Equal(2, wrapper.FindText("Alpha", 1, PdfSearchOrder.PdfSearchFromBegin, true, false, true, true));
            }
        }

        [Fact]
        public void FindText_WholeWord_DoesNotMatchAPrefix()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                Assert.Equal(0, wrapper.FindText("Alph", 1, PdfSearchOrder.PdfSearchFromBegin, false, false, true, true, true));
                Assert.Equal(2, wrapper.FindText("Alpha", 1, PdfSearchOrder.PdfSearchFromBegin, false, false, true, true, true));
            }
        }

        [Fact]
        public void FindText_NotWholeWord_MatchesAPrefix()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                Assert.Equal(2, wrapper.FindText("Alph", 1, PdfSearchOrder.PdfSearchFromBegin, false, false, true, true, false));
            }
        }

        [Fact]
        public void FindText_StopOnFirstPageResults_StopsAfterThePageWithAMatch()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                var found = wrapper.FindText("alpha", 1, PdfSearchOrder.PdfSearchFromBegin, false, false, true, true, false, true);

                Assert.Equal(1, found);
            }
        }

        [Fact]
        public void FindText_ForMissingText_FindsNothing()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                Assert.Equal(0, wrapper.FindText("zzzz", 1, PdfSearchOrder.PdfSearchFromBegin, false, false, true, true));
                Assert.Empty(wrapper.SearchResults);
            }
        }

        [Fact]
        public void FindFirstNextPrevious_ReportWhetherTheTextWasFound()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                Assert.Equal(1, wrapper.FindFirst("Alpha", PdfSearchOrder.PdfSearchFromBegin, false, false));
                Assert.Equal(1, wrapper.FindNext("Alpha"));
                Assert.Equal(1, wrapper.FindPrevious("Alpha"));
                Assert.Equal(0, wrapper.FindFirst("zzzz", PdfSearchOrder.PdfSearchFromBegin, false, false));
            }
        }

        [Fact]
        public void SearchCaseSensitive_RoundTrips()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                Assert.False(wrapper.SearchCaseSensitive);

                wrapper.SearchCaseSensitive = true;

                Assert.True(wrapper.SearchCaseSensitive);
            }
        }
    
        [Fact]
        public void FindFirstNextPrevious_NavigateOneHitAtATimeWithoutWrapping()
        {
            // Observed on the native files.PdfPath: SearchResults holds the current hit only and the current page stays.
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                Assert.Equal(1, wrapper.FindFirst("Alpha", PdfSearchOrder.PdfSearchFromBegin, false, false));
                Assert.Equal(new long[] { 1 }, wrapper.SearchResults.Select(r => r.Page));

                Assert.Equal(1, wrapper.FindNext("Alpha"));
                Assert.Equal(new long[] { 2 }, wrapper.SearchResults.Select(r => r.Page));
                Assert.Equal(1, wrapper.CurrentPage);

                Assert.Equal(0, wrapper.FindNext("Alpha"));
                Assert.Empty(wrapper.SearchResults);

                Assert.Equal(1, wrapper.FindFirst("Alpha", PdfSearchOrder.PdfSearchFromBegin, false, false));
                Assert.Equal(1, wrapper.FindNext("Alpha"));
                Assert.Equal(1, wrapper.FindPrevious("Alpha"));
                Assert.Equal(new long[] { 1 }, wrapper.SearchResults.Select(r => r.Page));
                Assert.Equal(0, wrapper.FindPrevious("Alpha"));
                Assert.Empty(wrapper.SearchResults);
            }
        }

        [Fact]
        public void FindFirst_FromCurrent_StartsAtTheCurrentPage()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                wrapper.CurrentPage = 2;

                Assert.Equal(1, wrapper.FindFirst("Alpha", PdfSearchOrder.PdfSearchFromCurrent, false, false));
                Assert.Equal(new long[] { 2 }, wrapper.SearchResults.Select(r => r.Page));
                Assert.Equal(0, wrapper.FindNext("Alpha"));

                Assert.Equal(1, wrapper.FindFirst("Alpha", PdfSearchOrder.PdfSearchFromBegin, false, false));
                Assert.Equal(new long[] { 1 }, wrapper.SearchResults.Select(r => r.Page));
            }
        }

        [Fact]
        public void FindText_Backward_ListsTheHitsFromTheLastOne()
        {
            using (var files = new TestFiles())
            using (var wrapper = TestFiles.Open(files.PdfPath))
            {
                Assert.Equal(2, wrapper.FindText("Alpha", 2, PdfSearchOrder.PdfSearchFromCurrent, false, true, true, true));
                Assert.Equal(new long[] { 2, 1 }, wrapper.SearchResults.Select(r => r.Page));
            }
        }
    }
}
