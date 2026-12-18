using System;
using System.Collections.Generic;
using System.IO;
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

        private static string TempTree(out string root)
        {
            root = Path.Combine(Path.GetTempPath(), "fonts-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root, "a", "b"));
            return root;
        }

        [Fact]
        public void IndexingSkipsMissingRootsAndFindsNestedFilesIgnoringCase()
        {
            string root;
            TempTree(out root);
            try
            {
                string nested = Path.Combine(root, "a", "b", "LiberationSans-Regular.ttf");
                File.WriteAllBytes(nested, new byte[1]);
                Dictionary<string, string> index = SubstituteFont.IndexFontRoots(new[] { Path.Combine(root, "missing"), root });
                Assert.Equal(nested, index["liberationsans-regular.TTF"]);
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        [Fact]
        public void CandidatesListTheWindowsNameFirstThenTheFallbacksInOrder()
        {
            string root;
            TempTree(out root);
            try
            {
                string arial = Path.Combine(root, "arial.ttf");
                string lib = Path.Combine(root, "a", "LiberationSans-Regular.ttf");
                string arimo = Path.Combine(root, "a", "b", "Arimo-Regular.ttf");
                foreach (string f in new[] { arial, lib, arimo }) File.WriteAllBytes(f, new byte[1]);
                Dictionary<string, string> index = SubstituteFont.IndexFontRoots(new[] { root });
                Assert.Equal(new[] { arial, lib, arimo }, SubstituteFont.UnixCandidates(index, "arial.ttf").ToArray());
                File.Delete(arial);
                index = SubstituteFont.IndexFontRoots(new[] { root });
                Assert.Equal(new[] { lib, arimo }, SubstituteFont.UnixCandidates(index, "arial.ttf").ToArray());
                Assert.Empty(SubstituteFont.UnixCandidates(index, "nothing.ttf"));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }
    }
}
