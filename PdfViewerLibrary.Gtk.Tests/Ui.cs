using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Gtk.Windows.Forms.Automation;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// The GTK counterpart of the <c>Ui</c> helper of PdfViewerLibrary.Test, with the same members, so that the UI tests
    /// are shared. The test framework already runs every test on the one thread GTK needs, so there is no thread of
    /// its own: <see cref="Run" /> runs the action in place, and the pump is the Gtk.Windows.Forms main loop.
    /// </summary>
    internal static class Ui
    {
        private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

        public static void Run(Action action)
        {
            UiAutomation.Initialize();
            var open = new HashSet<Form>(Application.OpenForms.Cast<Form>());
            try
            {
                action();
            }
            finally
            {
                foreach (var form in Application.OpenForms.Cast<Form>().Where(f => !open.Contains(f)).ToList())
                {
                    form.Dispose();
                }
            }
        }

        public static Form Host(Control control, Size? clientSize = null)
        {
            var form = new Form
            {
                StartPosition = FormStartPosition.Manual,
                ShowInTaskbar = false,
                ClientSize = clientSize ?? new Size(800, 600)
            };
            control.Dock = DockStyle.Fill;
            form.Controls.Add(control);
            form.Show();
            Pump();
            return form;
        }

        public static void ShowOffScreen(Form form)
        {
            form.StartPosition = FormStartPosition.Manual;
            form.ShowInTaskbar = false;
            form.Show();
            Pump();
        }

        public static void Pump()
        {
            UiAutomation.Pump();
        }

        public static void PumpUntil(Func<bool> condition, TimeSpan? timeout = null)
        {
            UiAutomation.WaitUntil(condition, timeout ?? DefaultTimeout, "the UI condition");
        }

        public static T Find<T>(Control root, string name) where T : Control
        {
            var found = root.Controls.Find(name, true).OfType<T>().FirstOrDefault();
            if (found == null)
            {
                throw new InvalidOperationException($"Control '{name}' of type {typeof(T).Name} not found.");
            }

            return found;
        }

        public static ToolStripItem FindItem(ToolStrip toolStrip, string name)
        {
            var found = toolStrip.Items.Find(name, true).FirstOrDefault();
            if (found == null)
            {
                throw new InvalidOperationException($"Tool strip item '{name}' not found.");
            }

            return found;
        }

        /// <summary>Renders what the control shows on screen (the GTK equivalent of <c>DrawToBitmap</c>).</summary>
        public static Bitmap Capture(Control control)
        {
            WaitForAllocation(control);
            return UiCapture.Capture(control);
        }

        /// <summary>Pumps until the widget of the control has a size (the first window of a process can take a few frames).</summary>
        public static void WaitForAllocation(Control control)
        {
            Pump();
            if (control.GtkControl is Gtk.Widget widget)
            {
                // The same test UiCapture applies to the widget.
                PumpUntil(() => widget.Width > 0 && widget.Height > 0);
            }
        }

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
