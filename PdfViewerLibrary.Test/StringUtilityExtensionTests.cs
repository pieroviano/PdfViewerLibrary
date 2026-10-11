using System;
using PdfViewerLibrary;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Tests for <see cref="StringUtilityExtension" />. Used on extracted page text by PdfViewerControl.
    /// </summary>
    public class StringUtilityExtensionTests
    {
        private const int TabSize = 8; // the default ArgumentGetter supplies for "TabSize"

        [Fact]
        public void ReplaceTabsWithSpaces_LeavesTextWithoutTabsUnchanged()
        {
            Assert.Equal("hello world", "hello world".ReplaceTabsWithSpaces());
        }

        [Fact]
        public void ReplaceTabsWithSpaces_LeavesEmptyTextEmpty()
        {
            Assert.Equal("", "".ReplaceTabsWithSpaces());
        }

        [Fact]
        public void ReplaceTabsWithSpaces_RemovesEveryTabCharacter()
        {
            var result = "a\tb\tc".ReplaceTabsWithSpaces();

            Assert.DoesNotContain("\t", result);
        }

        [Theory]
        // a tab advances to the next multiple of TabSize, so the following text starts on a tab stop
        [InlineData("A\tB", "A       B")]           // tab at column 1 -> 7 spaces, B at column 8
        [InlineData("\tA", "        A")]            // tab at column 0 -> 8 spaces, A at column 8
        [InlineData("0123456\tB", "0123456 B")]     // tab at column 7 -> 1 space, B at column 8
        [InlineData("01234567\tB", "01234567        B")] // tab at column 8 -> 8 spaces, B at column 16
        public void ReplaceTabsWithSpaces_ExpandsTabToTheNextTabStop(string input, string expected)
        {
            Assert.Equal(expected, input.ReplaceTabsWithSpaces());
        }

        [Fact]
        public void ReplaceTabsWithSpaces_PutsTextAfterATabOnATabStopBoundary()
        {
            // Property form of the above: whatever TabSize is, the text following a tab
            // must begin at a column that is a multiple of it.
            var result = "A\tB".ReplaceTabsWithSpaces();

            Assert.Equal(0, result.IndexOf('B') % TabSize);
        }

        [Fact]
        public void ReplaceTabsWithSpaces_ExpandsConsecutiveTabsToConsecutiveTabStops()
        {
            var result = "\t\tA".ReplaceTabsWithSpaces();

            Assert.Equal(new string(' ', 2 * TabSize) + "A", result);
        }

        [Fact]
        public void ReplaceTabsWithSpaces_ExpandsTabsOnEveryLine()
        {
            var result = "A\tB\r\nC\tD".ReplaceTabsWithSpaces();

            Assert.Equal("A       B\r\nC       D", result);
        }

        [Fact]
        public void ReplaceTabsWithSpaces_KeepsTheTextWhenTheTabIsLast()
        {
            // the characters before the tab must survive
            Assert.StartsWith("AB", "AB\t".ReplaceTabsWithSpaces());
        }
    }
}
