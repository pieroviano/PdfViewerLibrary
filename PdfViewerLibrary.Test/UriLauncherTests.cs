using System;
using System.Collections.Generic;
using System.Diagnostics;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Tests of <see cref="UriLauncher" />, which opens link URIs with the registered handler.
    /// </summary>
    public class UriLauncherTests
    {
        [Fact]
        public void CreateStartInfo_UsesTheShellHandlerOfTheUri()
        {
            var info = UriLauncher.CreateStartInfo("https://example.com/a?b=1");

            Assert.Equal("https://example.com/a?b=1", info.FileName);
            Assert.True(info.UseShellExecute);
            Assert.True(string.IsNullOrEmpty(info.Arguments));
        }

        [Theory]
        [InlineData("http://example.com")]
        [InlineData("HTTPS://example.com/x")]
        [InlineData("ftp://example.com/file")]
        [InlineData("mailto:someone@example.com")]
        public void IsAllowed_AcceptsWebAndMailUris(string url)
        {
            Assert.True(UriLauncher.IsAllowed(url));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("calc.exe")]
        [InlineData(@"C:\Windows\System32\calc.exe")]
        [InlineData("file:///C:/Windows/System32/calc.exe")]
        [InlineData(@"\\server\share\run.exe")]
        [InlineData("javascript:alert(1)")]
        public void IsAllowed_RejectsEverythingElse(string url)
        {
            Assert.False(UriLauncher.IsAllowed(url));
        }

        [Fact]
        public void Open_StartsTheProcessForAnAllowedUri()
        {
            WithStarter(started =>
            {
                Assert.True(UriLauncher.Open(" https://example.com/page "));

                var info = Assert.Single(started);
                Assert.Equal("https://example.com/page", info.FileName);
                Assert.True(info.UseShellExecute);
            });
        }

        [Fact]
        public void Open_DoesNotStartAnythingForARejectedUri()
        {
            WithStarter(started =>
            {
                Assert.False(UriLauncher.Open("file:///C:/Windows/System32/calc.exe"));
                Assert.Empty(started);
            });
        }

        [Fact]
        public void Open_ReportsAFailureToStartWithoutThrowing()
        {
            var original = UriLauncher.StartProcess;
            UriLauncher.StartProcess = info => { throw new InvalidOperationException("no handler"); };
            try
            {
                Assert.False(UriLauncher.Open("https://example.com"));
            }
            finally
            {
                UriLauncher.StartProcess = original;
            }
        }

        private static void WithStarter(Action<List<ProcessStartInfo>> test)
        {
            var original = UriLauncher.StartProcess;
            var started = new List<ProcessStartInfo>();
            UriLauncher.StartProcess = started.Add;
            try
            {
                test(started);
            }
            finally
            {
                UriLauncher.StartProcess = original;
            }
        }
    }
}
