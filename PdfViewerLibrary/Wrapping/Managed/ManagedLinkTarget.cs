using System.Collections.Generic;
using PdfViewerLibrary.Enums;

namespace PdfViewerLibrary.Wrapping.Managed
{
    /// <summary>
    /// What a link or outline item does. It is the <c>Item</c> of <see cref="PageLinkAction" />, from which the
    /// URI and GoTo adapters are rebuilt, like the native item of the native adapters.
    /// </summary>
    internal sealed class ManagedLinkTarget
    {
        private readonly ManagedDocument _document;
        private readonly List<object> _explicitDestination;
        private LinkDest _destination;

        public ManagedLinkTarget(ManagedDocument document, LinkActionKind kind, string url, string destinationName,
            List<object> explicitDestination)
        {
            _document = document;
            Kind = kind;
            Url = url;
            DestinationName = destinationName;
            _explicitDestination = explicitDestination;
        }

        public LinkActionKind Kind { get; }

        public string Url { get; }

        public string DestinationName { get; }

        /// <summary>The target page and view; without a page (Page 0) when the action is not a GoTo.</summary>
        public LinkDest Destination
        {
            get
            {
                if (_destination == null)
                {
                    if (_explicitDestination != null)
                    {
                        _destination = _document.ResolveExplicit(_explicitDestination);
                    }
                    else
                    {
                        _destination = _document.FindDestination(DestinationName);
                    }
                }

                return _destination;
            }
        }
    }
}
