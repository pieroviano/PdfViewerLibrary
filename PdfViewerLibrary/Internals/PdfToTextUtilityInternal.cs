using CoreLibrary.StringManipulation;
using PdfViewerLibrary.Platform;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;

namespace PdfViewerLibrary
{
    /// <summary>
    ///     Class PdfToTextUtilityInternal.
    ///     Implements the <see cref="IPdfToTextUtility" />
    /// </summary>
    /// <seealso cref="IPdfToTextUtility" />
    internal class PdfToTextUtilityInternal : IPdfToTextUtility
    {
        /// <summary>
        ///     The output
        /// </summary>
        private string _output;

        /// <summary>
        ///     recognize files as an asynchronous operation.
        /// </summary>
        /// <param name="fileNames">The file names.</param>
        /// <param name="timeOut">The time out.</param>
        /// <returns>Task&lt;System.String[]&gt;.</returns>
        public string[] RecognizeFiles(string[] fileNames, int timeOut)
        {
            var texts = new List<string>();
            foreach (var fileName in fileNames)
            {
                texts.Add(DoRecognizeFile(fileName, timeOut));
            }

            return texts.ToArray();
        }

        /// <summary>
        ///     Recognizes the file.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <returns>System.String.</returns>
        public string RecognizeFile(string fileName)
        {
            return RecognizeFile(fileName, 0);
        }

        /// <summary>
        ///     Recognizes the files.
        /// </summary>
        /// <param name="fileNames">The file names.</param>
        /// <returns>System.String[].</returns>
        public string[] RecognizeFiles(string[] fileNames)
        {
            return RecognizeFiles(fileNames, 0);
        }

        /// <summary>
        ///     Recognizes the file.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <param name="timeOut">The time out.</param>
        /// <returns>System.String.</returns>
        public string RecognizeFile(string fileName, int timeOut)
        {
            var recognizeFile = DoRecognizeFile(fileName, timeOut);
            return recognizeFile;
        }

        private static readonly object WorkerLock = new object();
        private static int _runningWorkers;

        /// <summary>
        ///     Waits until every text extraction worker has ended, including those whose caller gave up with a
        ///     <see cref="TimeoutException" />.
        /// </summary>
        /// <returns>True when no worker is running any more, false when the time out elapsed first.</returns>
        internal static bool WaitForWorkers(int timeOut)
        {
            var end = DateTime.UtcNow.AddMilliseconds(timeOut);
            lock (WorkerLock)
            {
                while (_runningWorkers > 0)
                {
                    var left = end - DateTime.UtcNow;
                    if (left <= TimeSpan.Zero || !Monitor.Wait(WorkerLock, left))
                    {
                        return _runningWorkers == 0;
                    }
                }

                return true;
            }
        }

        /// <summary>
        ///     recognize file as an asynchronous operation.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <param name="timeOut">The time out.</param>
        /// <returns>Task&lt;System.String&gt;.</returns>
        private string DoRecognizeFile(string fileName, int timeOut)
        {
            return PlatformServices.Current.CanShowFormsOnWorkerThreads
                ? RecognizeWithViewer(fileName, timeOut)
                : ExtractText(fileName, timeOut);
        }

        /// <summary>
        /// Extracts the text straight from the document. GTK cannot host the viewer form on a second thread (the host
        /// crashes), and the form is only a means to load the document, so no form is created.
        /// </summary>
        private string ExtractText(string fileName, int timeOut)
        {
            string text = null;
            Exception error = null;
            lock (WorkerLock)
            {
                _runningWorkers++;
            }

            var worker = new Thread(() =>
            {
                try
                {
                    using (var pdfDoc = new PdfWrapperCreator().GetPdfWrapper())
                    {
                        pdfDoc.LoadPdf(fileName);
                        var pages = new List<string>();
                        for (var i = 1; i <= pdfDoc.PageCount; i++)
                        {
                            pages.Add(pdfDoc.Pages[i].Text?.ReplaceTabsWithSpaces().ReplaceDiacritics());
                        }

                        text = string.Join("\n", pages);
                    }
                }
                catch (Exception ex)
                {
                    error = ex;
                }
                finally
                {
                    lock (WorkerLock)
                    {
                        _runningWorkers--;
                        Monitor.PulseAll(WorkerLock);
                    }
                }
            })
            { IsBackground = true };
            worker.Start();
            if (timeOut > 0)
            {
                if (!worker.Join(timeOut))
                {
                    // A thread cannot be aborted on .NET Core: it is a background thread and ends with the process.
                    throw new TimeoutException("Timeout recognizing file");
                }
            }
            else
            {
                worker.Join();
            }

            if (error != null)
            {
#if NET35 || NET40
                throw new System.Reflection.TargetInvocationException(error);
#else
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
#endif
            }

            return text;
        }

        private string RecognizeWithViewer(string fileName, int timeOut)
        {
            var guard = new TimeoutGuard();
            var task =
                new Thread(() =>
                {
                    var thread = new Thread(() =>
                    {
                        using (var pdfViewer = PdfViewerUtility.CreateMainForm(true))
                        {
                            var worker = Thread.CurrentThread;
                            if (timeOut > 0)
                            {
                                guard.Start(timeOut, () => OnTimeout(worker, (Form)pdfViewer));
                            }
                            pdfViewer.OpenVisible = false;
                            pdfViewer.PdfFileName = fileName;
                            pdfViewer.HandleAvailable += PdfViewer_Load;
                            try
                            {
                                ((Form)pdfViewer).ShowDialog();
                            }
                            finally
                            {
                                // If Complete() returns true the timeout action never runs. If it returns false the timeout won: the
                                // viewer may still be closed (or the thread aborted) after this block, and the caller reports a TimeoutException.
                                guard.Complete();
                            }
                        }
                    });
                    ThreadApartment.SetStaIfSupported(thread);
                    thread.Start();
                    thread.Join();
                });
            task.Start();
            task.Join();
            if (timeOut > 0 && guard.TimedOut)
            {
                throw new TimeoutException("Timeout recognizing file");
            }

            return _output;
        }

        /// <summary>
        ///     Stops a recognition that ran out of time: aborts the worker thread (.NET Framework) or closes the viewer
        ///     (.NET Core, where <see cref="Thread.Abort()" /> is not supported). <see cref="TimeoutGuard" /> runs it at most once,
        ///     and never after the recognition completed.
        /// </summary>
        /// <param name="worker">The thread running the viewer.</param>
        /// <param name="viewer">The viewer form running the recognition.</param>
        private static void OnTimeout(Thread worker, Form viewer)
        {
#if NETFRAMEWORK
            worker.Abort();
#else
            try
            {
                viewer.BeginInvoke(new Action(viewer.Close));
            }
            catch (InvalidOperationException)
            {
                // The viewer has no handle any more: it is already closing.
            }
#endif
        }

        /// <summary>
        ///     Handles the Load event of the PdfViewer control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs" /> instance containing the event data.</param>
        private void PdfViewer_Load(object sender, System.EventArgs e)
        {
            var pdfViewer = (IPdfViewer)sender;
            var pdf = false;
            pdfViewer.PdfLoadCompeted += PdfViewer_PdfLoadCompeted;
            pdfViewer.LoadPdf(pdfViewer.PdfFileName, false, ref pdf);
        }

        /// <summary>
        ///     Handles the PdfLoadCompeted event of the PdfViewer control.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="EventArgs" /> instance containing the event data.</param>
        private void PdfViewer_PdfLoadCompeted(object sender, System.EventArgs e)
        {
            var pdfViewer = (IPdfViewer)sender;
            _output = string.Join("\n", pdfViewer.PdfToText());
            pdfViewer.Close();
        }
    }
}