// Ported from: core/fxge/cfx_path_unittest.cpp
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
using PdfViewerLibrary.Engine.Rendering;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Rendering
{
    public class CfxPathPdfiumTests
    {
        private static CfxPointF P(float x, float y) { return new CfxPointF(x, y); }

        private static void AssertRect(CfxFloatRect expected, CfxFloatRect? actual)
        {
            Assert.True(actual.HasValue);
            Assert.True(expected == actual.Value, "expected " + expected.Left + "," + expected.Bottom + "," + expected.Right + "," + expected.Top
                + " actual " + actual.Value.Left + "," + actual.Value.Bottom + "," + actual.Value.Right + "," + actual.Value.Top);
        }

        [Fact]
        public void BasicTest()
        {
          CfxPath path = new CfxPath();
          path.AppendRect(/*left=*/1, /*bottom=*/2, /*right=*/3, /*top=*/5);
          Assert.Equal(5, path.GetPoints().Count);
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(1, 2, 3, 5), path.GetRect(null));
          AssertRect(new CfxFloatRect(1, 2, 3, 5), path.GetBoundingBox());

          CfxMatrix kScaleMatrix = new CfxMatrix(1, 0, 0, 2, 60, 70);
          AssertRect(new CfxFloatRect(61, 74, 63, 80), path.GetRect(kScaleMatrix));
          AssertRect(new CfxFloatRect(1, 2, 3, 5), path.GetBoundingBox());

          path.Clear();
          Assert.Empty(path.GetPoints());
          Assert.False(path.IsRect());
          AssertRect(new CfxFloatRect(), path.GetBoundingBox());

          // 4 points without a closed path does not make a rect.
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          path.AppendPoint(P(1, 1), CfxPointType.Line);
          path.AppendPoint(P(1, 0), CfxPointType.Line);
          Assert.Equal(4, path.GetPoints().Count);
          Assert.False(path.IsRect());
          Assert.False(path.GetRect(null).HasValue);
          AssertRect(new CfxFloatRect(0, 0, 1, 1), path.GetBoundingBox());

          // 4 points with a closed path makes a rect.
          path.ClosePath();
          Assert.Equal(4, path.GetPoints().Count);
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(0, 0, 1, 1), path.GetRect(null));
          AssertRect(new CfxFloatRect(0, 0, 1, 1), path.GetBoundingBox());

          path.Transform(kScaleMatrix);
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(60, 70, 61, 72), path.GetRect(null));
          AssertRect(new CfxFloatRect(60, 70, 61, 72), path.GetBoundingBox());

          path.Clear();
          path.AppendFloatRect(new CfxFloatRect(1, 2, 3, 5));
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(1, 2, 3, 5), path.GetRect(null));
          AssertRect(new CfxFloatRect(1, 2, 3, 5), path.GetBoundingBox());
        }


        [Fact]
        public void ShearTransform()
        {
          CfxPath path = new CfxPath();
          path.AppendRect(/*left=*/1, /*bottom=*/2, /*right=*/3, /*top=*/5);

          CfxMatrix kShearMatrix = new CfxMatrix(1, 2, 0, 1, 0, 0);
          Assert.True(path.IsRect());
          Assert.False(path.GetRect(kShearMatrix).HasValue);
          AssertRect(new CfxFloatRect(1, 2, 3, 5), path.GetBoundingBox());

          path.Transform(kShearMatrix);
          Assert.False(path.IsRect());
          Assert.False(path.GetRect(null).HasValue);
          AssertRect(new CfxFloatRect(1, 4, 3, 11), path.GetBoundingBox());

          CfxMatrix shear_inverse_matrix = kShearMatrix.GetInverse();
          AssertRect(new CfxFloatRect(1, 2, 3, 5), path.GetRect(shear_inverse_matrix));
          AssertRect(new CfxFloatRect(1, 4, 3, 11), path.GetBoundingBox());

          path.Transform(shear_inverse_matrix);
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(1, 2, 3, 5), path.GetRect(null));
          AssertRect(new CfxFloatRect(1, 2, 3, 5), path.GetBoundingBox());
        }


        [Fact]
        public void MicroShearTransformTolerance()
        {
          CfxPath path = new CfxPath();
          path.AppendRect(/*left=*/1, /*bottom=*/2, /*right=*/3, /*top=*/5);

          CfxMatrix kMicroDeviationMatrix = new CfxMatrix(1.0f, 0.0f, -4.69486423e-08f, 1.0f, 0.0f, 0.0f);
          Assert.True(path.IsRect());
          CfxFloatRect? rect = path.GetRect(kMicroDeviationMatrix);
          Assert.True(rect.HasValue);
          CfxMatrixTests.AssertFloat(1.0f, rect.Value.Left);
          CfxMatrixTests.AssertFloat(2.0f, rect.Value.Bottom);
          CfxMatrixTests.AssertFloat(3.0f, rect.Value.Right);
          CfxMatrixTests.AssertFloat(5.0f, rect.Value.Top);
        }


        [Fact]
        public void FivePointRectFuzzyEndpoints()
        {
          CfxPath path = new CfxPath();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          path.AppendPoint(P(1e-7f, -1e-7f), CfxPointType.Line);
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetRect(null));
        }


        [Fact]
        public void Hexagon()
        {
          CfxPath path = new CfxPath();
          path.AppendPoint(P(1, 0), CfxPointType.Move);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(3, 1), CfxPointType.Line);
          path.AppendPoint(P(2, 2), CfxPointType.Line);
          path.AppendPoint(P(1, 2), CfxPointType.Line);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          Assert.Equal(6, path.GetPoints().Count);
          Assert.Equal(CfxPointType.Line, path.GetType(5));
          Assert.False(path.IsClosingFigure(5));
          Assert.False(path.IsRect());
          Assert.False(path.GetRect(null).HasValue);
          AssertRect(new CfxFloatRect(0, 0, 3, 2), path.GetBoundingBox());

          path.ClosePath();
          Assert.Equal(6, path.GetPoints().Count);
          Assert.Equal(CfxPointType.Line, path.GetType(5));
          Assert.True(path.IsClosingFigure(5));
          Assert.False(path.IsRect());
          Assert.False(path.GetRect(null).HasValue);

          // Calling ClosePath() repeatedly makes no difference.
          path.ClosePath();
          Assert.Equal(6, path.GetPoints().Count);
          Assert.Equal(CfxPointType.Line, path.GetType(5));
          Assert.True(path.IsClosingFigure(5));
          Assert.False(path.IsRect());
          Assert.False(path.GetRect(null).HasValue);

          // A hexagon with the same start/end point is still not a rectangle.
          path.Clear();
          path.AppendPoint(P(1, 0), CfxPointType.Move);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(3, 1), CfxPointType.Line);
          path.AppendPoint(P(2, 2), CfxPointType.Line);
          path.AppendPoint(P(1, 2), CfxPointType.Line);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          path.AppendPoint(P(1, 0), CfxPointType.Line);
          Assert.False(path.IsRect());
          Assert.False(path.GetRect(null).HasValue);
          AssertRect(new CfxFloatRect(0, 0, 3, 2), path.GetBoundingBox());
        }


        [Fact]
        public void ClosePath()
        {
          // The path starts out open.
          CfxPath path = new CfxPath();
          path.AppendLine(P(0, 0), P(0, 1));
          path.AppendLine(P(0, 1), P(1, 1));
          path.AppendLine(P(1, 1), P(1, 0));
          Assert.Equal(4, path.GetPoints().Count);
          Assert.Equal(CfxPointType.Line, path.GetType(3));
          Assert.False(path.IsClosingFigure(3));
          Assert.False(path.IsRect());
          Assert.False(path.GetRect(null).HasValue);

          CfxMatrix kIdentityMatrix = CfxMatrix.Identity;
          Assert.True(kIdentityMatrix.IsIdentity);
          Assert.False(path.GetRect(kIdentityMatrix).HasValue);

          path.ClosePath();
          Assert.Equal(4, path.GetPoints().Count);
          Assert.Equal(CfxPointType.Line, path.GetType(3));
          Assert.True(path.IsClosingFigure(3));
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(0, 0, 1, 1), path.GetRect(null));

          // Calling ClosePath() repeatedly makes no difference.
          path.ClosePath();
          Assert.Equal(4, path.GetPoints().Count);
          Assert.Equal(CfxPointType.Line, path.GetType(3));
          Assert.True(path.IsClosingFigure(3));
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(0, 0, 1, 1), path.GetRect(null));

          path.AppendPointAndClose(P(0, 0), CfxPointType.Line);
          Assert.Equal(5, path.GetPoints().Count);
          Assert.Equal(CfxPointType.Line, path.GetType(3));
          Assert.True(path.IsClosingFigure(3));
          Assert.Equal(CfxPointType.Line, path.GetType(4));
          Assert.True(path.IsClosingFigure(4));
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(0, 0, 1, 1), path.GetRect(null));
        }


        [Fact]
        public void FivePointRect()
        {
          CfxPath path = new CfxPath();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          Assert.Equal(5, path.GetPoints().Count);
          Assert.Equal(CfxPointType.Line, path.GetType(4));
          Assert.False(path.IsClosingFigure(4));
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetRect(null));

          path.ClosePath();
          Assert.Equal(5, path.GetPoints().Count);
          Assert.Equal(CfxPointType.Line, path.GetType(4));
          Assert.True(path.IsClosingFigure(4));
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetRect(null));

          // 4-point rect with a duplicate point.
          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          Assert.Equal(5, path.GetPoints().Count);
          Assert.False(path.IsRect());
          Assert.False(path.GetRect(null).HasValue);

          path.ClosePath();
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetRect(null));

          // 4-point rect with a collinear point on an edge.
          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(1, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPointAndClose(P(0, 1), CfxPointType.Line);
          Assert.Equal(5, path.GetPoints().Count);
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetRect(null));

          // 4-point rect with a collinear point on the closing edge.
          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          path.AppendPointAndClose(P(0, 0.1f), CfxPointType.Line);
          Assert.Equal(5, path.GetPoints().Count);
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetRect(null));
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetBoundingBox());
        }


        [Fact]
        public void SixPlusPointRect()
        {
          CfxPath path = new CfxPath();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetRect(null));
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetBoundingBox());

          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetRect(null));
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetBoundingBox());

          // 4-point rect with duplicate points that does not repeat the start point at
          // the end.
          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          path.AppendPointAndClose(P(0, 1), CfxPointType.Line);
          Assert.Equal(6, path.GetPoints().Count);
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetRect(null));
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetBoundingBox());
        }


        [Fact]
        public void GetRectOppositeCorner()
        {
          CfxPath path = new CfxPath();
          path.AppendRect(/*left=*/1, /*bottom=*/2, /*right=*/3, /*top=*/5);
          Assert.Equal((CfxPointF?)new CfxPointF(3, 5), path.GetRectOppositeCorner());

          // A duplicate point makes GetPoints()[2] a point on the first edge.
          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          Assert.Equal((CfxPointF?)new CfxPointF(2, 0), path.GetPoints()[2].Point);
          Assert.Equal((CfxPointF?)new CfxPointF(2, 1), path.GetRectOppositeCorner());

          // So does an extra point in the middle of the first edge.
          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(1, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          path.AppendPointAndClose(P(0, 0), CfxPointType.Line);
          Assert.Equal((CfxPointF?)new CfxPointF(2, 0), path.GetPoints()[2].Point);
          Assert.Equal((CfxPointF?)new CfxPointF(2, 1), path.GetRectOppositeCorner());

          // Same as above, but closed without repeating the first point.
          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(1, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPointAndClose(P(0, 1), CfxPointType.Line);
          Assert.Equal((CfxPointF?)new CfxPointF(2, 0), path.GetPoints()[2].Point);
          Assert.Equal((CfxPointF?)new CfxPointF(2, 1), path.GetRectOppositeCorner());

          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(3, 1), CfxPointType.Line);
          path.AppendPointAndClose(P(0, 1), CfxPointType.Line);
          Assert.False(path.GetRectOppositeCorner().HasValue);
        }


        [Fact]
        public void SixPlusPointRectWithCollinearPoints()
        {
          // A rectangle with an extra point in the middle of its bottom edge, closed
          // with "h". This is how some PDF generators emit rectangular clip paths.
          CfxPath path = new CfxPath();
          path.AppendPoint(P(0, 1), CfxPointType.Move);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(1, 0), CfxPointType.Line);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          path.AppendPointAndClose(P(0, 1), CfxPointType.Line);
          Assert.Equal(6, path.GetPoints().Count);
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetRect(null));

          CfxMatrix kScaleMatrix = new CfxMatrix(1, 0, 0, 2, 60, 70);
          AssertRect(new CfxFloatRect(60, 70, 62, 72), path.GetRect(kScaleMatrix));

          // An extra point on a vertical edge.
          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 0.5f), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          path.AppendPointAndClose(P(0, 0), CfxPointType.Line);
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetRect(null));

          // Extra points on two edges.
          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(1, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPoint(P(1, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          path.AppendPointAndClose(P(0, 0), CfxPointType.Line);
          Assert.Equal(7, path.GetPoints().Count);
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(60, 70, 62, 72), path.GetRect(kScaleMatrix));

          // Same as above, but closed without repeating the first point.
          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(1, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPoint(P(1, 1), CfxPointType.Line);
          path.AppendPointAndClose(P(0, 1), CfxPointType.Line);
          Assert.Equal(6, path.GetPoints().Count);
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetRect(null));
          AssertRect(new CfxFloatRect(60, 70, 62, 72), path.GetRect(kScaleMatrix));

          // A point that goes past the corner and back is not in between its
          // neighbors, so the path is not a rectangle.
          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(3, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          path.AppendPointAndClose(P(0, 0), CfxPointType.Line);
          Assert.False(path.IsRect());
          Assert.False(path.GetRect(null).HasValue);

          // Collinear points on a diagonal line are not dropped.
          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(1, 1), CfxPointType.Line);
          path.AppendPoint(P(2, 2), CfxPointType.Line);
          path.AppendPoint(P(2, 3), CfxPointType.Line);
          path.AppendPoint(P(0, 3), CfxPointType.Line);
          path.AppendPointAndClose(P(0, 0), CfxPointType.Line);
          Assert.False(path.IsRect());
          Assert.False(path.GetRect(null).HasValue);
        }


        [Fact]
        public void NotRect()
        {
          CfxPath path = new CfxPath();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 0.1f), CfxPointType.Line);
          Assert.False(path.IsRect());
          Assert.False(path.GetRect(null).HasValue);
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetBoundingBox());

          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(3, 1), CfxPointType.Line);
          path.AppendPointAndClose(P(0, 1), CfxPointType.Line);
          Assert.False(path.IsRect());
          Assert.False(path.GetRect(null).HasValue);
          AssertRect(new CfxFloatRect(0, 0, 3, 1), path.GetBoundingBox());

          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPointAndClose(P(0, 1), CfxPointType.Move);
          Assert.False(path.IsRect());
          Assert.False(path.GetRect(null).HasValue);
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetBoundingBox());

          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(3, 0), CfxPointType.Line);
          path.AppendPointAndClose(P(0, 1), CfxPointType.Line);
          Assert.False(path.IsRect());
          Assert.False(path.GetRect(null).HasValue);
          AssertRect(new CfxFloatRect(0, 0, 3, 1), path.GetBoundingBox());

          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          Assert.False(path.IsRect());
          Assert.False(path.GetRect(null).HasValue);
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetBoundingBox());

          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          Assert.False(path.IsRect());
          Assert.False(path.GetRect(null).HasValue);
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetBoundingBox());

          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPointAndClose(P(2, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          Assert.False(path.IsRect());
          Assert.False(path.GetRect(null).HasValue);
          AssertRect(new CfxFloatRect(0, 0, 2, 1), path.GetBoundingBox());

          path.Clear();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(2, 0), CfxPointType.Line);
          path.AppendPoint(P(2, 1), CfxPointType.Line);
          path.AppendPoint(P(2, 2), CfxPointType.Line);
          Assert.False(path.IsRect());
          Assert.False(path.GetRect(null).HasValue);
          CfxMatrix kScaleMatrix = new CfxMatrix(1, 0, 0, 2, 60, 70);
          Assert.False(path.GetRect(kScaleMatrix).HasValue);
          AssertRect(new CfxFloatRect(0, 0, 2, 2), path.GetBoundingBox());
        }


        [Fact]
        public void EmptyRect()
        {
          // Document existing behavior where an empty rect is still considered a rect.
          CfxPath path = new CfxPath();
          path.AppendPoint(P(0, 0), CfxPointType.Move);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 1), CfxPointType.Line);
          path.AppendPoint(P(0, 0), CfxPointType.Line);
          Assert.True(path.IsRect());
          AssertRect(new CfxFloatRect(0, 0, 0, 1), path.GetRect(null));
          AssertRect(new CfxFloatRect(0, 0, 0, 1), path.GetBoundingBox());
        }


        [Fact]
        public void Append()
        {
          CfxPath path = new CfxPath();
          path.AppendPoint(P(5, 6), CfxPointType.Move);
          Assert.Single(path.GetPoints());
          Assert.Equal((CfxPointF?)new CfxPointF(5, 6), path.GetPoint(0));

          CfxPath empty_path = new CfxPath();
          path.Append(empty_path, null);
          Assert.Single(path.GetPoints());
          Assert.Equal((CfxPointF?)new CfxPointF(5, 6), path.GetPoint(0));

          path.Append(path, null);
          Assert.Equal(2, path.GetPoints().Count);
          Assert.Equal((CfxPointF?)new CfxPointF(5, 6), path.GetPoint(0));
          Assert.Equal((CfxPointF?)new CfxPointF(5, 6), path.GetPoint(1));

          CfxMatrix kScaleMatrix = new CfxMatrix(1, 0, 0, 2, 60, 70);
          path.Append(path, kScaleMatrix);
          Assert.Equal(4, path.GetPoints().Count);
          Assert.Equal((CfxPointF?)new CfxPointF(5, 6), path.GetPoint(0));
          Assert.Equal((CfxPointF?)new CfxPointF(5, 6), path.GetPoint(1));
          Assert.Equal((CfxPointF?)new CfxPointF(65, 82), path.GetPoint(2));
          Assert.Equal((CfxPointF?)new CfxPointF(65, 82), path.GetPoint(3));
        }


        [Fact]
        public void GetBoundingBoxForStrokePath()
        {
          const float kLineWidth = 1.0f;
          const float kMiterLimit = 1.0f;

          {
            // Test the case that the first/last point is "move" and it closes the
            // paths.
            CfxPath path = new CfxPath();
            path.AppendPoint(P(2, 0), CfxPointType.Move);
            path.ClosePath();
            AssertRect(new CfxFloatRect(2, 0, 2, 0),
                      path.GetBoundingBoxForStrokePath(kLineWidth, kMiterLimit));
          }

          {
            // Test on a regular rect path.
            CfxPath path = new CfxPath();
            path.AppendPoint(P(2, 0), CfxPointType.Move);
            path.AppendPoint(P(2, 1), CfxPointType.Line);
            path.AppendPoint(P(0, 1), CfxPointType.Line);
            path.AppendPoint(P(0, 0), CfxPointType.Line);
            path.ClosePath();
            AssertRect(new CfxFloatRect(-1, -1, 3, 2),
                      path.GetBoundingBoxForStrokePath(kLineWidth, kMiterLimit));

            // If the final point is "move" and the path remains open, it should not
            // affect the bounding rect.
            path.AppendPoint(P(20, 20), CfxPointType.Move);
            AssertRect(new CfxFloatRect(-1, -1, 3, 2),
                      path.GetBoundingBoxForStrokePath(kLineWidth, kMiterLimit));
          }
        }

    }
}
