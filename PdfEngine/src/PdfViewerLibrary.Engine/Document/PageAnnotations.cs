// Ported from pdf.js src/core/document.js (Page._parsedAnnotations, Page.getOperatorList annotation part)
// (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document.Annotations;
using PdfViewerLibrary.Engine.Evaluator;

namespace PdfViewerLibrary.Engine.Document
{
    public sealed partial class Page
    {
        private List<Annotation> _parsedAnnotations;

        /// <summary>
        /// The annotations of the page in /Annots order, except that widgets follow the other annotations and popups come last as in pdf.js (parsed once). Entries that are not dictionaries or fail to
        /// parse are skipped with a warning. Link annotations are included (see <see cref="GetLinks"/> for their targets).
        /// </summary>
        public IList<Annotation> GetAnnotations()
        {
            if (_parsedAnnotations != null) return _parsedAnnotations;
            var others = new List<Annotation>();
            var widgets = new List<Annotation>();
            var popups = new List<Annotation>();
            int localId = 0;
            foreach (object annotRef in Annotations)
            {
                try
                {
                    Annotation annotation = AnnotationFactory.Create(this, annotRef, localId + 1);
                    if (annotation == null) continue;
                    if (!(annotRef is Ref)) localId++;
                    if (annotation.Subtype == "Widget") widgets.Add(annotation);
                    else if (annotation.Subtype == "Popup") popups.Add(annotation);
                    else others.Add(annotation);
                }
                catch (MissingDataException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    PdfLog.Warn("_parsedAnnotations: \"" + ex.Message + "\".");
                }
            }
            // pdf.js (issue 11362): widgets are drawn after the other annotations, popups last.
            var result = new List<Annotation>(others);
            result.AddRange(widgets);
            result.AddRange(popups);
            _parsedAnnotations = result;
            return result;
        }

        /// <summary>
        /// The page content followed by the appearances of the annotations that are drawn for <paramref name="intent"/>
        /// (pdf.js Page.getOperatorList). With <paramref name="includeAnnotations"/> false it is the page content only.
        /// The text of an annotation is not part of text extraction.
        /// </summary>
        public OperatorList GetOperatorList(RenderingIntent intent, bool includeAnnotations, bool optimize = true)
        {
            BaseStream contentStream = GetContentStream();
            Dict resources = GetMergedResources(contentStream.Dict);
            var evaluator = new PartialEvaluator(EvaluatorContext, PageIndex);
            var opList = new OperatorList(optimize);
            evaluator.GetOperatorList(contentStream, resources, opList);

            if (includeAnnotations)
            {
                foreach (Annotation annotation in GetAnnotations())
                {
                    if (!annotation.MustBeDrawn(intent)) continue;
                    try
                    {
                        opList.AddOpList(annotation.GetOperatorList(evaluator, intent));
                    }
                    catch (MissingDataException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        PdfLog.Warn("getOperatorList - ignoring annotation data: \"" + ex.Message + "\".");
                    }
                }
            }
            opList.Flush();
            return opList;
        }
    }
}
