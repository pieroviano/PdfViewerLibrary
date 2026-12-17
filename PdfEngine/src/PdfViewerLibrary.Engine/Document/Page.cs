// Ported from pdf.js src/core/document.js (Page: mediaBox, cropBox, userUnit, view, rotate, annotations) and
// src/core/annotation.js (AnnotationFactory._create, LinkAnnotation) (commit 79cabe36), Apache-2.0.
// Copyright Mozilla Foundation.
//
// Only link annotations are parsed, and without appearance streams, quad points or any rendering data.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Document
{
    /// <summary>A link annotation: its rectangle and where it leads.</summary>
    public sealed class LinkAnnotation
    {
        /// <summary>The annotation reference, or null when the annotation dictionary is inlined.</summary>
        public Ref Ref { get; internal set; }

        /// <summary>Normalised [x1, y1, x2, y2] from /Rect; [0, 0, 0, 0] when invalid.</summary>
        public double[] Rect { get; internal set; }

        public LinkTarget Target { get; internal set; }
    }

    public sealed partial class Page
    {
        public static readonly double[] LetterSizeMediaBox = { 0, 0, 612, 792 };

        private readonly Catalog _catalog;
        private double[] _mediaBox;
        private double[] _cropBox;
        private double[] _view;
        private int? _rotate;
        private double? _userUnit;

        public Page(Catalog catalog, Dict pageDict, Ref pageRef, int pageIndex)
        {
            if (catalog == null) throw new ArgumentNullException("catalog");
            if (pageDict == null) throw new ArgumentNullException("pageDict");
            _catalog = catalog;
            PageDict = pageDict;
            Ref = pageRef;
            PageIndex = pageIndex;
        }

        public Dict PageDict { get; private set; }

        /// <summary>The page reference, or null when the page dictionary is inlined.</summary>
        public Ref Ref { get; private set; }

        public int PageIndex { get; private set; }

        public IXRef Xref { get { return _catalog.Xref; } }

        /// <summary>The catalog of the document this page belongs to.</summary>
        public Catalog Catalog { get { return _catalog; } }

        // Inheritable lookup: with several values, dictionaries (e.g. /Resources) are merged.
        private object GetInheritableProperty(string key, bool getArray = false)
        {
            var value = DocumentUtils.GetInheritableProperty(PageDict, key, getArray, false) as List<object>;
            if (value == null) return null;
            return value.Count == 1 || !(value[0] is Dict) ? value[0] : Dict.Merge(Xref, value);
        }

        /// <summary>The /Contents entry (a stream, an array of streams or null).</summary>
        public object Content
        {
            get { return PageDict.GetArray("Contents"); }
        }

        /// <summary>The (inherited) /Resources dictionary; empty when absent.</summary>
        public Dict Resources
        {
            get { return GetInheritableProperty("Resources") as Dict ?? Dict.Empty; }
        }

        private double[] GetBoundingBox(string name)
        {
            double[] box = DocumentUtils.LookupNormalRect(GetInheritableProperty(name, true), null);
            if (box != null)
            {
                if (box[2] - box[0] > 0 && box[3] - box[1] > 0) return box;
                PdfLog.Warn("Empty, or invalid, /" + name + " entry.");
            }
            return null;
        }

        /// <summary>The normalised /MediaBox; an invalid or missing box falls back to letter size.</summary>
        public double[] MediaBox
        {
            get
            {
                if (_mediaBox == null) _mediaBox = GetBoundingBox("MediaBox") ?? LetterSizeMediaBox;
                return _mediaBox;
            }
        }

        /// <summary>The normalised /CropBox; an invalid or missing box falls back to the media box.</summary>
        public double[] CropBox
        {
            get
            {
                if (_cropBox == null) _cropBox = GetBoundingBox("CropBox") ?? MediaBox;
                return _cropBox;
            }
        }

        /// <summary>/UserUnit when a positive number, otherwise 1.</summary>
        public double UserUnit
        {
            get
            {
                if (!_userUnit.HasValue)
                {
                    object obj = PageDict.Get("UserUnit");
                    _userUnit = PdfNumber.IsNumber(obj) && PdfNumber.ToDouble(obj) > 0 ? PdfNumber.ToDouble(obj) : 1.0;
                }
                return _userUnit.Value;
            }
        }

        /// <summary>The visible area: the crop box clipped to the media box.</summary>
        public double[] View
        {
            get
            {
                if (_view != null) return _view;
                double[] cropBox = CropBox, mediaBox = MediaBox;
                if (!ReferenceEquals(cropBox, mediaBox) && !DocumentUtils.IsArrayEqual(cropBox, mediaBox))
                {
                    double[] box = DocumentUtils.Intersect(cropBox, mediaBox);
                    if (box != null && box[2] - box[0] > 0 && box[3] - box[1] > 0)
                    {
                        _view = box;
                        return _view;
                    }
                    PdfLog.Warn("Empty /CropBox and /MediaBox intersection.");
                }
                _view = mediaBox;
                return _view;
            }
        }

        /// <summary>/Rotate normalised to 0, 90, 180 or 270; anything that is not a multiple of 90 gives 0.</summary>
        public int Rotate
        {
            get
            {
                if (_rotate.HasValue) return _rotate.Value;
                object obj = GetInheritableProperty("Rotate");
                double rotate = PdfNumber.IsNumber(obj) ? PdfNumber.ToDouble(obj) : 0;

                if (rotate % 90 != 0 || double.IsNaN(rotate))
                {
                    rotate = 0;
                }
                else if (rotate >= 360)
                {
                    rotate %= 360;
                }
                else if (rotate < 0)
                {
                    // The spec doesn't cover negatives; assume counterclockwise rotation.
                    rotate = ((rotate % 360) + 360) % 360;
                }
                _rotate = (int)rotate;
                return _rotate.Value;
            }
        }

        /// <summary>The raw (inherited) /Annots entries.</summary>
        public List<object> Annotations
        {
            get { return GetInheritableProperty("Annots") as List<object> ?? new List<object>(); }
        }

        /// <summary>
        /// The page's link annotations in /Annots order. Entries that are not dictionaries, are not links or
        /// fail to parse are skipped.
        /// </summary>
        public List<LinkAnnotation> GetLinks()
        {
            var links = new List<LinkAnnotation>();
            foreach (object annotRef in Annotations)
            {
                try
                {
                    var dict = Xref.FetchIfRef(annotRef) as Dict;
                    if (dict == null) continue;
                    var subtype = dict.Get("Subtype") as Name;
                    if (subtype == null || subtype.Value != "Link") continue;

                    var link = new LinkAnnotation
                    {
                        Ref = annotRef as Ref,
                        Rect = DocumentUtils.LookupNormalRect(dict.GetArray("Rect"), new double[] { 0, 0, 0, 0 }),
                        Target = new LinkTarget()
                    };
                    Catalog.ParseDestDictionary(dict, link.Target, _catalog.BaseUrl);
                    links.Add(link);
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
            return links;
        }
    }
}
