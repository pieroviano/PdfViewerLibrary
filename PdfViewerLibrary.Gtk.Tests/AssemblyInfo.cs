using System;
using System.Reflection;
using Gtk.Windows.Forms.Automation.Xunit;
using PdfViewerLibrary.Test;
using Xunit;
using Xunit.Sdk;

// The library keeps process-wide static state, so the suite runs serially (as PdfViewerLibrary.Test does).
[assembly: CollectionBehavior(DisableTestParallelization = true)]

// Runs every test on the one thread that GTK needs, with GTK initialized.
[assembly: TestFramework(GtkTestFramework.TypeName, GtkTestFramework.AssemblyName)]

// See GtkInitialization.
[assembly: GtkInitialization]

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Initializes GTK on the test thread before every test. The framework queues its own initialization behind the first
    /// test, and Gtk.Drawing initializes GTK in the static constructor of <c>Image</c> on whatever thread touches an image first.
    /// On Windows that has to be the STA test thread: when the first image is created by a thread-pool thread (a JPEG
    /// export, for example) GDK fails with "OleInitialize failed" and the test host crashes.
    /// </summary>
    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Method)]
    public sealed class GtkInitializationAttribute : BeforeAfterTestAttribute
    {
        public override void Before(MethodInfo methodUnderTest)
        {
            global::System.Windows.Forms.Application.Init();
        }
    }
}
