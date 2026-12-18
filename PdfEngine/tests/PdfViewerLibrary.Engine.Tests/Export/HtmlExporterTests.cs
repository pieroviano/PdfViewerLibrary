using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Export;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Export
{
    /// <summary>The HTML export: the file layout of the replaced engine (see Export/EXPORTS.md).</summary>
    public class HtmlExporterTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "HtmlExporterTests_" + Guid.NewGuid().ToString("N"));

        public HtmlExporterTests()
        {
            Directory.CreateDirectory(_dir);
        }

        public void Dispose()
        {
            Directory.Delete(_dir, true);
        }

        private List<string> Export(string pdf, int first, int last, HtmlExportOptions options)
        {
            return HtmlExporter.Export(PdfFile.Open(Corpus.ReadPdf(pdf)), Path.Combine(_dir, "out.html"), first, last, options);
        }

        private string Read(string name)
        {
            return File.ReadAllText(Path.Combine(_dir, name), Encoding.UTF8);
        }

        [Fact]
        public void ComplexMode_WritesTheFrameset_TheIndexThePagesAndTheBackgrounds()
        {
            Export("alphatrans.pdf", 1, 1, new HtmlExportOptions());

            string main = Read("out.html");
            Assert.Contains("HTML 4.01 Frameset", main);
            Assert.Contains("<title>Alpha Transparency Test</title>", main);
            Assert.Contains("<frameset cols=\"100,*\">", main);
            Assert.Contains("<FRAME name=\"links\" src=\"out_ind.html\">", main);
            Assert.Contains("<frame name=\"contents\" src=\"out-1.html\">", main);
            Assert.Contains("<meta name=\"author\" content=\"Brendan Dahl\">", main);
            Assert.Contains("<meta name=\"date\" content=\"2011-10-28T13:47:14+00:00\">", main);
            Assert.Contains("<a href=\"out-1.html\" target=\"contents\" >Page 1</a><br>", Read("out_ind.html"));

            string page = Read("out-1.html");
            Assert.Contains("<title>Page 1</title>", page);
            Assert.Contains("<div style=\"position:relative;width:892;height:1262;\">", page);
            Assert.Contains("<img width=\"892\" height=\"1262\" src=\"out001.png\" alt=\"background image\">", page);
            Assert.Contains("<div style=\"position:absolute;top:47;left:47\"><nobr><span class=\"ft0\">Red: stroke=1, fill=1.</span></nobr></div>", page);
            Assert.Contains(".ft0{vertical-align:top;font-size:18px;font-family:Helvetica;color:#000000;letter-spacing:", page);

#if ENGINE_NO_GDI
            using (var image = new RefImage(Path.Combine(_dir, "out001.png")))
            {
                Assert.InRange(image.Width, 892, 893);
                Assert.InRange(image.Height, 1262, 1263);
            }
#else
            using (var image = System.Drawing.Image.FromFile(Path.Combine(_dir, "out001.png")))
            {
                Assert.Equal(System.Drawing.Imaging.ImageFormat.Png.Guid, image.RawFormat.Guid);
                Assert.InRange(image.Width, 892, 893);
                Assert.InRange(image.Height, 1262, 1263);
            }
#endif
        }

        [Fact]
        public void ComplexMode_TheBackgroundHasNoText()
        {
            Export("alphatrans.pdf", 1, 1, new HtmlExportOptions { Zoom = 1 });
            using (var image = new RefImage(Path.Combine(_dir, "out001.png")))
            {
                // The first line of text is at about y 31..42 pt, x 31..140 pt: nothing but the page paper (white) is there.
                for (int y = 31; y < 42; y++)
                {
                    for (int x = 32; x < 140; x++)
                    {
                        Assert.Equal(255, image.GetPixel(x, y).R);
                    }
                }
            }
        }

        [Fact]
        public void IgnoreImages_OmitsTheImageTagButStillWritesTheBackground()
        {
            Export("alphatrans.pdf", 1, 1, new HtmlExportOptions { IgnoreImages = true });
            Assert.DoesNotContain("<img", Read("out-1.html"));
            Assert.True(File.Exists(Path.Combine(_dir, "out001.png")));
        }

        [Fact]
        public void Zoom_ScalesThePageAndTheFonts()
        {
            Export("alphatrans.pdf", 1, 1, new HtmlExportOptions { Zoom = 1 });
            string page = Read("out-1.html");
            Assert.Contains("width:595;height:841;", page);
            Assert.Contains("font-size:12px", page);
        }

        [Fact]
        public void PageRange_IsClampedAndEveryPageHasItsFile()
        {
            Export("tracemonkey.pdf", 0, 3, new HtmlExportOptions { IgnoreImages = true });
            Assert.True(File.Exists(Path.Combine(_dir, "out-1.html")));
            Assert.True(File.Exists(Path.Combine(_dir, "out-3.html")));
            Assert.False(File.Exists(Path.Combine(_dir, "out-4.html")));
            Assert.True(File.Exists(Path.Combine(_dir, "out003.png")));
            string index = Read("out_ind.html");
            Assert.Contains("Page 3</a>", index);
            Assert.DoesNotContain("Page 4", index);
        }

        [Fact]
        public void EmptyRange_WritesTheFramesetAndAnEmptyIndex()
        {
            Export("tracemonkey.pdf", 3, 2, new HtmlExportOptions());
            Assert.Contains("src=\"out-3.html\"", Read("out.html"));
            Assert.DoesNotContain("<a href", Read("out_ind.html"));
            Assert.False(File.Exists(Path.Combine(_dir, "out-3.html")));
        }

        [Fact]
        public void SimpleMode_WritesTheFlowingTextOfAllPagesAndTheExtractedImages()
        {
            Export("alphatrans.pdf", 1, 1, new HtmlExportOptions { ComplexMode = false, ImageExtension = "jpg" });

            Assert.Contains("<frame name=\"contents\" src=\"outs.html\">", Read("out.html"));
            Assert.Contains("<a href=\"outs.html#1\" target=\"contents\" >Page 1</a><br>", Read("out_ind.html"));
            string body = Read("outs.html");
            Assert.Contains("<a name=1></a><img src=\"out-1_1.jpg\"><br>", body);
            Assert.Contains("Red: stroke=1, fill=1.", body);
            Assert.Contains("<hr>", body);
#if ENGINE_NO_GDI
            byte[] jpeg = File.ReadAllBytes(Path.Combine(_dir, "out-1_1.jpg"));
            Assert.Equal(new byte[] { 0xFF, 0xD8 }, new[] { jpeg[0], jpeg[1] });
            Assert.Equal(170, RefImage.FromJpeg(jpeg).Width);
#else
            using (var image = System.Drawing.Image.FromFile(Path.Combine(_dir, "out-1_1.jpg")))
            {
                Assert.Equal(System.Drawing.Imaging.ImageFormat.Jpeg.Guid, image.RawFormat.Guid);
                Assert.Equal(170, image.Width);
            }
#endif
        }

        [Fact]
        public void SimpleMode_WithIgnoreImages_DoesNotExtractImages()
        {
            Export("alphatrans.pdf", 1, 1, new HtmlExportOptions { ComplexMode = false, IgnoreImages = true });
            Assert.False(File.Exists(Path.Combine(_dir, "out-1_1.jpg")));
            Assert.DoesNotContain("<img", Read("outs.html"));
        }

        [Fact]
        public void NoFrames_WritesASingleFileWithoutAnIndex()
        {
            Export("alphatrans.pdf", 1, 1, new HtmlExportOptions { NoFrames = true });
            string all = Read("out.html");
            Assert.DoesNotContain("<frameset", all);
            Assert.Contains("<!-- Page 1 -->", all);
            Assert.Contains("<a name=\"1\"></a>", all);
            Assert.Contains("Red: stroke=1, fill=1.", all);
            Assert.False(File.Exists(Path.Combine(_dir, "out_ind.html")));
        }

        [Fact]
        public void NoFrames_ComplexMode_DefinesEachFontClassOnceOverAllPages()
        {
            Export("tracemonkey.pdf", 1, 2, new HtmlExportOptions { NoFrames = true, IgnoreImages = true });
            string all = Read("out.html");
            MatchCollection definitions = Regex.Matches(all, @"^\t\.ft(\d+)\{", RegexOptions.Multiline);
            Assert.True(definitions.Count > 1);
            HashSet<string> ids = new HashSet<string>();
            foreach (Match m in definitions) Assert.True(ids.Add(m.Groups[1].Value), ".ft" + m.Groups[1].Value + " is defined twice");
            // Every class that is used is defined.
            foreach (Match m in Regex.Matches(all, "<span class=\"ft(\\d+)\"")) Assert.Contains(m.Groups[1].Value, ids);
            Assert.Contains("<!-- Page 2 -->", all);
        }

        [Fact]
        public void Outline_AddsItsPageAndALinkInTheIndex()
        {
            HtmlExportOptions options = new HtmlExportOptions { ComplexMode = false, IgnoreImages = true };
            options.Outline = new List<HtmlOutlineEntry> { new HtmlOutlineEntry { Title = "Intro <1>", Page = 1 } };
            Export("alphatrans.pdf", 1, 1, options);
            Assert.StartsWith("<!DOCTYPE", Read("out_ind.html"));
            Assert.Contains("<a href=\"outs.html#outline\" target=\"contents\">Outline</a><br>", Read("out_ind.html"));
            string body = Read("outs.html");
            Assert.Contains("<A name=\"outline\"></a><h1>Document Outline</h1>", body);
            Assert.Contains("<li><a href=\"outs.html#1\">Intro &lt;1&gt;</a>", body);
        }

        [Fact]
        public void Text_IsEscapedAndUnencodableCharactersBecomeEntities()
        {
            Export("tracemonkey.pdf", 1, 1, new HtmlExportOptions { EncodeName = "us-ascii", IgnoreImages = true });
            string page = Read("out-1.html");
            Assert.DoesNotContain("<span class=\"ft0\"><", page);
            foreach (byte b in File.ReadAllBytes(Path.Combine(_dir, "out-1.html"))) Assert.True(b < 128);
        }

        [Fact]
        public void UnknownEncoding_Throws()
        {
            Assert.Throws<ArgumentException>(() => Export("alphatrans.pdf", 1, 1, new HtmlExportOptions { EncodeName = "no-such" }));
        }
    }
}
