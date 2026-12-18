// Ported from pdf.js src/core/image_utils.js (LocalImageCache, GlobalImageCache), part of
// PdfViewerLibrary.Engine (pdf.js commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0.
// Copyright Mozilla Foundation.
// Left out: the "decoded images" part of GlobalImageCache (startDecodedImage, setDecodedImage, takeDecodedImage,
// cleanupPage), which keeps browser VideoFrame/ImageBitmap objects. The colour space caches live in
// PdfViewerLibrary.Engine.Color, the function cache in PdfViewerLibrary.Engine.Functions.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Functions;

namespace PdfViewerLibrary.Engine.Images
{
    /// <summary>Decoded images of one resource scope (e.g. a page) by name and by reference.</summary>
    public sealed class LocalImageCache<T> : BaseLocalCache<T> where T : class
    {
        public LocalImageCache() : base(false) { }

        /// <summary>Caches the data under the reference (and name) or the name alone; the first value cached wins.</summary>
        public void Set(string name, Ref r, T data)
        {
            if (name == null) throw new ArgumentException("LocalImageCache.Set - expected \"name\" argument.");
            if (r != null)
            {
                if (RefCache.Has(r)) return;
                NameRefMap[name] = r;
                RefCache.Put(r, data);
                return;
            }
            if (NameMap.ContainsKey(name)) return;
            NameMap[name] = data;
        }
    }

    /// <summary>An entry of the <see cref="GlobalImageCache"/>.</summary>
    public sealed class GlobalImageEntry
    {
        public object Data { get; set; }

        /// <summary>Approximate size of the data; set once through <see cref="GlobalImageCache.AddByteSize"/>.</summary>
        public long ByteSize { get; set; }
    }

    /// <summary>Images used by several pages of a document, shared by reference.</summary>
    public sealed class GlobalImageCache
    {
        public const int NumPagesThreshold = 2;
        public const int MinImagesToCache = 10;
        public const long MaxByteSize = 50000000; // Fifty megabytes.

        private readonly RefSet _decodeFailedSet = new RefSet();
        private readonly Dictionary<string, HashSet<int>> _refCache = new Dictionary<string, HashSet<int>>();
        private readonly RefMap<GlobalImageEntry> _imageCache = new RefMap<GlobalImageEntry>();

        private long ByteSize
        {
            get
            {
                long byteSize = 0;
                foreach (GlobalImageEntry imageData in _imageCache) byteSize += imageData.ByteSize;
                return byteSize;
            }
        }

        private bool CacheLimitReached
        {
            get { return _imageCache.Size >= MinImagesToCache && ByteSize >= MaxByteSize; }
        }

        /// <summary>Records that the page uses the image; true once enough pages do and the cache has room.</summary>
        public bool ShouldCache(Ref r, int pageIndex)
        {
            HashSet<int> pageIndexSet;
            string key = r.ToString();
            if (!_refCache.TryGetValue(key, out pageIndexSet)) _refCache[key] = pageIndexSet = new HashSet<int>();
            pageIndexSet.Add(pageIndex);

            if (pageIndexSet.Count < NumPagesThreshold) return false;
            if (!_imageCache.Has(r) && CacheLimitReached) return false;
            return true;
        }

        public void AddDecodeFailed(Ref r) { _decodeFailedSet.Put(r); }

        public bool HasDecodeFailed(Ref r) { return _decodeFailedSet.Has(r); }

        /// <summary>Must be called after <see cref="SetData"/>.</summary>
        public void AddByteSize(Ref r, long byteSize)
        {
            GlobalImageEntry imageData = _imageCache.Get(r);
            if (imageData == null) return; // The image data isn't cached (the limit was reached).
            if (imageData.ByteSize != 0) return; // The byte-size has already been set.
            imageData.ByteSize = byteSize;
        }

        public GlobalImageEntry GetData(Ref r, int pageIndex)
        {
            HashSet<int> pageIndexSet;
            if (!_refCache.TryGetValue(r.ToString(), out pageIndexSet) || pageIndexSet.Count < NumPagesThreshold)
            {
                return null;
            }
            GlobalImageEntry imageData = _imageCache.Get(r);
            if (imageData == null) return null;
            // Ensure that we keep track of all pages containing the image reference.
            pageIndexSet.Add(pageIndex);
            return imageData;
        }

        public void SetData(Ref r, object data)
        {
            if (!_refCache.ContainsKey(r.ToString()))
            {
                throw new InvalidOperationException("GlobalImageCache.SetData - expected \"ShouldCache\" to have been called.");
            }
            if (_imageCache.Has(r)) return;
            if (CacheLimitReached)
            {
                PdfLog.Warn("GlobalImageCache.SetData - cache limit reached.");
                return;
            }
            _imageCache.Put(r, new GlobalImageEntry { Data = data });
        }

        public void Clear(bool onlyData = false)
        {
            if (!onlyData)
            {
                _decodeFailedSet.Clear();
                _refCache.Clear();
            }
            _imageCache.Clear();
        }
    }
}
