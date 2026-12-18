using System;
using System.Collections.Generic;
using System.Drawing;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Enums;

namespace PdfViewerLibrary.Wrapping.Managed
{
    /// <summary>
    /// A loaded document of the managed engine, shared by the pages, outline items and links of one
    /// <see cref="PdfWrapper" />. Resolves destinations and converts engine values to the library conventions.
    /// </summary>
    internal sealed class ManagedDocument
    {
        public ManagedDocument(PdfFile file)
        {
            File = file;
            Catalog = file.Catalog;
            PageCount = Catalog.NumPages;
            Pages = new ManagedPages(this);
        }

        /// <summary>Rendering and text of the pages.</summary>
        public ManagedPages Pages { get; }

        public PdfFile File { get; }

        public Catalog Catalog { get; }

        public int PageCount { get; }

        /// <summary>Resolves a named destination; an unknown name gives a destination without a page.</summary>
        public LinkDest FindDestination(string name)
        {
            if (name == null)
            {
                return new LinkDest();
            }

            try
            {
                return ResolveExplicit(Catalog.GetDestination(name) as List<object>);
            }
            catch (Exception ex) when (IsRecoverable(ex))
            {
                return new LinkDest();
            }
        }

        /// <summary>Converts an explicit destination array ([page /Kind args...]) to a <see cref="LinkDest" />.</summary>
        public LinkDest ResolveExplicit(List<object> dest)
        {
            if (dest == null || dest.Count == 0)
            {
                return new LinkDest();
            }

            var page = ResolvePage(dest[0]);
            var kind = dest.Count > 1 ? dest[1] as Name : null;
            bool left = false, top = false, zoom = false;
            double l = 0, t = 0, r = 0, b = 0, z = 0;
            switch (kind?.Value)
            {
                case "XYZ":
                    left = Number(dest, 2, out l);
                    top = Number(dest, 3, out t);
                    zoom = Number(dest, 4, out z);
                    break;
                case "FitH":
                case "FitBH":
                    // The native engine flags all three values as changed for the fit variants with a value.
                    left = top = zoom = true;
                    Number(dest, 2, out t);
                    break;
                case "FitV":
                case "FitBV":
                    left = top = zoom = true;
                    Number(dest, 2, out l);
                    break;
                case "FitR":
                    left = top = zoom = true;
                    Number(dest, 2, out l);
                    Number(dest, 3, out b);
                    Number(dest, 4, out r);
                    Number(dest, 5, out t);
                    break;
            }

            return new LinkDest(page, left, top, zoom, l, t, r, b, z);
        }

        private int ResolvePage(object pageObject)
        {
            var reference = pageObject as Ref;
            if (reference != null)
            {
                try
                {
                    return Catalog.GetPageIndex(reference) + 1;
                }
                catch (Exception ex) when (IsRecoverable(ex))
                {
                    return 0;
                }
            }

            // A plain integer is a zero-based page index.
            return PdfNumber.IsInteger(pageObject) ? PdfNumber.ToInt(pageObject) + 1 : 0;
        }

        private static bool Number(List<object> list, int index, out double value)
        {
            value = 0;
            if (index >= list.Count || !PdfNumber.IsNumber(list[index]))
            {
                return false;
            }

            value = PdfNumber.ToDouble(list[index]);
            return true;
        }

        /// <summary>Builds the link target of an outline item or link annotation.</summary>
        public ManagedLinkTarget CreateTarget(LinkTarget target)
        {
            // The raw string of the file, as the native engine returns it, not the normalized URL.
            var url = target.UnsafeUrl ?? target.Url;
            if (url != null && target.ActionType == "GoToR")
            {
                return new ManagedLinkTarget(this, LinkActionKind.ActionGoToR, url, null, null);
            }

            if (url != null && target.ActionType == "Launch")
            {
                return new ManagedLinkTarget(this, LinkActionKind.ActionLaunch, url, null, null);
            }

            if (url != null && (target.ActionType == null || target.ActionType == "URI"))
            {
                return new ManagedLinkTarget(this, LinkActionKind.ActionUri, url, null, null);
            }

            if (target.Dest is string name)
            {
                return new ManagedLinkTarget(this, LinkActionKind.ActionGoTo, null, name, null);
            }

            if (target.Dest is List<object> explicitDest)
            {
                return new ManagedLinkTarget(this, LinkActionKind.ActionGoTo, null, null, explicitDest);
            }

            if (target.Action != null)
            {
                return new ManagedLinkTarget(this, LinkActionKind.ActionNamed, null, null, null);
            }

            return new ManagedLinkTarget(this, LinkActionKind.ActionUnknown, null, null, null);
        }

        public List<IPageLink> GetLinks(int pageNumber)
        {
            var links = new List<IPageLink>();
            if (pageNumber < 1 || pageNumber > PageCount)
            {
                return links;
            }

            List<LinkAnnotation> pageLinks;
            try
            {
                pageLinks = Catalog.GetPage(pageNumber - 1).GetLinks();
            }
            catch (Exception ex) when (IsRecoverable(ex))
            {
                return links;
            }

            foreach (var link in pageLinks)
            {
                var rect = link.Rect;
                var bounds = new Rectangle((int) rect[0], (int) rect[1], (int) (rect[2] - rect[0]),
                    (int) (rect[3] - rect[1]));
                links.Add(new PageLink(bounds, new PageLinkAction(CreateTarget(link.Target))));
            }

            return links;
        }

        public List<IOutlineItem> GetOutline()
        {
            var items = new List<IOutlineItem>();
            var outline = Catalog.DocumentOutline;
            if (outline != null)
            {
                foreach (var item in outline)
                {
                    items.Add(new OutlineItem(this, item));
                }
            }

            return items;
        }

        /// <summary>Exceptions of malformed documents that must not escape from navigation properties.</summary>
        internal static bool IsRecoverable(Exception ex)
        {
            return !(ex is OutOfMemoryException) && !(ex is StackOverflowException);
        }
    }
}
