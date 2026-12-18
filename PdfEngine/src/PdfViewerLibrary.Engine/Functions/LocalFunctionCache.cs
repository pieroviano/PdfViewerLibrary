// Ported from pdf.js src/core/image_utils.js (BaseLocalCache, LocalFunctionCache; pdf.js, commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Functions
{
    /// <summary>Cache of parsed objects by reference and (optionally) by name (pdf.js <c>BaseLocalCache</c>).</summary>
    public abstract class BaseLocalCache<T> where T : class
    {
        private readonly bool _onlyRefs;
        private readonly Dictionary<string, Ref> _nameRefMap;
        private readonly Dictionary<string, T> _imageMap;
        private readonly RefMap<T> _imageCache = new RefMap<T>();

        protected BaseLocalCache(bool onlyRefs)
        {
            _onlyRefs = onlyRefs;
            if (!onlyRefs)
            {
                _nameRefMap = new Dictionary<string, Ref>();
                _imageMap = new Dictionary<string, T>();
            }
        }

        protected RefMap<T> RefCache { get { return _imageCache; } }
        protected Dictionary<string, Ref> NameRefMap { get { return _nameRefMap; } }
        protected Dictionary<string, T> NameMap { get { return _imageMap; } }

        public T GetByName(string name)
        {
            if (_onlyRefs) throw new InvalidOperationException("Should not call `GetByName` method.");
            Ref r;
            if (name != null && _nameRefMap.TryGetValue(name, out r) && r != null) return GetByRef(r);
            T data;
            return name != null && _imageMap.TryGetValue(name, out data) ? data : null;
        }

        public T GetByRef(Ref r)
        {
            return r == null ? null : _imageCache.Get(r);
        }
    }

    /// <summary>Parsed functions of a document by reference (pdf.js <c>LocalFunctionCache</c>).</summary>
    public sealed class LocalFunctionCache : BaseLocalCache<PdfFunction>
    {
        public LocalFunctionCache() : base(true) { }

        public void Set(string name, Ref r, PdfFunction data)
        {
            if (r == null) throw new ArgumentException("LocalFunctionCache.Set - expected \"ref\" argument.");
            if (RefCache.Has(r)) return;
            RefCache.Put(r, data);
        }
    }
}
