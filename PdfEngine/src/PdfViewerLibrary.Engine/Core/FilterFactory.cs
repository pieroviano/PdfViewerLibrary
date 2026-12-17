// Filter creation modelled on Parser.makeFilter in pdf.js src/core/parser.js (commit 79cabe36), Apache-2.0.
// Copyright Mozilla Foundation. The registry itself is new: decoders register themselves instead of being
// hard-wired into the parser.
using System;
using System.Collections.Generic;

namespace PdfViewerLibrary.Engine.Core
{
    /// <summary>Everything a decoder needs to wrap a stream in a filter.</summary>
    public sealed class FilterContext
    {
        public BaseStream Stream { get; set; }

        /// <summary>Canonical filter name (abbreviations such as "Fl" are already mapped).</summary>
        public string Name { get; set; }

        /// <summary>Known length of the raw data, or null (pdf.js <c>maybeLength</c>).</summary>
        public int? MaybeLength { get; set; }

        /// <summary>The matching /DecodeParms dictionary, or null.</summary>
        public Dict Params { get; set; }

        public ICipherTransform CipherTransform { get; set; }
        public IXRef Xref { get; set; }
    }

    /// <summary>Creates the decoding stream for a filter. Throwing is allowed: the parser maps it to a NullStream.</summary>
    public delegate BaseStream FilterCreator(FilterContext context);

    /// <summary>
    /// Registry of stream filters. Decoders register under the canonical name, e.g.
    /// <c>FilterFactory.Register("FlateDecode", ctx =&gt; new FlateStream(ctx.Stream, ctx.MaybeLength))</c>;
    /// the abbreviations used by inline images (Fl, LZW, DCT, JPX, A85, AHx, CCF, RL) resolve automatically.
    /// "Crypt" is registered by default. Unregistered filters are skipped with a warning, like in pdf.js.
    /// </summary>
    public static class FilterFactory
    {
        private static readonly object Sync = new object();
        private static readonly Dictionary<string, FilterCreator> Creators = new Dictionary<string, FilterCreator>();

        private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>
        {
            { "Fl", "FlateDecode" },
            { "LZW", "LZWDecode" },
            { "DCT", "DCTDecode" },
            { "JPX", "JPXDecode" },
            { "A85", "ASCII85Decode" },
            { "AHx", "ASCIIHexDecode" },
            { "CCF", "CCITTFaxDecode" },
            { "RL", "RunLengthDecode" },
        };

        static FilterFactory()
        {
            Creators["Crypt"] = CreateCrypt;
            BuiltIns.EnsureRegistered();
        }

        /// <summary>Canonical name of a filter (abbreviation resolved).</summary>
        public static string Canonicalize(string name)
        {
            string canonical;
            return name != null && Aliases.TryGetValue(name, out canonical) ? canonical : name;
        }

        /// <summary>Registers (or replaces) the creator of a filter.</summary>
        public static void Register(string name, FilterCreator creator)
        {
            if (name == null) throw new ArgumentNullException("name");
            if (creator == null) throw new ArgumentNullException("creator");
            lock (Sync) Creators[Canonicalize(name)] = creator;
        }

        public static bool Unregister(string name)
        {
            lock (Sync) return Creators.Remove(Canonicalize(name));
        }

        /// <summary>The creator registered under a filter name, or null (lets tests restore a registration).</summary>
        internal static FilterCreator Find(string name)
        {
            FilterCreator creator;
            lock (Sync) return Creators.TryGetValue(Canonicalize(name), out creator) ? creator : null;
        }

        public static bool IsRegistered(string name)
        {
            lock (Sync) return Creators.ContainsKey(Canonicalize(name));
        }

        /// <summary>
        /// Wraps <paramref name="stream"/> in the filter <paramref name="name"/> (pdf.js <c>makeFilter</c>).
        /// </summary>
        public static BaseStream Create(BaseStream stream, string name, int? maybeLength, Dict @params,
            ICipherTransform cipherTransform = null, IXRef xref = null)
        {
            // A /Length can be wrong (e.g. zero for non-empty streams); only skip when certain the stream is empty.
            if (maybeLength == 0)
            {
                PdfLog.Warn("Empty \"" + name + "\" stream.");
                return new NullStream();
            }

            string canonical = Canonicalize(name);
            FilterCreator creator;
            lock (Sync) Creators.TryGetValue(canonical, out creator);
            if (creator == null)
            {
                PdfLog.Warn("Filter \"" + name + "\" is not supported.");
                return stream;
            }
            try
            {
                return creator(new FilterContext
                {
                    Stream = stream,
                    Name = canonical,
                    MaybeLength = maybeLength,
                    Params = @params,
                    CipherTransform = cipherTransform,
                    Xref = xref,
                });
            }
            catch (MissingDataException)
            {
                throw;
            }
            catch (Exception ex)
            {
                PdfLog.Warn("Invalid stream: \"" + ex.Message + "\"");
                return new NullStream();
            }
        }

        private static BaseStream CreateCrypt(FilterContext ctx)
        {
            if (ctx.CipherTransform == null)
            {
                PdfLog.Warn("Filter \"Crypt\" is missing a cipher transform.");
                return ctx.Stream;
            }
            object param = ctx.Params != null ? ctx.Params.Get("Name") : null;
            // Default to "Identity" (PDF 7.4.10).
            Name cryptName = param as Name ?? Name.Get("Identity");
            return ctx.CipherTransform.CreateStream(ctx.Stream, ctx.MaybeLength ?? 0, cryptName);
        }
    }
}
