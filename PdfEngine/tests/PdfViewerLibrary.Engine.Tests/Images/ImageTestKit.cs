using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Color;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;
using PdfViewerLibrary.Engine.Functions;
using PdfViewerLibrary.Engine.Images;
using PdfViewerLibrary.Engine.Tests.Document;

namespace PdfViewerLibrary.Engine.Tests.Images
{
    /// <summary>Builders for synthetic images and access to the images of corpus files.</summary>
    internal sealed class ImageTestKit
    {
        public readonly FakeXRef Xref;
        public readonly PdfFunctionFactory Factory;
        public readonly GlobalColorSpaceCache Global = new GlobalColorSpaceCache();
        public readonly LocalColorSpaceCache Local = new LocalColorSpaceCache();

        public ImageTestKit(IXRef xref = null)
        {
            Xref = xref as FakeXRef ?? new FakeXRef();
            Factory = new PdfFunctionFactory(xref ?? Xref);
            Real = xref;
        }

        public readonly IXRef Real;

        public IXRef X { get { return Real ?? Xref; } }

        /// <summary>A stream over <paramref name="data"/> with the given dictionary entries (key, value, ...).</summary>
        public Core.Stream Stream(byte[] data, params object[] entries)
        {
            Dict dict = Xref.D(entries);
            return new Core.Stream(data, 0, data.Length, dict);
        }

        public PdfImage Build(BaseStream image, bool inline = false, Dict res = null)
        {
            return PdfImage.BuildImage(new PdfImageOptions
            {
                Xref = X,
                Res = res ?? new Dict(),
                Image = image,
                IsInline = inline,
                PdfFunctionFactory = Factory,
                GlobalColorSpaceCache = Global,
                LocalColorSpaceCache = Local,
            });
        }

        /// <summary>Same defaults as the createImage helper of the pdf.js image spec.</summary>
        public PdfImage Create(int width, int height, byte[] data, object colorSpace = null, int bpc = 8,
            List<object> decode = null, BaseStream smask = null, object mask = null)
        {
            var entries = new List<object>
            {
                "Width", width, "Height", height, "BitsPerComponent", bpc,
                "ColorSpace", colorSpace ?? Name.Get("DeviceRGB"),
            };
            if (decode != null) { entries.Add("Decode"); entries.Add(decode); }
            if (smask != null) { entries.Add("SMask"); entries.Add(smask); }
            if (mask != null) { entries.Add("Mask"); entries.Add(mask); }
            return Build(Stream(data, entries.ToArray()));
        }

        public Core.Stream SMask(int width, int height, byte[] data, int bpc = 8, List<object> matte = null)
        {
            var entries = new List<object>
            {
                "Width", width, "Height", height, "BitsPerComponent", bpc, "ColorSpace", Name.Get("DeviceGray"),
            };
            if (matte != null) { entries.Add("Matte"); entries.Add(matte); }
            return Stream(data, entries.ToArray());
        }

        public Core.Stream MaskStream(int width, int height, byte[] data, List<object> decode = null)
        {
            var entries = new List<object> { "Width", width, "Height", height, "ImageMask", true };
            if (decode != null) { entries.Add("Decode"); entries.Add(decode); }
            return Stream(data, entries.ToArray());
        }

        public static List<object> Nums(params double[] v)
        {
            var l = new List<object>();
            foreach (double d in v) l.Add(PdfNumber.Normalize(d));
            return l;
        }

        public static byte[] B(params int[] v)
        {
            var b = new byte[v.Length];
            for (int i = 0; i < v.Length; i++) b[i] = (byte)v[i];
            return b;
        }

        public static uint Fnv(byte[] data)
        {
            uint h = 2166136261;
            foreach (byte b in data) h = (h ^ b) * 16777619;
            return h;
        }

        /// <summary>The image XObjects of the resources of a page (and of the forms it uses).</summary>
        public static List<KeyValuePair<string, BaseStream>> PageImages(PdfFile pdf, int pageIndex)
        {
            var result = new List<KeyValuePair<string, BaseStream>>();
            Page page = pdf.Catalog.GetPage(pageIndex);
            Collect(page.Resources, "", result, new HashSet<string>(), 0);
            return result;
        }

        private static void Collect(Dict resources, string prefix, List<KeyValuePair<string, BaseStream>> result,
            HashSet<string> seen, int depth)
        {
            if (resources == null || depth > 4) return;
            var xobjects = resources.Get("XObject") as Dict;
            if (xobjects == null) return;
            foreach (string key in xobjects.GetKeys())
            {
                object raw = xobjects.GetRaw(key);
                string id = raw is Ref ? raw.ToString() : prefix + key;
                if (!seen.Add(id)) continue;
                var stream = xobjects.Get(key) as BaseStream;
                if (stream == null || stream.Dict == null) continue;
                var subtype = stream.Dict.Get("Subtype") as Name;
                if (subtype != null && subtype.Value == "Image")
                {
                    result.Add(new KeyValuePair<string, BaseStream>(prefix + key, stream));
                }
                else if (subtype != null && subtype.Value == "Form")
                {
                    Collect(stream.Dict.Get("Resources") as Dict, prefix + key + "/", result, seen, depth + 1);
                }
            }
        }
    }
}
