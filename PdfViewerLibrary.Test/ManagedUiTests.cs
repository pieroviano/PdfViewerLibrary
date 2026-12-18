using System;
using PdfViewerLibrary.Enums;

namespace PdfViewerLibrary.Test
{
    /// <summary>Selects the managed engine for the duration of a test; the controls create their wrapper through <see cref="PdfWrapperCreator.Engine" />.</summary>
    internal static class ManagedEngineScope
    {
        public static void Enter()
        {
            PdfWrapperCreator.Engine = PdfEngineKind.Managed;
        }

        public static void Leave()
        {
            PdfWrapperCreator.ResetEngine();
            Quiesce();
        }

        /// <summary>
        /// Runs the finalizers of the objects the test left behind now, so they cannot run in the middle of a later test
        /// that uses the process-wide native state.
        /// </summary>
        public static void Quiesce()
        {
            for (var i = 0; i < 2; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }
    }

    /// <summary>The <see cref="PdfViewerControlTests" /> on the managed engine.</summary>
    public class ManagedPdfViewerControlTests : PdfViewerControlTests, IDisposable
    {
        /// <summary>Selects the managed engine.</summary>
        public ManagedPdfViewerControlTests()
        {
            ManagedEngineScope.Enter();
        }

        /// <summary>Restores the engine selection.</summary>
        public void Dispose()
        {
            ManagedEngineScope.Leave();
        }
    }

    /// <summary>The <see cref="PdfViewerCtrlTests" /> on the managed engine.</summary>
    public class ManagedPdfViewerCtrlTests : PdfViewerCtrlTests, IDisposable
    {
        /// <summary>Selects the managed engine.</summary>
        public ManagedPdfViewerCtrlTests()
        {
            ManagedEngineScope.Enter();
        }

        /// <summary>Restores the engine selection.</summary>
        public void Dispose()
        {
            ManagedEngineScope.Leave();
        }
    }

    /// <summary>The <see cref="DialogTests" /> on the managed engine.</summary>
    public class ManagedDialogTests : DialogTests, IDisposable
    {
        /// <summary>Selects the managed engine.</summary>
        public ManagedDialogTests()
        {
            ManagedEngineScope.Enter();
        }

        /// <summary>Restores the engine selection.</summary>
        public void Dispose()
        {
            ManagedEngineScope.Leave();
        }
    }

    /// <summary>The <see cref="PdfViewerFormTests" /> on the managed engine.</summary>
    public class ManagedPdfViewerFormTests : PdfViewerFormTests, IDisposable
    {
        /// <summary>Selects the managed engine.</summary>
        public ManagedPdfViewerFormTests()
        {
            ManagedEngineScope.Enter();
        }

        /// <summary>Restores the engine selection.</summary>
        public void Dispose()
        {
            ManagedEngineScope.Leave();
        }
    }
}
