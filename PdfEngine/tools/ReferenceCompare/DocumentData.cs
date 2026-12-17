// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace PdfEngine.ReferenceCompare
{
    public sealed class LinkData
    {
        /// <summary>Kind name: ActionGoTo, ActionUri, ... (the reference's LinkActionKind names).</summary>
        public string Kind { get; set; }
        public string Url { get; set; }
        public bool HasBounds { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
    }

    public sealed class PageData
    {
        public PageData() { Links = new List<LinkData>(); }
        /// <summary>1-based.</summary>
        public int Index { get; set; }
        /// <summary>Page size in points as the reference reports it: /Rotate is not applied.</summary>
        public double WidthPoints { get; set; }
        public double HeightPoints { get; set; }
        public int Rotation { get; set; }
        public List<LinkData> Links { get; private set; }
        /// <summary>Set when the engine could not read the page.</summary>
        public string Error { get; set; }
    }

    public sealed class OutlineData
    {
        public OutlineData() { Children = new List<OutlineData>(); }
        public string Title { get; set; }
        /// <summary>Kind name; "-1" in the reference for an item without an action.</summary>
        public string Kind { get; set; }
        /// <summary>1-based destination page, 0 when unknown.</summary>
        public int Page { get; set; }
        public List<OutlineData> Children { get; set; }
    }

    /// <summary>Engine-neutral form of a reference <c>document.json</c>.</summary>
    public sealed class DocumentData
    {
        public static readonly string[] MetadataKeys =
            { "title", "author", "subject", "keywords", "creator", "producer", "creationDate", "lastModifiedDate" };

        public DocumentData()
        {
            Pages = new List<PageData>();
            Outline = new List<OutlineData>();
            Metadata = new Dictionary<string, string>();
        }

        public bool Loaded { get; set; }
        public int PageCount { get; set; }
        /// <summary>Keys of <see cref="MetadataKeys"/>; dates as yyyy-MM-ddTHH:mm:ss; absent or null for no value.</summary>
        public Dictionary<string, string> Metadata { get; private set; }
        public List<PageData> Pages { get; private set; }
        public List<OutlineData> Outline { get; set; }

        public static DocumentData LoadReference(string documentJsonPath)
        {
            return Parse(File.ReadAllText(documentJsonPath, Encoding.UTF8));
        }

        public static DocumentData Parse(string json)
        {
            JObject root;
            using (var reader = new JsonTextReader(new StringReader(json.TrimStart('\uFEFF'))) { DateParseHandling = DateParseHandling.None })
                root = JObject.Load(reader);
            var d = new DocumentData();
            d.Loaded = (bool?)root["loaded"] ?? true;
            d.PageCount = (int?)root["pageCount"] ?? 0;
            var meta = root["metadata"] as JObject;
            if (meta != null)
                foreach (var key in MetadataKeys)
                {
                    JToken t = meta[key];
                    d.Metadata[key] = t == null || t.Type == JTokenType.Null ? null : (string)t;
                }
            var pages = root["pages"] as JArray;
            if (pages != null)
                foreach (JObject p in pages)
                {
                    var page = new PageData
                    {
                        Index = (int?)p["index"] ?? d.Pages.Count + 1,
                        WidthPoints = (double?)p["widthPoints"] ?? 0,
                        HeightPoints = (double?)p["heightPoints"] ?? 0,
                        Rotation = (int?)p["rotation"] ?? 0
                    };
                    var links = p["links"] as JArray;
                    if (links != null)
                        foreach (JObject l in links)
                        {
                            var link = new LinkData { Kind = (string)l["kind"], Url = (string)l["url"] };
                            var b = l["bounds"] as JObject;
                            if (b != null)
                            {
                                link.HasBounds = true;
                                link.X = (double?)b["x"] ?? 0; link.Y = (double?)b["y"] ?? 0;
                                link.Width = (double?)b["width"] ?? 0; link.Height = (double?)b["height"] ?? 0;
                            }
                            page.Links.Add(link);
                        }
                    d.Pages.Add(page);
                }
            var outline = root["outline"] as JArray;
            if (outline != null) d.Outline = ParseOutline(outline);
            return d;
        }

        static List<OutlineData> ParseOutline(JArray items)
        {
            var list = new List<OutlineData>();
            foreach (JObject o in items)
            {
                var item = new OutlineData { Title = (string)o["title"], Kind = (string)o["kind"] };
                var dest = o["destination"] as JObject;
                item.Page = dest == null ? 0 : (int?)dest["page"] ?? 0;
                var kids = o["children"] as JArray;
                if (kids != null) item.Children = ParseOutline(kids);
                list.Add(item);
            }
            return list;
        }
    }
}
