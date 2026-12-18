// Fact and Theory that report Skipped, with the missing font files as the reason, when the Windows fonts they were
// calibrated with are not installed (xunit 2.x has no dynamic skip: Skip is read when the tests are discovered).
using System;
using System.IO;
using Xunit;

namespace PdfViewerLibrary.Engine.Tests.Rendering
{
    internal static class InstalledFonts
    {
        public static string SkipReason(string[] files)
        {
            string dir = Environment.GetEnvironmentVariable("windir");
            string fonts = string.IsNullOrEmpty(dir) ? null : Path.Combine(dir, "Fonts");
            foreach (string file in files)
            {
                if (fonts == null || !File.Exists(Path.Combine(fonts, file)))
                {
                    return "Font not installed: " + file + " (these tests are calibrated with the Windows system fonts).";
                }
            }
            return null;
        }
    }

    public sealed class InstalledFontsFactAttribute : FactAttribute
    {
        public InstalledFontsFactAttribute(params string[] files)
        {
            Skip = InstalledFonts.SkipReason(files);
        }
    }

    public sealed class InstalledFontsTheoryAttribute : TheoryAttribute
    {
        public InstalledFontsTheoryAttribute(params string[] files)
        {
            Skip = InstalledFonts.SkipReason(files);
        }
    }
}
