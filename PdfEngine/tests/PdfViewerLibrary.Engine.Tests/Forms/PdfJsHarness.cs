// Test helper; original code, no pdf.js port. Runs the Node scripts of PdfEngine/tools/pdfjs-harness.
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using Newtonsoft.Json.Linq;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Forms
{
    internal sealed class HarnessResult
    {
        public int ExitCode;
        public string StdOut;
        public string StdErr;

        /// <summary>The script's JSON output (stdout).</summary>
        public JObject Json { get { return JObject.Parse(StdOut); } }
    }

    /// <summary>
    /// Runs "node &lt;script&gt;" from PdfEngine/tools/pdfjs-harness against the pdf.js sources (PDFENGINE_PDFJS_DIR or the
    /// submodule). <see cref="UnavailableReason"/> says why the harness cannot run (no node, no pdf.js sources).
    /// </summary>
    internal static class PdfJsHarness
    {
        private static string _node;
        private static string _reason;
        private static bool _probed;

        public static string HarnessDir { get { return Path.Combine(Corpus.EngineDir(), "tools", "pdfjs-harness"); } }

        /// <summary>Null when the harness is usable, else the reason it is not.</summary>
        public static string UnavailableReason
        {
            get
            {
                if (!_probed) Probe();
                return _reason;
            }
        }

        public static bool IsAvailable { get { return UnavailableReason == null; } }

        private static void Probe()
        {
            _probed = true;
            try
            {
                if (!File.Exists(Path.Combine(HarnessDir, "check.mjs"))) { _reason = "the pdf.js harness scripts were not found in " + HarnessDir; return; }
                string root = Environment.GetEnvironmentVariable("PDFENGINE_PDFJS_DIR");
                if (string.IsNullOrEmpty(root)) root = Path.Combine(Corpus.EngineDir(), "external", "pdf.js");
                if (!File.Exists(Path.Combine(root, "src", "pdf.js"))) { _reason = "the pdf.js sources were not found at \"" + root + "\" (set PDFENGINE_PDFJS_DIR)"; return; }
                string node = FindNode();
                if (node == null) { _reason = "node was not found (put it on PATH or set PDFENGINE_NODE)"; return; }
                HarnessResult v = Execute(node, "--version", null);
                if (v.ExitCode != 0) { _reason = "node --version failed: " + v.StdErr; return; }
                // The harness needs module.registerHooks; the pinned pdf.js sources call Promise.try and
                // Uint8Array.prototype.toHex. Probe the features rather than guess the version that has them all.
                HarnessResult f = Execute(node, "-p \"typeof require('node:module').registerHooks === 'function' && typeof Promise.try === 'function' && typeof Uint8Array.prototype.toHex === 'function'\"", null);
                if (f.ExitCode != 0 || f.StdOut.Trim() != "true") { _reason = "node " + v.StdOut.Trim() + " is too old (it lacks module.registerHooks, Promise.try or Uint8Array.prototype.toHex)"; return; }
                _node = node;
            }
            catch (Exception e)
            {
                _reason = "the pdf.js harness could not be probed: " + e.Message;
            }
        }

        private static string FindNode()
        {
            string env = Environment.GetEnvironmentVariable("PDFENGINE_NODE");
            if (!string.IsNullOrEmpty(env)) return File.Exists(env) ? env : null;
            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string dir in path.Split(Path.PathSeparator))
            {
                if (dir.Length == 0) continue;
                // Only a native node off Windows: a node.exe reached through /mnt/c on PATH cannot run the harness.
                foreach (string name in Path.DirectorySeparatorChar == '\\' ? new[] { "node.exe", "node" } : new[] { "node" })
                {
                    try
                    {
                        string candidate = Path.Combine(dir.Trim('"'), name);
                        if (File.Exists(candidate)) return candidate;
                    }
                    catch (ArgumentException) { }
                }
            }
            return null;
        }

        /// <summary>Runs a harness script (for example "check.mjs") with the given arguments.</summary>
        public static HarnessResult Run(string script, params string[] args)
        {
            string reason = UnavailableReason;
            if (reason != null) throw new InvalidOperationException("The pdf.js harness is not available: " + reason);
            var sb = new StringBuilder();
            sb.Append(Quote(Path.Combine(HarnessDir, script)));
            foreach (string a in args) sb.Append(' ').Append(Quote(a));
            return Execute(_node, sb.ToString(), HarnessDir);
        }

        private static string Quote(string s)
        {
            s = s.Replace("\"", "\\\"");
            if (s.EndsWith("\\")) s += "\\";
            return "\"" + s + "\"";
        }

        private static HarnessResult Execute(string file, string arguments, string workingDir)
        {
            var psi = new ProcessStartInfo(file, arguments)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                CreateNoWindow = true,
            };
            if (workingDir != null) psi.WorkingDirectory = workingDir;
            using (Process p = Process.Start(psi))
            {
                var err = new StringBuilder();
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (err) err.AppendLine(e.Data); };
                p.BeginErrorReadLine();
                string stdout = p.StandardOutput.ReadToEnd();
                if (!p.WaitForExit(120000))
                {
                    try { p.Kill(); } catch (InvalidOperationException) { }
                    throw new TimeoutException("The pdf.js harness did not finish within 120 s: " + file + " " + arguments);
                }
                p.WaitForExit(); // flush the asynchronous stderr reader
                return new HarnessResult { ExitCode = p.ExitCode, StdOut = stdout, StdErr = err.ToString() };
            }
        }
    }

    /// <summary>A [Fact] that is skipped, with a message, when the pdf.js harness (node + pdf.js sources) is not available.</summary>
    internal sealed class PdfJsHarnessFactAttribute : FactAttribute
    {
        public PdfJsHarnessFactAttribute()
        {
            string reason = PdfJsHarness.UnavailableReason;
            if (reason != null) Skip = "pdf.js harness unavailable: " + reason;
        }
    }

    /// <summary>A [Fact] that is skipped unless PDFENGINE_EXPORT_FORM_FIXTURES names the folder to export to.</summary>
    internal sealed class ExportFormFixturesFactAttribute : FactAttribute
    {
        public ExportFormFixturesFactAttribute()
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PDFENGINE_EXPORT_FORM_FIXTURES")))
                Skip = "set PDFENGINE_EXPORT_FORM_FIXTURES to export";
        }
    }

    /// <summary>A [Theory] counterpart of <see cref="PdfJsHarnessFactAttribute"/>.</summary>
    internal sealed class PdfJsHarnessTheoryAttribute : TheoryAttribute
    {
        public PdfJsHarnessTheoryAttribute()
        {
            string reason = PdfJsHarness.UnavailableReason;
            if (reason != null) Skip = "pdf.js harness unavailable: " + reason;
        }
    }
}
