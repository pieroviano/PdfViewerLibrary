using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Helpers to drive WinForms controls from tests: an STA thread, an off-screen host form,
    /// message pumping and automation of modal dialogs.
    /// </summary>
    internal static class Ui
    {
        private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

        /// <summary>
        /// Runs <paramref name="action" /> on a new STA thread, as WinForms requires, and rethrows its failure.
        /// </summary>
        public static void Run(Action action)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                // Without a handler, an exception inside a message loop opens the WinForms error dialog.
                ThreadExceptionEventHandler onThreadException = (s, e) => failure = failure ?? e.Exception;
                Application.ThreadException += onThreadException;
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    failure = failure ?? ex;
                }
                finally
                {
                    Application.ThreadException -= onThreadException;
                    foreach (var form in Application.OpenForms.Cast<Form>().Where(f => !f.InvokeRequired).ToList())
                    {
                        form.Dispose();
                    }
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            if (!thread.Join(TimeSpan.FromMinutes(2)))
            {
                throw new TimeoutException("The UI test did not finish.");
            }

            if (failure != null)
            {
                ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }

        /// <summary>
        /// Creates and shows an off-screen form hosting <paramref name="control" />.
        /// </summary>
        public static Form Host(Control control, Size? clientSize = null)
        {
            var form = new Form
            {
                StartPosition = FormStartPosition.Manual,
                Location = new Point(-20000, -20000),
                ShowInTaskbar = false,
                ClientSize = clientSize ?? new Size(800, 600)
            };
            control.Dock = DockStyle.Fill;
            form.Controls.Add(control);
            form.Show();
            Pump();
            return form;
        }

        /// <summary>
        /// Shows a form off-screen.
        /// </summary>
        public static void ShowOffScreen(Form form)
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-20000, -20000);
            form.ShowInTaskbar = false;
            form.Show();
            Pump();
        }

        /// <summary>
        /// Processes the pending window messages.
        /// </summary>
        public static void Pump()
        {
            Application.DoEvents();
        }

        /// <summary>
        /// Pumps messages until <paramref name="condition" /> holds; fails after the timeout.
        /// </summary>
        public static void PumpUntil(Func<bool> condition, TimeSpan? timeout = null)
        {
            var watch = Stopwatch.StartNew();
            while (!condition())
            {
                if (watch.Elapsed > (timeout ?? DefaultTimeout))
                {
                    throw new TimeoutException("The UI condition was not met in time.");
                }

                Application.DoEvents();
                Thread.Sleep(10);
            }
        }

        /// <summary>
        /// Finds a child control by name, at any depth.
        /// </summary>
        public static T Find<T>(Control root, string name) where T : Control
        {
            var found = root.Controls.Find(name, true).OfType<T>().FirstOrDefault();
            if (found == null)
            {
                throw new InvalidOperationException($"Control '{name}' of type {typeof(T).Name} not found.");
            }

            return found;
        }

        /// <summary>
        /// Finds a tool strip item by name, at any depth.
        /// </summary>
        public static ToolStripItem FindItem(ToolStrip toolStrip, string name)
        {
            var found = toolStrip.Items.Find(name, true).FirstOrDefault();
            if (found == null)
            {
                throw new InvalidOperationException($"Tool strip item '{name}' not found.");
            }

            return found;
        }

        /// <summary>
        /// Handles the next modal form of type <typeparamref name="T" /> once it is shown, then
        /// closes it if <paramref name="handler" /> left it open. Call before the action that shows it.
        /// </summary>
        /// <returns>A function telling whether the dialog was seen.</returns>
        public static Func<bool> WhenShown<T>(Action<T> handler) where T : Form
        {
            var seen = false;
            var timer = new System.Windows.Forms.Timer { Interval = 20 };
            var watch = Stopwatch.StartNew();
            timer.Tick += (s, e) =>
            {
                var dialog = Application.OpenForms.OfType<T>().FirstOrDefault(f => f.Visible);
                if (dialog == null)
                {
                    if (watch.Elapsed > DefaultTimeout)
                    {
                        timer.Dispose();
                    }

                    return;
                }

                timer.Dispose();
                seen = true;
                handler(dialog);
                if (!dialog.IsDisposed && dialog.Visible && dialog.DialogResult == DialogResult.None)
                {
                    dialog.Close();
                }
            };
            timer.Start();
            return () => seen;
        }
    }
}
