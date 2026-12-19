using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using PdfViewerLibrary.Args;
using PdfViewerLibrary.Controls;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>
    /// Filling a form on the page of a <see cref="PdfViewerControl" />, off-screen: the mouse and keyboard events are
    /// raised on the page viewer and on the floating editor as the window system would.
    /// </summary>
    public class FormFillingUiTests
    {
        private static void Raise(Control control, string method, EventArgs args)
        {
            typeof(Control).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(control, new object[] { args });
        }

        private static void Click(Control control, Point point)
        {
            Raise(control, "OnMouseDown", new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0));
            Raise(control, "OnMouseUp", new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0));
            Raise(control, "OnMouseClick", new MouseEventArgs(MouseButtons.Left, 1, point.X, point.Y, 0));
        }

        private static void Key(Control control, Keys key, Keys modifiers = Keys.None)
        {
            Raise(control, "OnKeyDown", new KeyEventArgs(key | modifiers));
        }

        private static void Move(Control control, Point point)
        {
            Raise(control, "OnMouseMove", new MouseEventArgs(MouseButtons.None, 0, point.X, point.Y, 0));
        }

        private sealed class Session
        {
            public PdfViewerControl Viewer;
            public PageViewer Page;
            public TestFiles Files;

            public FormFillController Fill => Viewer.FormFill;

            public IPdfForm Form => Viewer.Form;

            public FormFieldEditor Editor => Fill.Editor;

            public FormWidgetInfo Info(string field, int widget = 0)
            {
                var target = Form.GetField(field).Widgets[widget];
                return Fill.PageWidgets.Single(w => w.Field.FullName == field && w.UserRectangle == target.Rectangle);
            }

            public Rectangle ExpectedBounds(string field, int widget = 0)
            {
                var tester = new FormHitTester(Viewer.PdfDocument.PointUserToDev);
                return Rectangle.Round(FormHitTester.DeviceToClient(Page, tester.ToDevice(Info(field, widget))));
            }

            // The centre of a widget in the client space of the page viewer, scrolled into view.
            public Point Centre(string field, int widget = 0)
            {
                Fill.EnsureVisible(Info(field, widget));
                var bounds = ExpectedBounds(field, widget);
                return new Point(bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2);
            }

            public void ClickField(string field, int widget = 0)
            {
                Click(Page, Centre(field, widget));
                Ui.Pump();
            }

            public int Paints;

            public void Paint()
            {
                var before = Paints;
                EventHandler<PaintArgs> count = (sender, e) => Paints++;
                Page.PaintControl += count;
                // An off-screen window is not painted by Refresh; printing it paints it.
                Snapshot(Page).Dispose();

                Ui.Pump();
                Page.PaintControl -= count;
                if (Paints == before)
                {
                    throw new InvalidOperationException("The page viewer did not paint. visible=" + Page.Visible + " handle=" + Page.IsHandleCreated + " size=" + Page.Size);
                }
            }
        }

        private static void WithForm(byte[] pdf, Action<Session> test)
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                {
                    var path = files.PathFor("form.pdf");
                    File.WriteAllBytes(path, pdf);
                    var viewer = new PdfViewerControl();
                    var form = Ui.Host(viewer);
                    viewer.OpenVisible = false;
                    // The tests leave unsaved changes; closing must not show the modal unsaved-changes prompt.
                    viewer.PromptToSaveOnClose = false;
                    var result = false;
                    viewer.LoadPdf(path, true, ref result);
                    Assert.True(result);
                    Ui.Pump();
                    try
                    {
                        test(new Session { Viewer = viewer, Page = Ui.Find<PageViewer>(viewer, "pageViewControl1"), Files = files });
                    }
                    finally
                    {
                        if (!form.IsDisposed)
                        {
                            Settle(viewer);
                            form.Close();
                        }
                    }
                }
            });
        }

        private static void Settle(PdfViewerControl viewer)
        {
            var document = viewer.PdfDocument;
            if (document != null)
            {
                Ui.PumpUntil(() => !document.IsBusy);
            }

            Ui.Pump();
        }

        private static byte[] Fixture(params KeyValuePair<int, string[]>[] edits)
        {
            return TestPdfBuilder.BuildForm(objects =>
            {
                foreach (var edit in edits)
                {
                    Assert.Contains(edit.Value[0], objects[edit.Key - 1]);
                    objects[edit.Key - 1] = objects[edit.Key - 1].Replace(edit.Value[0], edit.Value[1]);
                }
            });
        }

        private static KeyValuePair<int, string[]> Replace(int objectNumber, string from, string to)
        {
            return new KeyValuePair<int, string[]>(objectNumber, new[] { from, to });
        }

        private static byte[] TwoPages()
        {
            return TestPdfBuilder.BuildForm(objects =>
            {
                objects[1] = "<< /Type /Pages /Kids [3 0 R 22 0 R] /Count 2 >>";
                objects[4] = objects[4].Replace("16 0 R] /DA", "16 0 R 23 0 R] /DA");
                objects.Add("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> >> /Annots [23 0 R] >>");
                objects.Add("<< /Type /Annot /Subtype /Widget /Rect [72 600 272 624] /F 4 /P 22 0 R /FT /Tx /T (second) /V (page two) /DA (/Helv 12 Tf 0 g) >>");
            });
        }

        // ---- the whole flow ----

        [Fact]
        public void FillingTheForm_ByMouseAndKeyboard_ThenSaving_KeepsTheValues()
        {
            WithForm(TestPdfBuilder.BuildForm(), s =>
            {
                // Click the text field: the editor opens over it with its text.
                s.ClickField("text");
                var editor = s.Editor;
                Assert.True(editor.IsOpen);
                var box = Assert.IsType<TextBox>(editor.EditControl);
                Assert.Same(s.Page, box.Parent);
                Assert.Equal(TestPdfBuilder.FormTextValue, box.Text);
                Assert.True(s.ExpectedBounds("text") == box.Bounds, "expected " + s.ExpectedBounds("text") + " actual " + box.Bounds + " scroll " + s.Page.ScrollPosition + " pb " + s.Page.PageBounds + " cv " + s.Page.CurrentView + " zoom " + s.Viewer.PdfDocument.Zoom);

                // Type and Tab: the value is committed and the check box has the focus, without an editor.
                box.Text = "typed by the user";
                Key(box, Keys.Tab);
                Ui.Pump();
                Assert.Equal("typed by the user", s.Form.GetField("text").Value);
                Assert.False(editor.IsOpen);
                Assert.Equal("check", s.Fill.FocusedWidget.Field.FullName);

                // Space toggles the check box off, then on, then off.
                Key(s.Page, Keys.Space);
                Assert.False(s.Form.GetField("check").Checked);
                Key(s.Page, Keys.Space);
                Assert.True(s.Form.GetField("check").Checked);
                Key(s.Page, Keys.Space);
                Assert.Equal("Off", s.Form.GetField("check").Value);

                // Tab to the radio buttons, the push button, then the combo box editor.
                Key(s.Page, Keys.Tab);
                Assert.Equal("radio", s.Fill.FocusedWidget.Field.FullName);
                Key(s.Page, Keys.Space);
                Assert.Equal("First", s.Form.GetField("radio").Value);
                Key(s.Page, Keys.Tab);
                Key(s.Page, Keys.Tab);
                Assert.Equal("push", s.Fill.FocusedWidget.Field.FullName);
                Key(s.Page, Keys.Tab);
                var combo = Assert.IsType<ComboBox>(editor.EditControl);
                Assert.Equal(ComboBoxStyle.DropDownList, combo.DropDownStyle);
                Assert.Equal(new[] { "one", "two", "three" }, combo.Items.Cast<PdfFormOption>().Select(o => o.DisplayText));
                Assert.Equal("two", ((PdfFormOption) combo.SelectedItem).ExportValue);
                combo.SelectedIndex = 2;
                Key(combo, Keys.Enter);
                Assert.Equal("three", s.Form.GetField("combo").Value);

                // The list box through the mouse.
                s.ClickField("list");
                var list = Assert.IsType<ListBox>(editor.EditControl);
                Assert.Equal(SelectionMode.One, list.SelectionMode);
                list.ClearSelected();
                list.SetSelected(2, true);
                Key(list, Keys.Enter);
                Assert.Equal("blue", s.Form.GetField("list").Value);

                // Save, reload, check.
                var saved = s.Files.PathFor("saved.pdf");
                s.Viewer.Form.Save(saved, null);
                var reloaded = TestFiles.Open(saved);
                try
                {
                    var form = ((IPdfFormDocument) reloaded).Form;
                    Assert.Equal("typed by the user", form.GetField("text").Value);
                    Assert.Equal("Off", form.GetField("check").Value);
                    Assert.Equal("First", form.GetField("radio").Value);
                    Assert.Equal("three", form.GetField("combo").Value);
                    Assert.Equal("blue", form.GetField("list").Value);
                }
                finally
                {
                    reloaded.Dispose();
                }
            });
        }

        [Fact]
        public void ACommittedValue_ShowsOnThePage()
        {
            WithForm(TestPdfBuilder.BuildForm(), s =>
            {
                s.ClickField("text");
                var box = (TextBox) s.Editor.EditControl;
                box.Text = "visible";
                Key(box, Keys.Enter);
                Settle(s.Viewer);

                Assert.False(s.Editor.IsOpen);
                Assert.Equal("visible", s.Form.GetField("text").Value);
                Assert.True(s.Form.IsModified);
                Assert.Equal(s.Viewer.PdfDocument.CurrentPage, ((PdfViewerLibrary.Wrapping.Managed.PdfWrapper) s.Viewer.PdfDocument).RenderedPageNumber);
            });
        }

        // ---- editors ----

        [Fact]
        public void Escape_CancelsTheEdit_AndKeepsTheOldValue()
        {
            WithForm(TestPdfBuilder.BuildForm(), s =>
            {
                s.ClickField("text");
                var box = (TextBox) s.Editor.EditControl;
                box.Text = "discarded";

                Key(box, Keys.Escape);

                Assert.False(s.Editor.IsOpen);
                Assert.Equal(TestPdfBuilder.FormTextValue, s.Form.GetField("text").Value);
                Assert.False(s.Form.IsModified);
            });
        }

        [Fact]
        public void LosingTheFocus_CommitsTheEdit()
        {
            WithForm(TestPdfBuilder.BuildForm(), s =>
            {
                s.ClickField("text");
                var box = (TextBox) s.Editor.EditControl;
                box.Text = "on focus loss";

                Raise(box, "OnLostFocus", EventArgs.Empty);

                Assert.False(s.Editor.IsOpen);
                Assert.Equal("on focus loss", s.Form.GetField("text").Value);
            });
        }

        [Fact]
        public void ClickingElsewhereOnThePage_CommitsAndClosesTheEditor()
        {
            WithForm(TestPdfBuilder.BuildForm(), s =>
            {
                s.ClickField("text");
                ((TextBox) s.Editor.EditControl).Text = "elsewhere";

                Click(s.Page, new Point(s.Page.Width - 30, s.Page.Height - 30));

                Assert.False(s.Editor.IsOpen);
                Assert.Equal("elsewhere", s.Form.GetField("text").Value);
            });
        }

        [Fact]
        public void AMultilineTextField_GetsAMultilineTextBox_WhichEnterDoesNotCommit()
        {
            // Multiline is bit 13 of the field flags.
            WithForm(Fixture(Replace(8, "/FT /Tx", "/FT /Tx /Ff 4096 /MaxLen 40")), s =>
            {
                s.ClickField("text");
                var box = (TextBox) s.Editor.EditControl;
                Assert.True(box.Multiline);
#if !GTK
                Assert.True(box.AcceptsReturn);
#endif
                Assert.Equal(40, box.MaxLength);
                box.Text = "line one\r\nline two";
                Key(box, Keys.Enter);
                Assert.True(s.Editor.IsOpen);
                Key(box, Keys.Enter, Keys.Control);
                Assert.False(s.Editor.IsOpen);
                Assert.Equal("line one\nline two", s.Form.GetField("text").Value);
            });
        }

        // What the control shows on screen.
        private static Bitmap Snapshot(Control control)
        {
#if GTK
            return Ui.Capture(control);
#else
            var bitmap = new Bitmap(control.Width, control.Height);
            control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
            return bitmap;
#endif
        }

        // The cursor the control shows; the GTK layer reports null for the default one.
        private static Cursor CursorOf(Control control)
        {
#if GTK
            return control.Cursor ?? Cursors.Default;
#else
            return control.Cursor;
#endif
        }

        // The layer's SelectedIndices getter recurses while an item is selected, so ask each row.
        private static int[] SelectedIndexes(ListBox list)
        {
            return Enumerable.Range(0, list.Items.Count).Where(list.GetSelected).ToArray();
        }

        private static bool IsPassword(TextBox box)
        {
#if GTK
            return box.PasswordChar != '\0';
#else
            return box.UseSystemPasswordChar;
#endif
        }

        [Fact]
        public void APasswordField_UsesThePasswordChar()
        {
            // Password is bit 14.
            WithForm(Fixture(Replace(8, "/FT /Tx", "/FT /Tx /Ff 8192")), s =>
            {
                s.ClickField("text");
                var box = (TextBox) s.Editor.EditControl;
                Assert.True(IsPassword(box));
                Assert.False(box.Multiline);
            });
        }

        [Fact]
        public void ACombField_IsEditedAsPlainTextWithItsMaxLength()
        {
            // Comb is bit 25.
            WithForm(Fixture(Replace(8, "/FT /Tx", "/FT /Tx /Ff 16777216 /MaxLen 10")), s =>
            {
                s.ClickField("text");
                var box = (TextBox) s.Editor.EditControl;
                Assert.False(box.Multiline);
                Assert.False(IsPassword(box));
                Assert.Equal(10, box.MaxLength);
            });
        }

        [Fact]
        public void AnEditableCombo_AcceptsTypedText()
        {
            // Combo (bit 18) + Edit (bit 19).
            WithForm(Fixture(Replace(14, "/Ff 131072", "/Ff 393216")), s =>
            {
                s.ClickField("combo");
                var combo = (ComboBox) s.Editor.EditControl;
                Assert.Equal(ComboBoxStyle.DropDown, combo.DropDownStyle);
                combo.Text = "typed value";
                Key(combo, Keys.Enter);
                Assert.Equal("typed value", s.Form.GetField("combo").Value);
            });
        }

        [Fact]
        public void AMultiSelectListBox_PicksSeveralValues()
        {
            // MultiSelect is bit 22.
            WithForm(Fixture(Replace(15, "/FT /Ch", "/FT /Ch /Ff 2097152")), s =>
            {
                s.ClickField("list");
                var list = (ListBox) s.Editor.EditControl;
                Assert.Equal(SelectionMode.MultiExtended, list.SelectionMode);
                Assert.Equal(new[] { 1 }, SelectedIndexes(list));
                list.ClearSelected();
                list.SetSelected(0, true);
                list.SetSelected(2, true);
                Key(list, Keys.Enter);

                Assert.Equal(new[] { "red", "blue" }, s.Form.GetField("list").Values);
                var saved = s.Files.PathFor("multi.pdf");
                s.Viewer.Form.Save(saved, null);
                var reloaded = TestFiles.Open(saved);
                try
                {
                    Assert.Equal(new[] { "red", "blue" }, ((IPdfFormDocument) reloaded).Form.GetField("list").Values);
                }
                finally
                {
                    reloaded.Dispose();
                }
            });
        }

        [Fact]
        public void AValueTheFormApiRefuses_CancelsTheEditAndKeepsTheOldValue()
        {
            WithForm(Fixture(Replace(8, "/FT /Tx", "/FT /Tx /MaxLen 12")), s =>
            {
                s.ClickField("text");
                var box = (TextBox) s.Editor.EditControl;
#if GTK
                // The GTK entry truncates the text it is given to MaxLength; WinForms keeps it and only limits typing.
                box.MaxLength = 0;
#endif
                box.Text = "far too long for the field";

                Key(box, Keys.Enter);

                Assert.False(s.Editor.IsOpen);
                Assert.Equal(TestPdfBuilder.FormTextValue, s.Form.GetField("text").Value);
                Assert.False(s.Form.IsModified);
            });
        }

        // ---- what never opens an editor ----

        [Fact]
        public void ReadOnlyFieldsPushButtonsAndSignaturesNeverOpenAnEditor()
        {
            WithForm(Fixture(Replace(8, "/FT /Tx", "/FT /Tx /Ff 1"), Replace(14, "/Ff 131072", "/Ff 131073")), s =>
            {
                foreach (var field in new[] { "text", "combo", "push", "signature" })
                {
                    s.ClickField(field);
                    Assert.False(s.Editor.IsOpen);
                    Assert.False(s.Form.IsModified);
                }

                Assert.Equal(TestPdfBuilder.FormTextValue, s.Form.GetField("text").Value);
            });
        }

        [Fact]
        public void HiddenWidgets_AreNotHit()
        {
            // Annotation flags 2 (Hidden).
            var pdf = TestPdfBuilder.BuildForm(objects => objects[7] = objects[7].Replace("/F 4", "/F 2"));
            WithForm(pdf, s =>
            {
                var bounds = s.ExpectedBounds("text");
                var inside = new Point(bounds.Left + 5, bounds.Top + 5);

                Assert.Null(s.Fill.HitTest(inside));
                Click(s.Page, inside);
                Assert.False(s.Editor.IsOpen);
            });
        }

        [Fact]
        public void WithFormFillingDisabled_NothingHappens()
        {
            WithForm(TestPdfBuilder.BuildForm(), s =>
            {
                Assert.True(s.Viewer.FormFillingEnabled);
                s.Viewer.FormFillingEnabled = false;
                var point = s.Centre("text");

                Click(s.Page, point);
                Assert.False(s.Editor.IsOpen);
                Assert.False(s.Fill.UpdateCursor(point));

                s.Viewer.FormFillingEnabled = true;
                point = s.Centre("text");
                Click(s.Page, point);
                Assert.True(s.Editor.IsOpen);
                s.Viewer.FormFillingEnabled = false;
                Assert.False(s.Editor.IsOpen);
            });
        }

        // ---- buttons ----

        [Fact]
        public void ClickingACheckBox_TogglesIt()
        {
            WithForm(TestPdfBuilder.BuildForm(), s =>
            {
                var changes = new List<PdfFormFieldChangedArgs>();
                s.Form.FieldChanged += (sender, e) => changes.Add(e);
                Assert.True(s.Form.GetField("check").Checked);

                s.ClickField("check");
                Assert.False(s.Form.GetField("check").Checked);
                Assert.Equal("Off", s.Form.GetField("check").Value);

                s.ClickField("check");
                Assert.True(s.Form.GetField("check").Checked);
                Assert.Equal("Yes", s.Form.GetField("check").Value);
                Assert.Equal(2, changes.Count);
                Assert.False(s.Editor.IsOpen);
            });
        }

        [Fact]
        public void ClickingARadioButton_SelectsIt_AndTheSelectedOneStaysOnWhenSwitchingOffIsForbidden()
        {
            WithForm(TestPdfBuilder.BuildForm(), s =>
            {
                Assert.Equal("Second", s.Form.GetField("radio").Value);

                s.ClickField("radio", 0);
                Assert.Equal("First", s.Form.GetField("radio").Value);

                s.ClickField("radio", 0);
                Assert.Equal("First", s.Form.GetField("radio").Value);
            });
        }

        [Fact]
        public void ClickingTheSelectedRadioButton_SwitchesItOffWhenTheFieldAllowsIt()
        {
            // Radio (bit 16) without NoToggleToOff (bit 15).
            WithForm(Fixture(Replace(10, "/Ff 49152", "/Ff 32768")), s =>
            {
                s.ClickField("radio", 1);
                Assert.Equal("Off", s.Form.GetField("radio").Value);

                s.ClickField("radio", 1);
                Assert.Equal("Second", s.Form.GetField("radio").Value);
            });
        }

        [Fact]
        public void ClickingAPushButton_ActivatesItsAction()
        {
            var pdf = Fixture(Replace(13, "/FT /Btn /Ff 65536 /T (push)", "/FT /Btn /Ff 65536 /T (push) /A << /S /SubmitForm /F (http://example.test/submit) /Fields [(check)] /Flags 4 >>"));
            WithForm(pdf, s =>
            {
                var requests = new List<PdfFormSubmitArgs>();
                s.Form.SubmitRequested += (sender, e) => requests.Add(e);

                s.ClickField("push");

                var request = Assert.Single(requests);
                Assert.Equal("http://example.test/submit", request.Url);
                Assert.Equal("Yes", request.Fields["check"]);
                Assert.False(s.Editor.IsOpen);
            });
        }

        // ---- Tab order ----

        [Fact]
        public void ShiftTab_MovesBackwards_AndSkipsReadOnlyAndHiddenWidgets()
        {
            // The combo box is read-only and the list box hidden.
            var pdf = TestPdfBuilder.BuildForm(objects =>
            {
                objects[13] = objects[13].Replace("/Ff 131072", "/Ff 131073");
                objects[14] = objects[14].Replace("/F 4", "/F 2");
            });
            WithForm(pdf, s =>
            {
                s.ClickField("push");
                Assert.Equal("push", s.Fill.FocusedWidget.Field.FullName);

                // Forward: the combo box and the list box are skipped and the signature is no stop: the end.
                Assert.False(s.Fill.MoveFocus(false));

                Assert.True(s.Fill.MoveFocus(true));
                Assert.Equal("radio", s.Fill.FocusedWidget.Field.FullName);
                Assert.True(s.Fill.MoveFocus(true));
                Assert.True(s.Fill.MoveFocus(true));
                Assert.Equal("check", s.Fill.FocusedWidget.Field.FullName);
                Assert.True(s.Fill.MoveFocus(true));
                Assert.True(s.Editor.IsOpen);
                Assert.Equal("text", s.Editor.Widget.Field.FullName);
                Assert.False(s.Fill.MoveFocus(true));
            });
        }

        [Fact]
        public void ClickingAField_OfAScrolledPage_KeepsTheScrollPosition_AndTheEditorInView()
        {
            WithForm(TestPdfBuilder.BuildForm(), s =>
            {
                // Zoom in so that the page is larger than the view, then scroll the list box into view.
                var zoomIn = (ToolStripButton) Ui.FindItem(s.Viewer.ToolStrip, "toolStripButton1");
                for (var i = 0; i < 3; i++)
                {
                    zoomIn.PerformClick();
                    Settle(s.Viewer);
                }

                s.Paint();
                var point = s.Centre("list");
                s.Paint();
                point = s.Centre("list");
                var before = s.Page.ScrollPosition;
                Assert.NotEqual(Point.Empty, before);

                Click(s.Page, point);
                Ui.Pump();

                Assert.Equal(before, s.Page.ScrollPosition);
                Assert.True(s.Editor.IsOpen);
                Assert.Equal("list", s.Editor.Widget.Field.FullName);
                Assert.True(s.Page.ViewBounds.Contains(s.Editor.EditControl.Bounds), s.Editor.EditControl.Bounds + " is not in " + s.Page.ViewBounds);
            });
        }

        [Fact]
        public void Tab_LeavesTheControl_AtEitherEndOfTheTabOrder()
        {
            WithForm(TestPdfBuilder.BuildForm(), s =>
            {
                Func<bool, bool> isInputKey = shift =>
                {
                    var args = new PreviewKeyDownEventArgs(shift ? Keys.Tab | Keys.Shift : Keys.Tab);
                    Raise(s.Page, "OnPreviewKeyDown", args);
                    return args.IsInputKey;
                };

                // Nothing focused: Tab goes to the first widget, Shift+Tab to the last one.
                Assert.True(isInputKey(false));
                Assert.True(isInputKey(true));

                // On the last widget Tab leaves the control; Shift+Tab still moves back.
                for (var i = 0; i < 20 && s.Fill.MoveFocus(false); i++)
                {
                }

                s.Editor.Cancel();
                Assert.NotNull(s.Fill.FocusedWidget);
                Assert.False(isInputKey(false));
                Assert.True(isInputKey(true));

                // On the first widget Shift+Tab leaves it.
                for (var i = 0; i < 20 && s.Fill.MoveFocus(true); i++)
                {
                }

                s.Editor.Cancel();
                Assert.False(isInputKey(true));
                Assert.True(isInputKey(false));
            });
        }

        [Fact]
        public void TheCursor_IsResetWhenThePointerLeaves_AndWhenTheEditorCloses()
        {
            WithForm(TestPdfBuilder.BuildForm(), s =>
            {
                var point = s.Centre("text");
                Move(s.Page, point);
                Assert.Same(Cursors.IBeam, CursorOf(s.Page));
                Raise(s.Page, "OnMouseLeave", EventArgs.Empty);
                Assert.Same(Cursors.Default, CursorOf(s.Page));
                Assert.Null(s.Fill.TipText);

                Move(s.Page, point);
                Click(s.Page, point);
                Ui.Pump();
                Assert.True(s.Editor.IsOpen);
                s.Editor.Cancel();
                Assert.Same(Cursors.Default, CursorOf(s.Page));
            });
        }

        [Fact]
        public void TheClosedEditor_IsDisposedLater_AndByDisposeWhenTheHostIsGone()
        {
            WithForm(TestPdfBuilder.BuildForm(), s =>
            {
                s.ClickField("text");
                var box = s.Editor.EditControl;
                s.Editor.Cancel();
                Assert.Equal(1, s.Editor.PendingCount);
                Assert.False(box.IsDisposed);
                Ui.Pump();
                Assert.Equal(0, s.Editor.PendingCount);
                Assert.True(box.IsDisposed);

                // Disposing the editor right after a close does not wait for the message loop.
                s.ClickField("text");
                var second = s.Editor.EditControl;
                s.Editor.Cancel();
                Assert.Equal(1, s.Editor.PendingCount);
                s.Editor.Dispose();
                Assert.Equal(0, s.Editor.PendingCount);
                Assert.True(second.IsDisposed);
            });
        }

        [Fact]
        public void Tab_ContinuesOnTheNextPage_AndScrollsTheWidgetIntoView()
        {
            WithForm(TwoPages(), s =>
            {
                s.ClickField("list");
                Assert.True(s.Editor.IsOpen);
                Key(s.Editor.EditControl, Keys.Tab);
                Ui.Pump();

                Assert.Equal(2, s.Viewer.PdfDocument.CurrentPage);
                Assert.True(s.Editor.IsOpen);
                Assert.Equal("second", s.Editor.Widget.Field.FullName);
                var box = s.Editor.EditControl;
                Assert.True(s.Page.ViewBounds.Contains(box.Bounds), box.Bounds + " is not in " + s.Page.ViewBounds);
                Assert.Equal("page two", box.Text);

                // Shift+Tab goes back to the last widget of the first page: the list box.
                Key(box, Keys.Tab, Keys.Shift);
                Ui.Pump();
                Assert.Equal(1, s.Viewer.PdfDocument.CurrentPage);
                Assert.Equal("list", s.Editor.Widget.Field.FullName);
            });
        }

        [Fact]
        public void TabOrderByRows_FollowsTheDisplayedRows()
        {
            // /Tabs /R: the first stop is the topmost widget, although /Annots starts with the check box.
            var pdf = TestPdfBuilder.BuildForm(objects =>
            {
                objects[2] = objects[2].Replace("/Type /Page ", "/Type /Page /Tabs /R ").Replace("/Annots [8 0 R 9 0 R", "/Annots [9 0 R 8 0 R");
            });
            WithForm(pdf, s =>
            {
                Assert.True(s.Fill.MoveFocus(false));
                Assert.Equal("text", s.Editor.Widget.Field.FullName);
            });
        }

        // ---- following the view ----

        [Fact]
        public void TheEditor_FollowsScrollingAndZoom_AndClosesOnPageChange()
        {
            WithForm(TwoPages(), s =>
            {
                s.ClickField("text");
                var box = s.Editor.EditControl;
                var before = box.Bounds;
                s.Paint();
                Assert.Equal(before, box.Bounds);

                // Scrolling moves it with the page.
                var scroll = s.Page.ScrollPosition;
                s.Page.ScrollPosition = new Point(scroll.X, scroll.Y + 10);
                s.Paint();
                Assert.True(s.Editor.IsOpen);
                Assert.True(s.ExpectedBounds("text") == box.Bounds, "expected " + s.ExpectedBounds("text") + " actual " + box.Bounds + " scroll " + s.Page.ScrollPosition + " pb " + s.Page.PageBounds + " cv " + s.Page.CurrentView + " zoom " + s.Viewer.PdfDocument.Zoom);

                // Zooming resizes it.
                var zoomIn = (ToolStripButton) Ui.FindItem(s.Viewer.ToolStrip, "toolStripButton1");
                zoomIn.PerformClick();
                Settle(s.Viewer);
                s.Paint();
                Assert.True(s.Editor.IsOpen);
                Assert.True(box.Width > before.Width, box.Width + " <= " + before.Width);
                Assert.True(s.ExpectedBounds("text") == box.Bounds, "expected " + s.ExpectedBounds("text") + " actual " + box.Bounds + " scroll " + s.Page.ScrollPosition + " pb " + s.Page.PageBounds + " cv " + s.Page.CurrentView + " zoom " + s.Viewer.PdfDocument.Zoom);

                // A typed value is committed when the page changes; the editor goes.
                ((TextBox) box).Text = "kept";
                s.Viewer.PdfDocument.CurrentPage = 2;
                s.Paint();
                Assert.False(s.Editor.IsOpen);
                Assert.Equal("kept", s.Form.GetField("text").Value);
            });
        }

        [Fact]
        public void TheEditor_IsCancelledWhenAnotherDocumentIsLoaded()
        {
            WithForm(TestPdfBuilder.BuildForm(), s =>
            {
                s.ClickField("text");
                ((TextBox) s.Editor.EditControl).Text = "lost";

                var other = s.Files.PathFor("other.pdf");
                File.WriteAllBytes(other, TestPdfBuilder.BuildForm());
                var result = false;
                s.Viewer.LoadPdf(other, true, ref result);
                Assert.True(result);
                s.Paint();

                Assert.False(s.Editor.IsOpen);
                Assert.Equal(TestPdfBuilder.FormTextValue, s.Viewer.Form.GetField("text").Value);
                Assert.False(s.Viewer.Form.IsModified);
            });
        }

        [Fact]
        public void OnARotatedPage_TheEditorIsSizedToTheRotatedWidget()
        {
            var pdf = TestPdfBuilder.BuildForm(objects => objects[2] = objects[2].Replace("/Type /Page ", "/Type /Page /Rotate 90 "));
            WithForm(pdf, s =>
            {
                s.ClickField("text");

                Assert.True(s.Editor.IsOpen);
                var box = s.Editor.EditControl;
                Assert.True(box.Height > box.Width * 4, box.Size.ToString());
                Assert.True(s.ExpectedBounds("text") == box.Bounds, "expected " + s.ExpectedBounds("text") + " actual " + box.Bounds + " scroll " + s.Page.ScrollPosition + " pb " + s.Page.PageBounds + " cv " + s.Page.CurrentView + " zoom " + s.Viewer.PdfDocument.Zoom);
            });
        }

        // ---- cursor, tool tip, highlight ----

        [Fact]
        public void TheCursorAndTheToolTip_FollowTheWidgetUnderThePointer()
        {
            var pdf = Fixture(Replace(8, "/FT /Tx", "/FT /Tx /TU (Your name)"));
            WithForm(pdf, s =>
            {
                Move(s.Page, s.Centre("text"));
                Assert.Same(Cursors.IBeam, CursorOf(s.Page));
                Assert.Equal("Your name", s.Fill.TipText);

                Move(s.Page, s.Centre("check"));
                Assert.Same(Cursors.Hand, CursorOf(s.Page));
                Assert.Null(s.Fill.TipText);

                Move(s.Page, s.Centre("combo"));
                Assert.Same(Cursors.IBeam, CursorOf(s.Page));

                Move(s.Page, s.Centre("signature"));
                Assert.Same(Cursors.Default, CursorOf(s.Page));

                Move(s.Page, s.Centre("push"));
                Assert.Same(Cursors.Hand, CursorOf(s.Page));

                Move(s.Page, new Point(s.Page.Width - 30, s.Page.Height - 30));
                Assert.Same(Cursors.Default, CursorOf(s.Page));
            });
        }

        [Fact]
        public void ReadOnlyFields_ShowNoFieldCursor()
        {
            WithForm(Fixture(Replace(8, "/FT /Tx", "/FT /Tx /Ff 1")), s =>
            {
                Move(s.Page, s.Centre("text"));
                Assert.Same(Cursors.Default, CursorOf(s.Page));
            });
        }

        [Fact]
        public void HighlightFormFields_IsOnByDefault_AndTintsOnlyTheFillableWidgets()
        {
            WithForm(TestPdfBuilder.BuildForm(), s =>
            {
                Assert.True(s.Viewer.HighlightFormFields);
                s.Paint();
                var tinted = Pixel(s, "list", 190, 35);
                var pushTinted = Pixel(s, "push", 10, 10);
                var signatureTinted = Pixel(s, "signature", 10, 10);

                s.Viewer.HighlightFormFields = false;
                s.Paint();

                var plain = Pixel(s, "list", 190, 35);
                Assert.NotEqual(plain, tinted);
                Assert.True(tinted.B > tinted.R, tinted.ToString());
                // Push buttons and signatures are not fillable.
                Assert.Equal(pushTinted, Pixel(s, "push", 10, 10));
                Assert.Equal(signatureTinted, Pixel(s, "signature", 10, 10));

                s.Viewer.HighlightFormFields = true;
                s.Paint();
                Assert.Equal(tinted, Pixel(s, "list", 190, 35));
            });
        }

        [Fact]
        public void HighlightFieldsButton_IsShownForAForm_AndSwitchesTheHighlight()
        {
            WithForm(TestPdfBuilder.BuildForm(), s =>
            {
                var button = s.Viewer.HighlightFieldsButton;
                Assert.True(button.Visible);
                Assert.True(button.Checked);
                Assert.False(string.IsNullOrEmpty(button.Text));

                button.PerformClick();
                Assert.False(button.Checked);
                Assert.False(s.Viewer.HighlightFormFields);

                button.PerformClick();
                Assert.True(button.Checked);
                Assert.True(s.Viewer.HighlightFormFields);

                // Setting the property in code keeps the button in step.
                s.Viewer.HighlightFormFields = false;
                Assert.False(button.Checked);
            });
        }

        [Fact]
        public void HighlightFieldsButton_IsHiddenForADocumentWithoutAForm()
        {
            WithForm(TestPdfBuilder.Build(), s =>
            {
                Assert.False(s.Viewer.Form.HasForm);
                Assert.False(s.Viewer.HighlightFieldsButton.Visible);
            });
        }

        // The colour of the page viewer at an offset (in points) from the top-left of a widget.
        private static Color Pixel(Session s, string field, int dx, int dy)
        {
            s.Fill.EnsureVisible(s.Info(field));
            var rectangle = s.ExpectedBounds(field);
            var scale = (float) (s.Viewer.PdfDocument.Zoom / 72);
            using (var bitmap = Snapshot(s.Page))
            {
                return bitmap.GetPixel(rectangle.X + (int) Math.Min(dx * scale, rectangle.Width - 2), rectangle.Y + (int) Math.Min(dy * scale, rectangle.Height - 2));
            }
        }
    }
}
