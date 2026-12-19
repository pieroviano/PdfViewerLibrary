// Ported from pdf.js src/core/document.js (Page.getContentStream, #getMergedResources, getOperatorList without the
// annotations, extractTextContent) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0.
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Annotation appearance operator lists are in Document/PageAnnotations.cs. Left out: form fields, XFA, the worker handler/task/sink, the structure
// tree. The page geometry (MediaBox, CropBox, View, Rotate, UserUnit) is in Page.cs.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Evaluator;

namespace PdfViewerLibrary.Engine.Document
{
    public sealed partial class Page
    {
        /// <summary>The shared evaluator state (fonts, caches and the decoded objects) of the document of this page.</summary>
        public EvaluatorContext EvaluatorContext
        {
            get { return EvaluatorContext.For(_catalog); }
        }

        /// <summary>
        /// The decoded images, shading patterns and fonts the operator lists of this document refer to by id (pdf.js sends
        /// them to the main thread while evaluating).
        /// </summary>
        public EvaluatorObjects Objects
        {
            get { return EvaluatorContext.Objects; }
        }

        /// <summary>
        /// Releases the decoded images and shading patterns of this page (pdf.js PDFPageProxy.cleanup): call it when the
        /// operator list of the page has been consumed. They are decoded again if the operator list is rebuilt.
        /// </summary>
        public void CleanupObjects()
        {
            EvaluatorContext.Objects.CleanupPage(PageIndex);
        }

        /// <summary>
        /// The page content as one stream: the /Contents stream, the concatenation of the /Contents streams (separated by
        /// a line feed), or an empty stream.
        /// </summary>
        public BaseStream GetContentStream()
        {
            object content = Content;
            var stream = content as BaseStream;
            if (stream != null && !stream.IsImageStream)
            {
                return stream;
            }
            var list = content as List<object>;
            if (list != null)
            {
                bool ignoreErrors = EvaluatorContext.Options.IgnoreErrors;
                var streams = new List<BaseStream>();
                foreach (object item in list)
                {
                    var itemStream = item as BaseStream;
                    if (itemStream != null)
                    {
                        streams.Add(itemStream);
                    }
                }
                return new StreamsSequenceStream(streams, (reason, objId) =>
                {
                    if (ignoreErrors)
                    {
                        PdfLog.Warn("getContentStream - ignoring sub-stream (" + objId + "): \"" + reason.Message + "\".");
                        return;
                    }
                    throw new PdfException(reason.Message, reason);
                });
            }
            // Replace non-existent page content with empty content.
            return new NullStream();
        }

        /// <summary>
        /// In rare cases /Resources are also found in the /Contents stream-dict, in addition to in the /Page dict, hence
        /// those are preferred when available (see issue18894.pdf).
        /// </summary>
        public Dict GetMergedResources(Dict streamDict)
        {
            Dict localResources = streamDict != null ? streamDict.Get("Resources") as Dict : null;
            if (localResources == null || localResources.Size == 0)
            {
                return Resources;
            }
            return Dict.Merge(Xref, new object[] { localResources, Resources }, true);
        }

        /// <summary>Whether the page (or the XObjects it uses) set a blend mode other than Normal.</summary>
        public bool HasBlendModes
        {
            get
            {
                BaseStream content = GetContentStream();
                return new PartialEvaluator(EvaluatorContext, PageIndex).HasBlendModes(GetMergedResources(content.Dict));
            }
        }

        /// <summary>
        /// Evaluates the page content into an operator list (pdf.js Page.getOperatorList, without annotations; see the overload with an intent). Images,
        /// shading patterns and fonts the list refers to are available from <see cref="Objects"/>. The CTM starts as the
        /// identity: the consumer applies the page view transform.
        /// </summary>
        /// <param name="optimize">Fold operator sequences (the QueueOptimizer pdf.js uses when streaming to a renderer).</param>
        public OperatorList GetOperatorList(bool optimize = true)
        {
            BaseStream contentStream = GetContentStream();
            Dict resources = GetMergedResources(contentStream.Dict);
            var evaluator = new PartialEvaluator(EvaluatorContext, PageIndex);
            var opList = new OperatorList(optimize);
            evaluator.GetOperatorList(contentStream, resources, opList);
            opList.Flush();
            return opList;
        }

        /// <summary>
        /// The text of the page as positioned text items (pdf.js Page.extractTextContent / getTextContent). Glyphs outside
        /// <see cref="View"/> are left out.
        /// </summary>
        public TextContent GetTextContent(TextContentOptions options = null)
        {
            BaseStream contentStream = GetContentStream();
            Dict resources = GetMergedResources(contentStream.Dict);
            options = options ?? new TextContentOptions();
            if (options.PageObjId == null)
            {
                options = new TextContentOptions
                {
                    IncludeMarkedContent = options.IncludeMarkedContent,
                    DisableNormalization = options.DisableNormalization,
                    KeepWhiteSpace = options.KeepWhiteSpace,
                    GlyphUnicode = options.GlyphUnicode,
                    GlyphItems = options.GlyphItems,
                    PageObjId = "p" + (Ref != null ? Ref.ToString() : PageIndex.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                };
            }
            string lang = _catalog.CatalogDict.Get("Lang") as string;
            if (lang != null)
            {
                lang = PdfStringUtils.StringToPdfString(lang);
            }
            var evaluator = new PartialEvaluator(EvaluatorContext, PageIndex);
            return evaluator.GetTextContent(contentStream, resources, options, View, lang);
        }
    }
}
