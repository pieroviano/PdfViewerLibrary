using System.Collections.Generic;
using System.Linq;
using PdfViewerLibrary.Engine.Text;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Text
{
    public class TextSearchTests
    {
        // Page 1: "Hello Alpha World" / "Second line beta"; page 2: "alpha ALPHA alphabet" / "Hello World"; page 3: empty.
        private static IList<TextPageLayout> Pages()
        {
            TextPageLayout p1 = new TextPageLayout(TextTestHelper.Concat(
                TextTestHelper.Run("Hello Alpha World", 72, 92, 24), TextTestHelper.Run("Second line beta", 72, 132, 24)));
            TextPageLayout p2 = new TextPageLayout(TextTestHelper.Concat(
                TextTestHelper.Run("alpha ALPHA alphabet", 72, 92, 12), TextTestHelper.Run("Hello World", 72, 120, 12)));
            TextPageLayout p3 = new TextPageLayout(new TextChar[0]);
            return new List<TextPageLayout> { p1, p2, p3 };
        }

        private static int Find(TextSearcher s, string text, int page, bool cs, bool back, bool markAll, bool whole, bool wholeWord = false, bool stop = false, TextSearchStart start = TextSearchStart.FromBegin)
        {
            return s.FindText(text, page, start, cs, back, markAll, whole, wholeWord, stop);
        }

        [Fact]
        public void SpaceOnlyQueries_MatchNothingAndDoNotThrow()
        {
            TextSearcher s = new TextSearcher(Pages());

            Assert.Equal(0, Find(s, " ", 2, false, false, true, false));
            Assert.Equal(0, Find(s, "  ", 2, false, false, true, false));
            Assert.Equal(1, Find(s, "o W", 2, false, false, true, false));
        }

        [Fact]
        public void SinglePage_FindsTheMatchAndReturnsTheBoundsOfTheWord()
        {
            TextSearcher s = new TextSearcher(Pages());

            Assert.Equal(1, Find(s, "Alpha", 1, false, false, true, false));
            Assert.Equal(1, s.Results[0].Page);
            Assert.Equal(new[] { 133, 74, 61, 22 }, new[] { s.Results[0].X, s.Results[0].Y, s.Results[0].Width, s.Results[0].Height });
        }

        [Fact]
        public void APrefixOfAWord_GivesTheBoundsOfTheWholeWord()
        {
            TextSearcher s = new TextSearcher(Pages());

            Find(s, "Alph", 1, false, false, true, false);

            Assert.Equal(new[] { 133, 74, 61, 22 }, new[] { s.Results[0].X, s.Results[0].Y, s.Results[0].Width, s.Results[0].Height });
        }

        [Fact]
        public void CaseSensitivity()
        {
            TextSearcher s = new TextSearcher(Pages());

            Assert.Equal(3, Find(s, "alpha", 2, false, false, true, false));
            Assert.Equal(2, Find(s, "alpha", 2, true, false, true, false));
            Assert.Equal(0, Find(s, "ALPHA", 1, true, false, true, false));
        }

        [Fact]
        public void WholeWord_RejectsMatchesInsideAWord()
        {
            TextSearcher s = new TextSearcher(Pages());

            Assert.Equal(2, Find(s, "alpha", 2, false, false, true, false, wholeWord: true));
            Assert.Equal(0, Find(s, "lph", 2, false, false, true, false, wholeWord: true));
        }

        [Fact]
        public void AMatchMayCrossWords()
        {
            TextSearcher s = new TextSearcher(Pages());

            Assert.Equal(1, Find(s, "Alpha World", 1, true, false, true, false));
            Assert.Equal(2, s.Results[0].WordCount);
            Assert.Equal(133, s.Results[0].X);
            Assert.Equal(263 - 133, s.Results[0].Width);
        }

        [Fact]
        public void WithoutMarkAll_OnlyTheFirstMatchInTheDirectionIsKept()
        {
            TextSearcher s = new TextSearcher(Pages());

            Assert.Equal(1, Find(s, "alpha", 2, false, false, false, false));
            Assert.Equal(72, s.Results[0].X);
            Assert.Equal(1, Find(s, "alpha", 2, false, true, false, false));
            Assert.True(s.Results[0].X > 72 + 40);
        }

        [Fact]
        public void WholeDocument_CollectsAllPagesInOrder_OrStopsAfterTheFirstPageWithResults()
        {
            TextSearcher s = new TextSearcher(Pages());

            Assert.Equal(4, Find(s, "alpha", 1, false, false, true, true));
            Assert.Equal(new[] { 1, 2, 2, 2 }, s.Results.Select(h => h.Page).ToArray());
            Assert.Equal(1, Find(s, "alpha", 1, false, false, true, true, stop: true));
            Assert.Equal(1, Find(s, "alpha", 2, false, false, true, true, stop: true));
            Assert.Equal(3, Find(s, "alpha", 2, false, false, true, true, stop: true, start: TextSearchStart.FromCurrent));
            Assert.Equal(2, Find(s, "Hello", 1, false, false, true, true));
        }

        [Fact]
        public void WholeDocument_FromCurrentStartsAtThePage_Backward_GoesTowardsTheFirstPage()
        {
            TextSearcher s = new TextSearcher(Pages());

            Assert.Equal(3, Find(s, "alpha", 2, false, false, true, true, start: TextSearchStart.FromCurrent));
            Assert.Equal(new[] { 2, 2, 2 }, s.Results.Select(h => h.Page).ToArray());
            Assert.Equal(1, Find(s, "alpha", 1, false, true, false, true));
            Assert.Equal(2, s.Results[0].Page);
            Assert.Equal(4, Find(s, "alpha", 3, false, true, true, true, start: TextSearchStart.FromCurrent));
            Assert.Equal(new[] { 1, 2, 2, 2 }, s.Results.Select(h => h.Page).ToArray());
        }

        [Fact]
        public void EmptyTextOrEmptyPage_FindsNothing()
        {
            TextSearcher s = new TextSearcher(Pages());

            Assert.Equal(0, Find(s, "", 1, false, false, true, true));
            Assert.Equal(0, Find(s, "x", 3, false, false, true, false));
            Assert.Equal(0, new TextSearcher(new List<TextPageLayout>()).FindText("a", 1, TextSearchStart.FromBegin, false, false, true, true));
        }

        [Fact]
        public void FindFirstNextPrevious_WalkTheHitsAndWrap()
        {
            TextSearcher s = new TextSearcher(Pages());

            Assert.Equal(1, s.FindFirst("alpha", 1, TextSearchStart.FromBegin, false, false));
            Assert.Equal(1, s.Current.Page);
            Assert.Equal(1, s.FindNext());
            Assert.Equal(2, s.Current.Page);
            Assert.Equal(1, s.FindPrevious());
            Assert.Equal(1, s.Current.Page);
            Assert.Equal(1, s.FindPrevious());
            Assert.Equal(2, s.Current.Page);
            Assert.Equal(s.Results.Count - 1, s.Results.ToList().IndexOf(s.Current));
        }

        [Fact]
        public void FindFirstBackward_StartsAtTheLastHit_AndNothingFoundGivesZero()
        {
            TextSearcher s = new TextSearcher(Pages());

            Assert.Equal(1, s.FindFirst("alpha", 1, TextSearchStart.FromBegin, true, false));
            Assert.Equal(2, s.Current.Page);
            Assert.True(s.Current.X > 72 + 40);
            Assert.Equal(0, s.FindFirst("nowhere", 1, TextSearchStart.FromBegin, false, false));
            Assert.Null(s.Current);
            Assert.Equal(0, s.FindNext());
            Assert.Equal(0, s.FindPrevious());
        }

        [Fact]
        public void FindFirst_UsesTheCaseSensitiveProperty()
        {
            TextSearcher s = new TextSearcher(Pages());
            s.CaseSensitive = true;

            Assert.Equal(1, s.FindFirst("ALPHA", 1, TextSearchStart.FromBegin, false, false));
            Assert.Single(s.Results);
            Assert.Equal(2, s.Results[0].Page);
        }
    }
}
