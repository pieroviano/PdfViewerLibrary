using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using NSubstitute;
using PdfViewerLibrary.Controls;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Tests of <see cref="PdfImagesThumbView" />, which lists the images of a page as thumbnails.
    /// </summary>
    public class PdfImagesThumbViewTests
    {
        [Fact]
        public void LoadImageList_ShowsOneCroppedThumbnailPerImage()
        {
            Ui.Run(() =>
            {
                using (var wide = new Bitmap(200, 100))
                using (var tall = new Bitmap(50, 300))
                using (var view = new PdfImagesThumbView())
                {
                    var document = DocumentWithImages(3, wide, tall, null);
                    view.Items.Add("stale");

                    view.LoadImageList(document, 1);

                    // The missing image is skipped.
                    Assert.Equal(new[] { "Img0", "Img1" }, view.Items.Cast<ListViewItem>().Select(i => i.Text));
                    Assert.Equal(2, view.LargeImageList.Images.Count);
                    Assert.Equal(new Size(64, 64), view.LargeImageList.ImageSize);
                    Assert.Equal(View.LargeIcon, view.View);
                }
            });
        }

        [Fact]
        public void LoadImageList_ForAPageWithoutImages_ClearsTheList()
        {
            Ui.Run(() =>
            {
                using (var view = new PdfImagesThumbView())
                {
                    view.Items.Add("stale");

                    view.LoadImageList(DocumentWithImages(0), 1);

                    Assert.Empty(view.Items);
                }
            });
        }

        private static IPdfWrapper DocumentWithImages(int count, params Bitmap[] images)
        {
            var page = Substitute.For<IPdfPage>();
            page.ImagesCount.Returns(count);
            for (var i = 0; i < images.Length; i++)
            {
                page.GetImage(i).Returns(images[i]);
            }

            var document = Substitute.For<IPdfWrapper>();
            document.Pages.Returns(new Dictionary<int, IPdfPage> { [1] = page });
            return document;
        }
    }
}
