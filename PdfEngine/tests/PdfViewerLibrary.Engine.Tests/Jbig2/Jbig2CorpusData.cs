// Expected results of decoding the JBIG2 images of the pdf.js corpus with the pdf.js 3.11.174 decoder.
// The bitmap-*.pdf files of the corpus are variants of one 399x400 picture; `ReferenceChecksum` is the checksum of its
// decoded (inverted, packed) form.
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Tests.Jbig2
{
    internal static class Jbig2CorpusData
    {
        public const uint ReferenceChecksum = 0xcda5aa18;

        /// <summary>Files that decode to the reference picture.</summary>
        public static readonly string[] ReferencePictures =
        {
            "bitmap-customat-tpgdon.pdf",
            "bitmap-customat.pdf",
            "bitmap-halftone-10bpp.pdf",
            "bitmap-halftone-grid.pdf",
            "bitmap-halftone-template1.pdf",
            "bitmap-halftone-template2.pdf",
            "bitmap-halftone-template3.pdf",
            "bitmap-halftone.pdf",
            "bitmap-p32-eof.pdf",
            "bitmap-randomaccess.pdf",
            "bitmap-stripe-initially-unknown-height.pdf",
            "bitmap-stripe-last-implicit.pdf",
            "bitmap-stripe-single-no-end-of-stripe.pdf",
            "bitmap-stripe-single.pdf",
            "bitmap-stripe.pdf",
            "bitmap-symbol-big-segmentid.pdf",
            "bitmap-symbol-empty.pdf",
            "bitmap-symbol-negative-sbdsoffset.pdf",
            "bitmap-symbol-symbolrefine-textrefine.pdf",
            "bitmap-symbol-symbolrefineone-customat.pdf",
            "bitmap-symbol-symbolrefineone-template1.pdf",
            "bitmap-symbol-symbolrefineone.pdf",
            "bitmap-symbol-symbolrefineseveral.pdf",
            "bitmap-symbol-symhuffuncompressed-texthuff.pdf",
            "bitmap-symbol-textbottomleft.pdf",
            "bitmap-symbol-textrefine-customat.pdf",
            "bitmap-symbol-textrefine-negative-delta-width.pdf",
            "bitmap-symbol-textrefine.pdf",
            "bitmap-symbol-texttranspose.pdf",
            "bitmap-symbol.pdf",
            "bitmap-template1-customat-tpgdon.pdf",
            "bitmap-template1-customat.pdf",
            "bitmap-template1-tpgdon.pdf",
            "bitmap-template1.pdf",
            "bitmap-template2-customat-tpgdon.pdf",
            "bitmap-template2-customat.pdf",
            "bitmap-template2-tpgdon.pdf",
            "bitmap-template2.pdf",
            "bitmap-template3-customat-tpgdon.pdf",
            "bitmap-template3-customat.pdf",
            "bitmap-template3-tpgdon.pdf",
            "bitmap-template3.pdf",
            "bitmap-tpgdon.pdf",
            "bitmap-trailing-7fff-stripped-harder.pdf",
            "bitmap-trailing-7fff-stripped.pdf",
            "issue20439.pdf",
        };

        /// <summary>MMR-coded files (decoded through the CCITT decoder) that pdf.js decodes to the reference picture.</summary>
        public static readonly string[] MmrPictures =
        {
            "bitmap-halftone-10bpp-mmr.pdf",
            "bitmap-mmr.pdf",
            "bitmap-symbol-symhuff-texthuff.pdf",
            "bitmap-symbol-symhuff-texthuffB10B13.pdf",
            "bitmap-symbol-symhuffB5B3-texthuffB7B9B12.pdf",
            "bitmap-symbol-symhuffcustom-texthuffcustom.pdf",
        };

        /// <summary>Huffman-coded refinement: pdf.js 3.11.174 throws Jbig2Error "... with Huffman is not supported".</summary>
        public static readonly string[] HuffmanRefinementUnsupported =
        {
            "bitmap-symbol-symhuffrefine-textrefine.pdf",
            "bitmap-symbol-symhuffrefineone.pdf",
            "bitmap-symbol-symhuffrefineseveral.pdf",
            "bitmap-symbol-texthuffrefine.pdf",
            "bitmap-symbol-texthuffrefineB15.pdf",
            "bitmap-symbol-texthuffrefinecustom.pdf",
            "bitmap-symbol-texthuffrefinecustomdims.pdf",
            "bitmap-symbol-texthuffrefinecustompos.pdf",
            "bitmap-symbol-texthuffrefinecustomposdims.pdf",
            "bitmap-symbol-texthuffrefinecustomsize.pdf",
        };

        public static IEnumerable<object[]> HuffmanRefinement()
        {
            foreach (string name in HuffmanRefinementUnsupported) yield return new object[] { name };
        }

        /// <summary>Files using features that neither pdf.js 3.11.174 nor this decoder implement (refinement regions, intermediate regions).</summary>
        public static readonly string[] UnsupportedByPdfJs =
        {
            "bitmap-composite-and-xnor-refine.pdf",
            "bitmap-composite-or-xor-replace-refine.pdf",
            "bitmap-halftone-refine.pdf",
            "bitmap-refine-customat-tpgron.pdf",
            "bitmap-refine-customat.pdf",
            "bitmap-refine-lossless.pdf",
            "bitmap-refine-page-subrect.pdf",
            "bitmap-refine-page.pdf",
            "bitmap-refine-refine.pdf",
            "bitmap-refine-template1-tpgron.pdf",
            "bitmap-refine-template1.pdf",
            "bitmap-refine-tpgron.pdf",
            "bitmap-refine.pdf",
            "bitmap-symbol-refine.pdf",
            "bitmap-trailing-7fff-stripped-harder-refine.pdf",
        };

        /// <summary>
        /// Files that pdf.js 3.11.174 rejects (composition operators AND, XNOR and REPLACE; halftone combination operator
        /// and HSKIP; text region operators) and the decoder handles like PDFium. Each decodes to the same picture as
        /// bitmap-halftone.pdf (compared pixel by pixel: the padding bits of a row differ with the default pixel value).
        /// </summary>
        public static readonly string[] PdfiumExtensions =
        {
            "bitmap-composite-and-xnor-halftone.pdf",
            "bitmap-composite-and-xnor-text.pdf",
            "bitmap-composite-and-xnor.pdf",
            "bitmap-composite-or-xor-replace-halftone.pdf",
            "bitmap-composite-or-xor-replace-text.pdf",
            "bitmap-composite-or-xor-replace.pdf",
            "bitmap-halftone-composite.pdf",
            "bitmap-halftone-skip-dummy.pdf",
            "bitmap-halftone-skip-grid-template1.pdf",
            "bitmap-halftone-skip-grid-template2.pdf",
            "bitmap-halftone-skip-grid-template3.pdf",
            "bitmap-halftone-skip-grid.pdf",
            "bitmap-symbol-textcomposite.pdf",
        };

        public static IEnumerable<object[]> Extensions()
        {
            foreach (string name in PdfiumExtensions) yield return new object[] { name };
        }

        public static IEnumerable<object[]> Reference()
        {
            foreach (string name in ReferencePictures) yield return new object[] { name };
        }

        public static IEnumerable<object[]> Mmr()
        {
            foreach (string name in MmrPictures) yield return new object[] { name };
        }

        public static IEnumerable<object[]> Unsupported()
        {
            foreach (string name in UnsupportedByPdfJs) yield return new object[] { name };
        }
    }
}
