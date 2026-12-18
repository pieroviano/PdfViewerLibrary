using System.Linq;
using PdfViewerLibrary.Engine.Fonts;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Rendering
{
    public class SubstituteFontUnixNamesTests
    {
        [Theory]
        [InlineData("arial.ttf", "LiberationSans-Regular.ttf")]
        [InlineData("TIMESBI.TTF", "LiberationSerif-BoldItalic.ttf")]
        [InlineData("cour.ttf", "LiberationMono-Regular.ttf")]
        [InlineData("simsun.ttc", "DroidSansFallbackFull.ttf")]
        [InlineData("msyh.ttc", "PingFang.ttc")]
        [InlineData("malgun.ttf", "AppleSDGothicNeo.ttc")]
        public void WindowsFontFilesHaveLinuxAndMacFallbackNames(string windowsFile, string expected)
        {
            Assert.Contains(expected, SubstituteFont.UnixFallbackNames(windowsFile));
        }

        [Fact]
        public void UnknownFilesHaveNoFallback()
        {
            Assert.Empty(SubstituteFont.UnixFallbackNames("nothing.ttf"));
            Assert.Empty(SubstituteFont.UnixFallbackNames(null));
        }
    }
}
