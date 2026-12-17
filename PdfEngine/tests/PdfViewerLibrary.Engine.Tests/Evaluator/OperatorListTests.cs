using System.Collections.Generic;
using PdfViewerLibrary.Engine.Evaluator;
using PdfViewerLibrary.Engine.Images;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Evaluator
{
    public class OperatorListTests
    {
        private static object[] T(double a, double b, double c, double d, double e, double f)
        {
            return new object[] { a, b, c, d, e, f };
        }

        private static OperatorList AddQuartets(int third, int n, System.Func<int, object[]> transform, System.Func<int, object[]> arg)
        {
            OperatorList list = new OperatorList(true);
            for (int i = 0; i < n; i++)
            {
                list.AddOp(Ops.Save);
                list.AddOp(Ops.Transform, transform(i));
                list.AddOp(third, arg(i));
                list.AddOp(Ops.Restore);
            }
            list.Flush();
            return list;
        }

        [Fact]
        public void OpsValuesMatchPdfJs()
        {
            Assert.Equal(1, Ops.Dependency);
            Assert.Equal(10, Ops.Save);
            Assert.Equal(66, Ops.PaintXObject);
            Assert.Equal(77, Ops.EndGroup);
            Assert.Equal(80, Ops.BeginAnnotation);
            Assert.Equal(85, Ops.PaintImageXObject);
            Assert.Equal(91, Ops.ConstructPath);
            Assert.Equal(94, Ops.RawFillPath);
            Assert.Equal(4, DrawOps.ClosePath);
        }

        [Fact]
        public void NoOptimizerKeepsOps()
        {
            OperatorList list = new OperatorList();
            for (int i = 0; i < 5; i++)
            {
                list.AddOp(Ops.Save);
                list.AddOp(Ops.Transform, T(1, 0, 0, 1, i, 0));
                list.AddOp(Ops.PaintImageXObject, new object[] { "img" });
                list.AddOp(Ops.Restore);
            }
            list.Flush();
            Assert.Equal(20, list.Length);
            list = new OperatorList();
            list.AddOp(Ops.Save);
            Assert.Equal(1, list.Length);
            Assert.Null(list.ArgsArray[0]);
        }

        [Fact]
        public void DependenciesAreAddedOnce()
        {
            OperatorList list = new OperatorList();
            list.AddDependency("a");
            list.AddDependency("a");
            list.AddDependencies(new[] { "b", "a" });
            Assert.Equal(2, list.Length);
            Assert.Equal(2, list.Dependencies.Count);
            Assert.Equal(Ops.Dependency, list.FnArray[1]);
            Assert.Equal(2, list.TotalLength);
        }

        [Fact]
        public void ImageRepeatFoldsThreeOrMore()
        {
            OperatorList list = AddQuartets(Ops.PaintImageXObject, 4, i => T(10, 0, 0, 5, i * 7, i * 3), i => new object[] { "img_1" });
            Assert.Equal(new[] { Ops.PaintImageXObjectRepeat }, list.FnArray.ToArray());
            object[] a = list.ArgsArray[0];
            Assert.Equal("img_1", a[0]);
            Assert.Equal(10.0, a[1]);
            Assert.Equal(5.0, a[2]);
            Assert.Equal(new float[] { 0, 0, 7, 3, 14, 6, 21, 9 }, (float[])a[3]);
        }

        [Fact]
        public void ImageRepeatNotAppliedBelowMinimumOrOnDifferentImages()
        {
            OperatorList list = AddQuartets(Ops.PaintImageXObject, 2, i => T(10, 0, 0, 5, i, 0), i => new object[] { "img_1" });
            Assert.Equal(8, list.Length);
            list = AddQuartets(Ops.PaintImageXObject, 6, i => T(10, 0, 0, 5, i, 0), i => new object[] { i < 3 ? "a" : "b" });
            Assert.Equal(new[] { Ops.PaintImageXObjectRepeat, Ops.PaintImageXObjectRepeat }, list.FnArray.ToArray());
            list = AddQuartets(Ops.PaintImageXObject, 5, i => T(10, 1, 0, 5, i, 0), i => new object[] { "a" });
            Assert.Equal(20, list.Length);
        }

        [Fact]
        public void SameImageMaskBecomesRepeat()
        {
            ImageMaskData mask = new ImageMaskData { Width = 8, Height = 1, Data = new byte[1] };
            OperatorList list = AddQuartets(Ops.PaintImageMaskXObject, 12, i => T(8, 0, 0, 1, i * 9, 2), i => new object[] { mask });
            Assert.Equal(new[] { Ops.PaintImageMaskXObjectRepeat }, list.FnArray.ToArray());
            float[] positions = (float[])list.ArgsArray[0][5];
            Assert.Equal(24, positions.Length);
            Assert.Same(mask, list.ArgsArray[0][0]);
        }

        [Fact]
        public void DifferentImageMasksBecomeGroup()
        {
            OperatorList list = AddQuartets(Ops.PaintImageMaskXObject, 12, i => T(8, 0, 0, 1, i * 9, 2),
                i => new object[] { new ImageMaskData { Width = 8, Height = 1, Data = new byte[] { (byte)i } } });
            Assert.Equal(new[] { Ops.PaintImageMaskXObjectGroup }, list.FnArray.ToArray());
            List<ImageMaskGroupItem> items = (List<ImageMaskGroupItem>)list.ArgsArray[0][0];
            Assert.Equal(12, items.Count);
            Assert.Equal(11, items[11].Data[0]);
        }

        [Fact]
        public void FewImageMasksAreLeftAlone()
        {
            ImageMaskData mask = new ImageMaskData { Width = 8, Height = 1, Data = new byte[1] };
            OperatorList list = AddQuartets(Ops.PaintImageMaskXObject, 9, i => T(8, 0, 0, 1, i, 0), i => new object[] { mask });
            Assert.Equal(36, list.Length);
        }

        [Fact]
        public void InlineImagesArePackedInOneAtlas()
        {
            OperatorList list = AddQuartets(Ops.PaintInlineImageXObject, 12, i => T(4, 0, 0, 1, i * 4, 0), i =>
            {
                byte[] d = new byte[4 * 1 * 4];
                for (int k = 0; k < d.Length; k++)
                {
                    d[k] = (byte)(i + 1);
                }
                return new object[] { new ImageData { Width = 4, Height = 1, Kind = ImageKind.Rgba32Bpp, Data = d } };
            });
            Assert.Equal(new[] { Ops.PaintInlineImageXObjectGroup }, list.FnArray.ToArray());
            ImageData atlas = (ImageData)list.ArgsArray[0][0];
            List<InlineImageGroupItem> map = (List<InlineImageGroupItem>)list.ArgsArray[0][1];
            Assert.Equal(12, map.Count);
            Assert.Equal(1, map[0].X);
            Assert.Equal(1, map[0].Y);
            Assert.Equal(map[0].X + 6, map[1].X);
            Assert.Equal(atlas.Width * atlas.Height * 4, atlas.Data.Length);
            int off = (map[2].X + map[2].Y * atlas.Width) * 4;
            Assert.Equal(3, atlas.Data[off]);
            // the row above is padding with the first row, the pixel left of the image extends the border
            Assert.Equal(3, atlas.Data[off - atlas.Width * 4]);
            Assert.Equal(3, atlas.Data[off - 4]);
        }

        // pdf.js compares the showText arguments with the setFont arguments (iterateShowTextGroup), so runs only fold
        // when showText carries the same first two arguments as setFont; the port keeps that behaviour.
        private static OperatorList TextRuns(int n, object font, bool showTextLikeSetFont)
        {
            OperatorList list = new OperatorList(true);
            for (int i = 0; i < n; i++)
            {
                list.AddOp(Ops.BeginText);
                list.AddOp(Ops.SetFont, new object[] { font, 12.0 });
                list.AddOp(Ops.SetTextMatrix, T(1, 0, 0, 1, i, 0));
                list.AddOp(Ops.ShowText, showTextLikeSetFont ? new object[] { font, 12.0 } : new object[] { "t" + i });
                list.AddOp(Ops.EndText);
            }
            list.Flush();
            return list;
        }

        [Fact]
        public void TextRunsWithSameFontShareOneTextObject()
        {
            OperatorList list = TextRuns(4, "g_font", true);
            Assert.Equal(new[] { Ops.BeginText, Ops.SetFont, Ops.SetTextMatrix, Ops.ShowText, Ops.SetTextMatrix, Ops.ShowText,
                Ops.SetTextMatrix, Ops.ShowText, Ops.SetTextMatrix, Ops.ShowText, Ops.EndText }, list.FnArray.ToArray());
        }

        [Fact]
        public void TextRunsAreKeptWhenShowTextArgsDifferFromSetFont()
        {
            Assert.Equal(20, TextRuns(4, "g_font", false).Length);
        }

        [Fact]
        public void TwoTextRunsAreNotMerged()
        {
            Assert.Equal(10, TextRuns(2, "g_font", true).Length);
        }

        [Fact]
        public void ConstructPathIsFoldedAndTransformApplied()
        {
            float[] buffer = { DrawOps.MoveTo, 1, 2, DrawOps.LineTo, 3, 4, DrawOps.CurveTo, 1, 1, 2, 2, 3, 3 };
            float[] minMax = { 1, 1, 3, 4 };
            OperatorList list = new OperatorList(true);
            list.AddOp(Ops.Save);
            list.AddOp(Ops.Transform, T(2, 0, 0, 3, 10, 20));
            list.AddOp(Ops.ConstructPath, new object[] { Ops.Fill, new object[] { buffer }, minMax });
            list.AddOp(Ops.Restore);
            list.Flush();
            Assert.Equal(new[] { Ops.ConstructPath }, list.FnArray.ToArray());
            Assert.Equal(new float[] { 12, 26 }, new[] { buffer[1], buffer[2] });
            Assert.Equal(new float[] { 16, 32 }, new[] { buffer[4], buffer[5] });
            Assert.Equal(new float[] { 12, 23, 14, 26, 16, 29 }, new[] { buffer[7], buffer[8], buffer[9], buffer[10], buffer[11], buffer[12] });
            Assert.Equal(new float[] { 12, 23, 16, 32 }, minMax);
        }

        [Fact]
        public void StrokedConstructPathWithScaleIsKept()
        {
            OperatorList list = new OperatorList(true);
            list.AddOp(Ops.Save);
            list.AddOp(Ops.Transform, T(2, 0, 0, 2, 0, 0));
            list.AddOp(Ops.ConstructPath, new object[] { Ops.Stroke, new object[] { new float[] { 0, 1, 1 } }, new float[] { 1, 1, 1, 1 } });
            list.AddOp(Ops.Restore);
            list.Flush();
            Assert.Equal(4, list.Length);

            list = new OperatorList(true);
            list.AddOp(Ops.Save);
            list.AddOp(Ops.Transform, T(1, 0, 0, 1, 5, 5));
            list.AddOp(Ops.ConstructPath, new object[] { Ops.Stroke, new object[] { new float[] { 0, 1, 1 } }, new float[] { 1, 1, 1, 1 } });
            list.AddOp(Ops.Restore);
            list.Flush();
            Assert.Equal(1, list.Length);
        }

        [Fact]
        public void UnrelatedOpsPassThrough()
        {
            OperatorList list = new OperatorList(true);
            list.AddOp(Ops.Save);
            list.AddOp(Ops.Transform, T(1, 0, 0, 1, 0, 0));
            list.AddOp(Ops.Fill);
            list.AddOp(Ops.Restore);
            list.Flush();
            Assert.Equal(new[] { Ops.Save, Ops.Transform, Ops.Fill, Ops.Restore }, list.FnArray.ToArray());
        }

        [Fact]
        public void CheckedOperatorListTracksIsolation()
        {
            CheckedOperatorList list = new CheckedOperatorList();
            list.AddOp(Ops.SetGState, new object[] { new object[] { new object[] { "BM", "source-over" }, new object[] { "SMask", false } } });
            Assert.False(list.NeedsIsolation);
            list.AddOp(Ops.SetGState, new object[] { new object[] { new object[] { "BM", "multiply" } } });
            Assert.True(list.NeedsIsolation);
            Assert.False(list.HasSoftMask);
            CheckedOperatorList outer = new CheckedOperatorList();
            outer.AddOp(Ops.BeginGroup, new object[] { list });
            Assert.True(outer.NeedsIsolation);
            list.AddOp(Ops.SetGState, new object[] { new object[] { new object[] { "SMask", new object() } } });
            Assert.True(list.HasSoftMask);
        }
    }
}
