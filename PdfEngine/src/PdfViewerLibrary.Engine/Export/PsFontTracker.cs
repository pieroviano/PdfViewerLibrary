// Port of: core/fxge/win32/cfx_psfonttracker.h, cfx_psfonttracker.cpp
// Project: PdfViewerLibrary.Engine (C# port of PDFium's rendering layer).
// Source: PDFium (https://pdfium.googlesource.com/pdfium), commit f9f6f9502c49545b9dc5b08d4a7f2a954d2f9ad2
// Copyright The PDFium Authors, BSD-3-Clause.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using PdfViewerLibrary.Engine.Rendering;

namespace PdfViewerLibrary.Engine.Export
{
    /// <summary>
    /// A font as the PostScript renderer needs it (the members of <c>CFX_Font</c> and <c>CFX_GlyphCache</c> it calls):
    /// glyph outlines for Type 3 output and, for a TrueType font that may be embedded, the font program for Type 42 output.
    /// </summary>
    public interface IPsFont
    {
        /// <summary>Identity of the font object across the document (<c>GetObjectTag</c>); 0 when it has none.</summary>
        ulong ObjectTag { get; }

        /// <summary>The PostScript name of the font (<c>GetPsName</c>), used for Type 42 fonts.</summary>
        string PsName { get; }

        /// <summary>Whether the font is a CID TrueType font whose program may be embedded as Type 42.</summary>
        bool CanEmbedAsType42 { get; }

        /// <summary>The font program (sfnt) for Type 42 output.</summary>
        byte[] FontData { get; }

        /// <summary>The number of glyphs of the font program.</summary>
        int GlyphCount { get; }

        /// <summary>The font bounding box (left, top, right, bottom as in <see cref="FxRect"/>).</summary>
        FxRect RawBBox { get; }

        /// <summary>The outline of a glyph in units of the font size (1 = one em), y up; null when it has none.</summary>
        CfxPath LoadGlyphPath(int glyphIndex, int fontCharWidth);
    }

    /// <summary>Remembers which fonts a PostScript job has already written (<c>CFX_PSFontTracker</c>).</summary>
    public sealed class PsFontTracker
    {
        private readonly HashSet<ulong> _seenFontTags = new HashSet<ulong>();
        private readonly Dictionary<object, bool> _seenFontObjects = new Dictionary<object, bool>(new ReferenceComparer());

        public void AddFontObject(IPsFont font)
        {
            if (font == null) throw new ArgumentNullException("font");
            ulong tag = font.ObjectTag;
            if (tag != 0)
            {
                _seenFontTags.Add(tag);
            }
            else
            {
                _seenFontObjects[font] = true;
            }
        }

        public bool SeenFontObject(IPsFont font)
        {
            if (font == null) throw new ArgumentNullException("font");
            ulong tag = font.ObjectTag;
            return tag != 0 ? _seenFontTags.Contains(tag) : _seenFontObjects.ContainsKey(font);
        }

        private sealed class ReferenceComparer : IEqualityComparer<object>
        {
            public new bool Equals(object x, object y)
            {
                return ReferenceEquals(x, y);
            }

            public int GetHashCode(object obj)
            {
                return RuntimeHelpers.GetHashCode(obj);
            }
        }
    }
}
