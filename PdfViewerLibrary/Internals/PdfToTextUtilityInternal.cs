using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Threading.Timer;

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

        private Thread _thread;
        private Timer _timer;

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

        /// <summary>
        ///     recognize file as an asynchronous operation.
        /// </summary>
        /// <param name="fileName">Name of the file.</param>
        /// <param name="timeOut">The time out.</param>
        /// <returns>Task&lt;System.String&gt;.</returns>
        private string DoRecognizeFile(string fileName, int timeOut)
        {
            var task =
                new Thread(() =>
                {
                    var thread = new Thread(() =>
                    {
                        using (var pdfViewer = PdfViewerUtility.CreateMainForm(true))
                        {
                            _thread = Thread.CurrentThread;
                            if (timeOut > 0)
                            {
                                _timer = new Timer(p => OnTimeout((Form)pdfViewer), null, TimeSpan.FromMilliseconds(timeOut), TimeSpan.FromMilliseconds(timeOut));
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
                                // The recognition is over: a timer left running would fire later on a finished thread.
                                var timer = Interlocked.Exchange(ref _timer, null);
                                if (timer != null)
                                {
                                    timer.Dispose();
                                }
                            }
                        }
                    });
                    thread.SetApartmentState(ApartmentState.STA);
                    thread.Start();
                    thread.Join();
                });
            task.Start();
            if (timeOut > 0)
            {
                task.Join();
                if (_thread == null)
                {
                    throw new TimeoutException("Timeout recognizing file");
                }
            }
            else
            {
                task.Join();
            }

            return _output;
        }

        /// <summary>
        ///     Stops a recognition that ran out of time: marks it as timed out, then aborts the worker thread
        ///     (.NET Framework) or closes the viewer (.NET Core, where <see cref="Thread.Abort()" /> is not supported).
        /// </summary>
        /// <param name="viewer">The viewer form running the recognition.</param>
        private void OnTimeout(Form viewer)
        {
            var timer = Interlocked.Exchange(ref _timer, null);
            if (timer == null)
            {
                // The recognition finished first.
                return;
            }

            timer.Dispose();
            var worker = _thread;
            _thread = null;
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