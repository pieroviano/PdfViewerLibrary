// Original code for the PdfViewerLibrary engine port (Phase 0 acceptance harness). Apache-2.0. Not a port of any third-party source.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace PdfEngine.ReferenceCompare
{
    /// <summary>Writes report.json and report.html.</summary>
    public static class ReportWriter
    {
        public static void Write(RunReport report, string outDir)
        {
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, "report.json"), ToJson(report).ToString(Formatting.Indented), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(outDir, "report.html"), ToHtml(report), new UTF8Encoding(false));
        }

        public static JObject ToJson(RunReport report)
        {
            var o = report.Options;
            var docs = new JArray();
            foreach (var d in report.Documents)
            {
                var checks = new JArray();
                foreach (var c in d.Checks)
                {
                    var jc = new JObject
                    {
                        { "kind", c.Kind }, { "page", c.Page }, { "variant", c.Variant },
                        { "status", c.Status.ToString().ToLowerInvariant() }, { "message", c.Message }
                    };
                    if (c.Metrics.Count > 0)
                    {
                        var m = new JObject();
                        foreach (var kv in c.Metrics) m[kv.Key] = kv.Value;
                        jc["metrics"] = m;
                    }
                    if (c.DiffImage != null) jc["diffImage"] = c.DiffImage;
                    if (c.KnownDefects.Count > 0) jc["knownDefects"] = new JArray(c.KnownDefects);
                    if (c.Details.Count > 0) jc["details"] = new JArray(c.Details);
                    checks.Add(jc);
                }
                docs.Add(new JObject
                {
                    { "file", d.File }, { "status", d.Status.ToString().ToLowerInvariant() },
                    { "seconds", Math.Round(d.Seconds, 2) }, { "checks", checks }
                });
            }
            return new JObject
            {
                { "generated", report.Generated.ToString("s", CultureInfo.InvariantCulture) },
                { "engine", report.Engine },
                { "thresholds", new JObject {
                    { "pixelTolerance", o.PixelTolerance }, { "maxOverTolerancePercent", o.MaxOverTolerancePercent },
                    { "minSsim", o.MinSsim }, { "ssimWindow", o.SsimWindow.ToString() },
                    { "pageSizeTolerancePoints", o.PageSizeTolerancePoints }, { "normalizeText", o.NormalizeText },
                    { "knownDefects", new JArray(o.EnabledKnownDefects) } } },
                { "totals", new JObject {
                    { "documentsPass", report.CountDocuments(CheckStatus.Pass) }, { "documentsFail", report.CountDocuments(CheckStatus.Fail) },
                    { "documentsSkip", report.CountDocuments(CheckStatus.Skip) },
                    { "checksPass", report.Count(CheckStatus.Pass) }, { "checksFail", report.Count(CheckStatus.Fail) },
                    { "checksSkip", report.Count(CheckStatus.Skip) } } },
                { "distributions", new JArray(report.Distributions) },
                { "documents", docs }
            };
        }

        public static string ToHtml(RunReport report)
        {
            var sb = new StringBuilder();
            sb.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>Reference comparison</title><style>")
              .Append("body{font:14px sans-serif;margin:20px}table{border-collapse:collapse}td,th{border:1px solid #ccc;padding:2px 6px;text-align:left;vertical-align:top}")
              .Append(".pass{background:#dfd}.fail{background:#fdd}.skip{background:#eee}pre{margin:0;font-size:12px}summary{cursor:pointer}</style></head><body>");
            sb.Append("<h1>Reference comparison</h1><p>Engine: ").Append(E(report.Engine)).Append(", generated ")
              .Append(report.Generated.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append("</p>");
            sb.AppendFormat(CultureInfo.InvariantCulture, "<p>Documents: {0} pass, {1} fail, {2} skip. Checks: {3} pass, {4} fail, {5} skip.</p>",
                report.CountDocuments(CheckStatus.Pass), report.CountDocuments(CheckStatus.Fail), report.CountDocuments(CheckStatus.Skip),
                report.Count(CheckStatus.Pass), report.Count(CheckStatus.Fail), report.Count(CheckStatus.Skip));
            var op = report.Options;
            sb.AppendFormat(CultureInfo.InvariantCulture, "<p>Thresholds: pixel tolerance {0}/255, at most {1}% over tolerance, SSIM &gt;= {2} ({3}).</p>",
                op.PixelTolerance, op.MaxOverTolerancePercent, op.MinSsim, op.SsimWindow);
            if (report.Distributions.Count > 0)
            {
                sb.Append("<h2>Image metric distributions</h2><pre>");
                foreach (string d in report.Distributions) sb.Append(E(d)).Append('\n');
                sb.Append("</pre>");
            }
            sb.Append("<h2>Documents</h2><table><tr><th>Document</th><th>Status</th><th>Checks</th></tr>");
            foreach (var d in report.Documents)
            {
                sb.Append("<tr class=\"").Append(d.Status.ToString().ToLowerInvariant()).Append("\"><td>").Append(E(d.File))
                  .Append("</td><td>").Append(d.Status).Append("</td><td><details><summary>")
                  .Append(Summary(d)).Append("</summary><table>");
                foreach (var c in d.Checks)
                {
                    sb.Append("<tr class=\"").Append(c.Status.ToString().ToLowerInvariant()).Append("\"><td>").Append(E(c.Kind))
                      .Append(c.Page > 0 ? " p" + c.Page : "").Append(c.Variant != null ? " " + E(c.Variant) : "")
                      .Append("</td><td>").Append(c.Status).Append("</td><td>").Append(E(c.Message));
                    foreach (var kv in c.Metrics)
                        sb.Append("<br>").Append(E(kv.Key)).Append(" = ").Append(kv.Value.ToString("0.#####", CultureInfo.InvariantCulture));
                    if (c.KnownDefects.Count > 0) sb.Append("<br>known defects: ").Append(E(string.Join(", ", c.KnownDefects.ToArray())));
                    if (c.DiffImage != null) sb.Append("<br><a href=\"").Append(E(c.DiffImage)).Append("\">diff image</a>");
                    if (c.Details.Count > 0)
                    {
                        sb.Append("<pre>");
                        foreach (string line in c.Details) sb.Append(E(line)).Append('\n');
                        sb.Append("</pre>");
                    }
                    sb.Append("</td></tr>");
                }
                sb.Append("</table></details></td></tr>");
            }
            sb.Append("</table></body></html>");
            return sb.ToString();
        }

        static string Summary(DocumentResult d)
        {
            int p = 0, f = 0, s = 0;
            foreach (var c in d.Checks)
            {
                if (c.Status == CheckStatus.Pass) p++; else if (c.Status == CheckStatus.Fail) f++; else s++;
            }
            return p + " pass, " + f + " fail, " + s + " skip";
        }

        static string E(string s) { return WebUtility.HtmlEncode(s ?? string.Empty); }
    }
}
