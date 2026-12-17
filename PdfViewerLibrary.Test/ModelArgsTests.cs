using System.Drawing;
using PdfViewerLibrary.Args;
using PdfViewerLibrary.ColorControls.Model;
using PdfViewerLibrary.Model;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Tests of the event argument types raised by the viewer.
    /// </summary>
    public class ModelArgsTests
    {
        [Fact]
        public void ExportJpgProgressArgs_CarriesProgressAndAReturnValue()
        {
            var args = new ExportJpgProgressArgs(10, 3) { ReturnValue = true };

            Assert.Equal(10, args.PageCount);
            Assert.Equal(3, args.CurrentPage);
            Assert.True(args.ReturnValue);
        }

        [Fact]
        public void RenderNotifyFinishedArgs_CarriesPageAndOutcome()
        {
            var args = new RenderNotifyFinishedArgs(4, true);

            Assert.Equal(4, args.Page);
            Assert.True(args.Success);
        }

        [Fact]
        public void PaintArgs_CarriesTheDrawingContext()
        {
            using (var bitmap = new Bitmap(1, 1))
            using (var graphics = Graphics.FromImage(bitmap))
            {
                var args = new PaintArgs(new Rectangle(1, 2, 3, 4), new Point(5, 6), graphics);

                Assert.Equal(new Rectangle(1, 2, 3, 4), args.View);
                Assert.Equal(new Point(5, 6), args.Location);
                Assert.Same(graphics, args.G);
            }
        }

        [Fact]
        public void SearchArgs_CarriesEverySearchOption()
        {
            var args = new SearchArgs("text", true, false, true, false, true, false) { ReturnValue = 7 };

            Assert.Equal("text", args.Text);
            Assert.True(args.FromBegin);
            Assert.False(args.Exact);
            Assert.True(args.WholeDoc);
            Assert.False(args.FindNext);
            Assert.True(args.Up);
            Assert.False(args.WholeWord);
            Assert.Equal(7, args.ReturnValue);
        }

        [Fact]
        public void FileNameEventArgs_CarriesTheFileName()
        {
            Assert.Equal(@"c:\doc.pdf", new FileNameEventArgs(@"c:\doc.pdf").FileName);
        }

        [Fact]
        public void ColorChangedEventArgs_CarriesTheColor()
        {
            Assert.Equal(Color.Red, new ColorChangedEventArgs(Color.Red).Color);
        }
    }
}
