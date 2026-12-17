// Ported from pdf.js src/core/image_utils.js (LocalColorSpaceCache, GlobalColorSpaceCache; pdf.js, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
using System;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Functions;

namespace PdfViewerLibrary.Engine.Color
{
    /// <summary>Colour spaces of one resource scope (e.g. a page) by name and by reference.</summary>
    public sealed class LocalColorSpaceCache : BaseLocalCache<ColorSpace>
    {
        public LocalColorSpaceCache() : base(false) { }

        /// <summary>Caches <paramref name="data"/> under the reference and/or the name; the first value cached wins.</summary>
        public void Set(string name, Ref r, ColorSpace data)
        {
            if (name == null && r == null)
            {
                throw new ArgumentException("LocalColorSpaceCache.Set - expected \"name\" and/or \"ref\" argument.");
            }
            if (r != null)
            {
                if (RefCache.Has(r)) return;
                if (name != null)
                {
                    // Optional when the reference is defined.
                    NameRefMap[name] = r;
                }
                RefCache.Put(r, data);
                return;
            }
            if (NameMap.ContainsKey(name)) return;
            NameMap[name] = data;
        }
    }

    /// <summary>Colour spaces shared by the whole document, by reference.</summary>
    public sealed class GlobalColorSpaceCache : BaseLocalCache<ColorSpace>
    {
        public GlobalColorSpaceCache() : base(true) { }

        public void Set(string name, Ref r, ColorSpace data)
        {
            if (r == null) throw new ArgumentException("GlobalColorSpaceCache.Set - expected \"ref\" argument.");
            if (RefCache.Has(r)) return;
            RefCache.Put(r, data);
        }

        public void Clear()
        {
            RefCache.Clear();
        }
    }
}
