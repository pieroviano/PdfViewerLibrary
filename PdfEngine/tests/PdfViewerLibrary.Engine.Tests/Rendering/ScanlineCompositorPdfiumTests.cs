// Ported from: core/fxge/dib/cfx_scanlinecompositor_unittest.cpp
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
// Skipped: the PDF_USE_SKIA premultiplied tests and the *Simd* tests (Highway kernels are not ported).
// Pixels are flat byte arrays in B, G, R, A order.
using PdfViewerLibrary.Engine.Rendering.Dib;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Rendering
{
    public class ScanlineCompositorPdfiumTests
    {
        private static readonly byte[] kDestScan = {
            255, 100, 0, 0,
            255, 100, 0, 0,
            255, 100, 0, 255,
            255, 100, 0, 255,
            255, 100, 0, 100,
            255, 100, 0, 100,
            255, 100, 0, 200,
            255, 100, 0, 200,
        };
        private static readonly byte[] kSrcScan1 = {
            255, 100, 0, 0,
            255, 100, 0, 255,
            255, 100, 0, 0,
            255, 100, 0, 255,
            255, 100, 0, 100,
            255, 100, 0, 200,
            255, 100, 0, 100,
            255, 100, 0, 200,
        };
        private static readonly byte[] kSrcScan2 = {
            100, 0, 255, 0,
            100, 0, 255, 255,
            100, 0, 255, 0,
            100, 0, 255, 255,
            100, 0, 255, 100,
            100, 0, 255, 200,
            100, 0, 255, 100,
            100, 0, 255, 200,
        };
        private static readonly byte[] kSrcScan3 = {
            0, 255, 100, 0,
            0, 255, 100, 255,
            0, 255, 100, 0,
            0, 255, 100, 255,
            0, 255, 100, 100,
            0, 255, 100, 200,
            0, 255, 100, 100,
            0, 255, 100, 200,
        };

        private static void RunTest(ScanlineCompositor compositor, byte[] src, byte[] expectations)
        {
            byte[] dest = (byte[])kDestScan.Clone();
            compositor.CompositeRgbBitmapLine(dest, 0, src, 0, 8, null, 0);
            Assert.Equal(expectations, dest);
        }

        [Fact]
        public void CompositeRgbBitmapLineBgraNormal()
        {
  ScanlineCompositor compositor = new ScanlineCompositor();
  Assert.True(compositor.Init(FxDibFormat.Bgra, FxDibFormat.Bgra, null, 0, BlendMode.Normal, false));

  byte[] kExpectations1 = new byte[] {
      255, 100, 0, 0,
      255, 100, 0, 255,
      255, 100, 0, 255,
      255, 100, 0, 255,
      255, 100, 0, 161,
      255, 100, 0, 222,
      255, 100, 0, 222,
      255, 100, 0, 244,
  };
  RunTest(compositor, kSrcScan1, kExpectations1);
  byte[] kExpectations2 = new byte[] {
      100, 0, 255, 0,
      100, 0, 255, 255,
      255, 100, 0, 255,
      100, 0, 255, 255,
      158, 38, 158, 161,
      115, 10, 229, 222,
      185, 55, 114, 222,
      127, 18, 209, 244,
  };
  RunTest(compositor, kSrcScan2, kExpectations2);
  byte[] kExpectations3 = new byte[] {
      0, 255, 100, 0,
      0, 255, 100, 255,
      255, 100, 0, 255,
      0, 255, 100, 255,
      97, 196, 61, 161,
      26, 239, 89, 222,
      141, 169, 44, 222,
      46, 227, 81, 244,
  };
  RunTest(compositor, kSrcScan3, kExpectations3);
        }


        [Fact]
        public void CompositeRgbBitmapLineBgraScreen()
        {
  ScanlineCompositor compositor = new ScanlineCompositor();
  Assert.True(compositor.Init(FxDibFormat.Bgra, FxDibFormat.Bgra, null, 0, BlendMode.Screen, false));

  byte[] kExpectations1 = new byte[] {
      255, 100, 0, 0,
      255, 100, 0, 255,
      255, 100, 0, 255,
      255, 161, 0, 255,
      255, 114, 0, 161,
      255, 120, 0, 222,
      255, 121, 0, 222,
      255, 138, 0, 244,
  };
  RunTest(compositor, kSrcScan1, kExpectations1);
  byte[] kExpectations2 = new byte[] {
      100, 0, 255, 0,
      100, 0, 255, 255,
      255, 100, 0, 255,
      255, 100, 255, 255,
      196, 62, 158, 161,
      169, 45, 229, 222,
      239, 90, 114, 222,
      227, 81, 209, 244,
  };
  RunTest(compositor, kSrcScan2, kExpectations2);
  byte[] kExpectations3 = new byte[] {
      0, 255, 100, 0,
      0, 255, 100, 255,
      255, 100, 0, 255,
      255, 255, 100, 255,
      158, 196, 61, 161,
      115, 239, 89, 222,
      230, 169, 44, 222,
      209, 227, 81, 244,
  };
  RunTest(compositor, kSrcScan3, kExpectations3);
        }


        [Fact]
        public void CompositeRgbBitmapLineBgraDarken()
        {
  ScanlineCompositor compositor = new ScanlineCompositor();
  Assert.True(compositor.Init(FxDibFormat.Bgra, FxDibFormat.Bgra, null, 0, BlendMode.Darken, false));

  byte[] kExpectations1 = new byte[] {
      255, 100, 0, 0,
      255, 100, 0, 255,
      255, 100, 0, 255,
      255, 100, 0, 255,
      255, 100, 0, 161,
      255, 100, 0, 222,
      255, 100, 0, 222,
      255, 100, 0, 244,
  };
  RunTest(compositor, kSrcScan1, kExpectations1);
  byte[] kExpectations2 = new byte[] {
      100, 0, 255, 0,
      100, 0, 255, 255,
      255, 100, 0, 255,
      100, 0, 0, 255,
      158, 38, 96, 161,
      115, 10, 139, 222,
      185, 55, 24, 222,
      127, 18, 45, 244,
  };
  RunTest(compositor, kSrcScan2, kExpectations2);
  byte[] kExpectations3 = new byte[] {
      0, 255, 100, 0,
      0, 255, 100, 255,
      255, 100, 0, 255,
      0, 100, 0, 255,
      97, 158, 37, 161,
      26, 184, 53, 222,
      141, 114, 9, 222,
      46, 127, 17, 244,
  };
  RunTest(compositor, kSrcScan3, kExpectations3);
        }


        [Fact]
        public void CompositeRgbBitmapLineBgraSoftLight()
        {
  ScanlineCompositor compositor = new ScanlineCompositor();
  Assert.True(compositor.Init(FxDibFormat.Bgra, FxDibFormat.Bgra, null, 0, BlendMode.SoftLight, false));

  byte[] kExpectations1 = new byte[] {
      255, 100, 0, 0,
      255, 100, 0, 255,
      255, 100, 0, 255,
      255, 87, 0, 255,
      255, 96, 0, 161,
      255, 94, 0, 222,
      255, 95, 0, 222,
      255, 90, 0, 244,
  };
  RunTest(compositor, kSrcScan1, kExpectations1);
  byte[] kExpectations2 = new byte[] {
      100, 0, 255, 0,
      100, 0, 255, 255,
      255, 100, 0, 255,
      255, 40, 0, 255,
      196, 47, 96, 161,
      169, 23, 139, 222,
      239, 69, 24, 222,
      227, 43, 45, 244,
  };
  RunTest(compositor, kSrcScan2, kExpectations2);
  byte[] kExpectations3 = new byte[] {
      0, 255, 100, 0,
      0, 255, 100, 255,
      255, 100, 0, 255,
      255, 160, 0, 255,
      158, 172, 37, 161,
      115, 205, 53, 222,
      230, 135, 9, 222,
      209, 165, 17, 244,
  };
  RunTest(compositor, kSrcScan3, kExpectations3);
        }


        [Fact]
        public void CompositeRgbBitmapLineBgraHue()
        {
  ScanlineCompositor compositor = new ScanlineCompositor();
  Assert.True(compositor.Init(FxDibFormat.Bgra, FxDibFormat.Bgra, null, 0, BlendMode.Hue, false));

  byte[] kExpectations1 = new byte[] {
      255, 100, 0, 0,
      255, 100, 0, 255,
      255, 100, 0, 255,
      255, 100, 0, 255,
      255, 100, 0, 161,
      255, 100, 0, 222,
      255, 100, 0, 222,
      255, 100, 0, 244,
  };
  RunTest(compositor, kSrcScan1, kExpectations1);
  byte[] kExpectations2 = new byte[] {
      100, 0, 255, 0,
      100, 0, 255, 255,
      255, 100, 0, 255,
      100, 0, 255, 255,
      158, 38, 158, 161,
      115, 10, 229, 222,
      185, 55, 114, 222,
      127, 18, 209, 244,
  };
  RunTest(compositor, kSrcScan2, kExpectations2);
  byte[] kExpectations3 = new byte[] {
      0, 255, 100, 0,
      0, 255, 100, 255,
      255, 100, 0, 255,
      0, 123, 49, 255,
      97, 163, 49, 161,
      26, 192, 71, 222,
      141, 122, 26, 222,
      46, 141, 49, 244,
  };
  RunTest(compositor, kSrcScan3, kExpectations3);
        }


        [Fact]
        public void CompositeRgbBitmapLineBgraSaturation()
        {
  ScanlineCompositor compositor = new ScanlineCompositor();
  Assert.True(compositor.Init(FxDibFormat.Bgra, FxDibFormat.Bgra, null, 0, BlendMode.Saturation, false));

  byte[] kExpectations1 = new byte[] {
      255, 100, 0, 0,
      255, 100, 0, 255,
      255, 100, 0, 255,
      255, 100, 0, 255,
      255, 100, 0, 161,
      255, 100, 0, 222,
      255, 100, 0, 222,
      255, 100, 0, 244,
  };
  RunTest(compositor, kSrcScan1, kExpectations1);
  byte[] kExpectations2 = new byte[] {
      100, 0, 255, 0,
      100, 0, 255, 255,
      255, 100, 0, 255,
      255, 100, 0, 255,
      196, 62, 96, 161,
      169, 45, 139, 222,
      239, 90, 24, 222,
      227, 81, 45, 244,
  };
  RunTest(compositor, kSrcScan2, kExpectations2);
  byte[] kExpectations3 = new byte[] {
      0, 255, 100, 0,
      0, 255, 100, 255,
      255, 100, 0, 255,
      255, 100, 0, 255,
      158, 158, 37, 161,
      115, 184, 53, 222,
      230, 114, 9, 222,
      209, 127, 17, 244,
  };
  RunTest(compositor, kSrcScan3, kExpectations3);
        }


        [Fact]
        public void CompositeRgbBitmapLineBgraColor()
        {
  ScanlineCompositor compositor = new ScanlineCompositor();
  Assert.True(compositor.Init(FxDibFormat.Bgra, FxDibFormat.Bgra, null, 0, BlendMode.Color, false));

  byte[] kExpectations1 = new byte[] {
      255, 100, 0, 0,
      255, 100, 0, 255,
      255, 100, 0, 255,
      255, 100, 0, 255,
      255, 100, 0, 161,
      255, 100, 0, 222,
      255, 100, 0, 222,
      255, 100, 0, 244,
  };
  RunTest(compositor, kSrcScan1, kExpectations1);
  byte[] kExpectations2 = new byte[] {
      100, 0, 255, 0,
      100, 0, 255, 255,
      255, 100, 0, 255,
      100, 0, 255, 255,
      158, 38, 158, 161,
      115, 10, 229, 222,
      185, 55, 114, 222,
      127, 18, 209, 244,
  };
  RunTest(compositor, kSrcScan2, kExpectations2);
  byte[] kExpectations3 = new byte[] {
      0, 255, 100, 0,
      0, 255, 100, 255,
      255, 100, 0, 255,
      0, 123, 49, 255,
      97, 163, 49, 161,
      26, 192, 71, 222,
      141, 122, 26, 222,
      46, 141, 49, 244,
  };
  RunTest(compositor, kSrcScan3, kExpectations3);
        }


        [Fact]
        public void CompositeRgbBitmapLineBgraLuminosity()
        {
  ScanlineCompositor compositor = new ScanlineCompositor();
  Assert.True(compositor.Init(FxDibFormat.Bgra, FxDibFormat.Bgra, null, 0, BlendMode.Luminosity, false));

  byte[] kExpectations1 = new byte[] {
      255, 100, 0, 0,
      255, 100, 0, 255,
      255, 100, 0, 255,
      255, 100, 0, 255,
      255, 100, 0, 161,
      255, 100, 0, 222,
      255, 100, 0, 222,
      255, 100, 0, 244,
  };
  RunTest(compositor, kSrcScan1, kExpectations1);
  byte[] kExpectations2 = new byte[] {
      100, 0, 255, 0,
      100, 0, 255, 255,
      255, 100, 0, 255,
      255, 100, 0, 255,
      196, 62, 96, 161,
      169, 45, 139, 222,
      239, 90, 24, 222,
      227, 81, 45, 244,
  };
  RunTest(compositor, kSrcScan2, kExpectations2);
  byte[] kExpectations3 = new byte[] {
      0, 255, 100, 0,
      0, 255, 100, 255,
      255, 100, 0, 255,
      255, 185, 142, 255,
      158, 178, 71, 161,
      115, 214, 104, 222,
      230, 144, 59, 222,
      209, 181, 108, 244,
  };
  RunTest(compositor, kSrcScan3, kExpectations3);
        }

        [Fact]
        public void CompositeRgbBitmapLineBgrToBgraNormal()
        {
  byte[] kBgrSrc = new byte[] {
      10, 20, 30,
      40, 50, 60,
      70, 80, 90,
      100, 110, 120,
      130, 140, 150,
  };

  {
    ScanlineCompositor compositor = new ScanlineCompositor();
    Assert.True(compositor.Init(FxDibFormat.Bgra, FxDibFormat.Bgr, null, 0, BlendMode.Normal, false));
    byte[] destScan = new byte[20];
    compositor.CompositeRgbBitmapLine(destScan, 0, kBgrSrc, 0, 5, null, 0);
    byte[] kExpectedBgra = new byte[] {
        10, 20, 30, 255,
        40, 50, 60, 255,
        70, 80, 90, 255,
        100, 110, 120, 255,
        130, 140, 150, 255,
    };
    Assert.Equal(kExpectedBgra, destScan);
  }

  {
    ScanlineCompositor compositor = new ScanlineCompositor();
    Assert.True(compositor.Init(FxDibFormat.Bgra, FxDibFormat.Bgr, null, 0, BlendMode.Normal, true));
    byte[] destScan = new byte[20];
    compositor.CompositeRgbBitmapLine(destScan, 0, kBgrSrc, 0, 5, null, 0);
    byte[] kExpectedRgba = new byte[] {
        30, 20, 10, 255,
        60, 50, 40, 255,
        90, 80, 70, 255,
        120, 110, 100, 255,
        150, 140, 130, 255,
    };
    Assert.Equal(kExpectedRgba, destScan);
  }
        }

    }
}
