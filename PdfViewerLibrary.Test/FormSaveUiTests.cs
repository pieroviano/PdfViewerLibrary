using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using PdfViewerLibrary.Controls;
using PdfViewerLibrary.Forms;
using Xunit;

namespace PdfViewerLibrary.Test
{
    /// <summary>The Save UI of the form support: toolbar buttons, Save/Save As API, dirty marker and unsaved-changes prompts.</summary>
    public class FormSaveUiTests
    {
        private const string Changed = "Changed by the test";

        /// <summary>Answers the questions from code and records them.</summary>
        private sealed class FakeInteraction : PdfFormSaveInteraction
        {
            public DialogResult Confirm = DialogResult.Cancel;
            public string FileName;
            public PdfFormSaveOptions Options = new PdfFormSaveOptions();
            public int Confirms;
            public int FileNameAsks;
            public int OptionAsks;
            public readonly List<Exception> Errors = new List<Exception>();

            public override DialogResult ConfirmUnsavedChanges(IWin32Window owner)
            {
                Confirms++;
                return Confirm;
            }

            public override string ChooseFileName(IWin32Window owner, string initialDirectory, string suggestedFileName)
            {
                FileNameAsks++;
                return FileName;
            }

            public override PdfFormSaveOptions ChooseOptions(IWin32Window owner)
            {
                OptionAsks++;
                return Options;
            }

            public override void ShowError(IWin32Window owner, string fileName, Exception error)
            {
                Errors.Add(error);
            }
        }

        private static PdfViewerControl NewViewer(out Form form, FakeInteraction interaction)
        {
            var viewer = new PdfViewerControl();
            form = Ui.Host(viewer);
            viewer.OpenVisible = false;
            viewer.FormSaveInteraction = interaction;
            return viewer;
        }

        // Makes saving to the file fail; the returned action undoes it. The read-only attribute is enough on Windows. Elsewhere the
        // save replaces the file by renaming a temporary one, which a read-only file does not stop: the folder is made unwritable.
        private static Action BlockWrites(string path)
        {
#if GTK
            if (!OperatingSystem.IsWindows())
            {
                var folder = Path.GetDirectoryName(path);
                var mode = File.GetUnixFileMode(folder);
                File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
                return () => File.SetUnixFileMode(folder, mode);
            }
#endif
            File.SetAttributes(path, FileAttributes.ReadOnly);
            return () => File.SetAttributes(path, FileAttributes.Normal);
        }

        private static string WriteForm(TestFiles files, string name)
        {
            var path = files.PathFor(name);
            File.WriteAllBytes(path, TestPdfBuilder.BuildForm());
            return path;
        }

        private static void Load(PdfViewerControl viewer, string path)
        {
            var result = false;
            viewer.LoadPdf(path, true, ref result);
            Assert.True(result);
            Ui.Pump();
        }

        // Native render and thumbnail threads call back into the control: let them finish before the test ends.
        private static void Settle(PdfViewerControl viewer)
        {
            var document = viewer.PdfDocument;
            if (document == null)
            {
                return;
            }

            var last = DateTime.UtcNow;
            EventHandler onRender = (s, e) => last = DateTime.UtcNow;
            EventHandler<Args.RenderNotifyFinishedArgs> onNotify = (s, e) => last = DateTime.UtcNow;
            document.RenderFinished += onRender;
            document.RenderNotifyFinished += onNotify;
            try
            {
                Ui.PumpUntil(() => !document.IsBusy && DateTime.UtcNow - last > TimeSpan.FromMilliseconds(500));
            }
            finally
            {
                document.RenderFinished -= onRender;
                document.RenderNotifyFinished -= onNotify;
            }
        }

        private static void Finish(PdfViewerControl viewer, Form form, FakeInteraction interaction)
        {
            if (form.IsDisposed)
            {
                return;
            }

            Settle(viewer);
            interaction.Confirm = DialogResult.No;
            form.Close();
        }

        private static void Run(Action<PdfViewerControl, Form, FakeInteraction, TestFiles> test)
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                {
                    var interaction = new FakeInteraction();
                    var viewer = NewViewer(out var form, interaction);
                    try
                    {
                        test(viewer, form, interaction, files);
                    }
                    finally
                    {
                        Finish(viewer, form, interaction);
                    }
                }
            });
        }

        private static IPdfForm Reopen(string path)
        {
            // The wrapper stays open until the process ends; the file is only read.
            return ((IPdfFormDocument) TestFiles.Open(path)).Form;
        }

        private static ToolStripItem Item(PdfViewerControl viewer, string name)
        {
            return Ui.FindItem(viewer.ToolStrip, name);
        }

        [Fact]
        public void SaveAndSaveAs_AreNextToOpen_AndDisabledWithoutADocument()
        {
            Run((viewer, form, interaction, files) =>
            {
                var items = viewer.ToolStrip.Items;
                var open = items.IndexOf(Item(viewer, "tsbOpen"));
                Assert.Equal(open + 1, items.IndexOf(Item(viewer, "tsbSave")));
                Assert.Equal(open + 2, items.IndexOf(Item(viewer, "tsbSaveAs")));
                Assert.False(Item(viewer, "tsbSave").Enabled);
                Assert.False(Item(viewer, "tsbSaveAs").Enabled);
                Assert.False(string.IsNullOrEmpty(Item(viewer, "tsbSave").ToolTipText));
                Assert.NotEqual(Item(viewer, "tsbSave").ToolTipText, Item(viewer, "tsbSaveAs").ToolTipText);
                Assert.False(viewer.SaveForm());
            });
        }

        [Fact]
        public void SaveEnabled_FollowsIsModified_AndSaveAsFollowsTheDocument()
        {
            Run((viewer, form, interaction, files) =>
            {
                var path = WriteForm(files, "form.pdf");
                Load(viewer, path);
                Assert.False(Item(viewer, "tsbSave").Enabled);
                Assert.True(Item(viewer, "tsbSaveAs").Enabled);

                viewer.Form.GetField("text").Value = Changed;
                Assert.True(viewer.Form.IsModified);
                Assert.True(Item(viewer, "tsbSave").Enabled);

                Item(viewer, "tsbSave").PerformClick();
                Assert.False(Item(viewer, "tsbSave").Enabled);
                Assert.Equal(Changed, Reopen(path).GetField("text").Value);

                // A document without a form can be saved as a copy but has nothing to save.
                var plain = files.PdfPath;
                Load(viewer, plain);
                Assert.False(Item(viewer, "tsbSave").Enabled);
                Assert.True(Item(viewer, "tsbSaveAs").Enabled);
            });
        }

        [Fact]
        public void FormModifiedChanged_IsRaisedWhenIsModifiedFlips()
        {
            Run((viewer, form, interaction, files) =>
            {
                var path = WriteForm(files, "form.pdf");
                Load(viewer, path);
                var states = new List<bool>();
                viewer.FormModifiedChanged += (s, e) => states.Add(viewer.IsFormModified);

                viewer.Form.GetField("text").Value = Changed;
                viewer.Form.GetField("combo").Value = "one";
                Assert.Equal(new[] { true }, states);

                Assert.True(viewer.SaveForm());
                Assert.Equal(new[] { true, false }, states);

                viewer.Form.GetField("text").Value = "again";
                Load(viewer, path);
                Assert.Equal(new[] { true, false, true, false }, states);
                Assert.False(viewer.IsFormModified);
            });
        }

        [Fact]
        public void SaveForm_WritesOverTheLoadedFile_AndKeepsTheDocumentOpen()
        {
            Run((viewer, form, interaction, files) =>
            {
                var path = WriteForm(files, "form.pdf");
                Load(viewer, path);
                viewer.Form.GetField("text").Value = Changed;

                Assert.True(viewer.SaveForm());

                Assert.Equal(0, interaction.FileNameAsks);
                Assert.Empty(interaction.Errors);
                Assert.Equal(path, viewer.PdfFullPath);
                Assert.Equal(Changed, viewer.Form.GetField("text").Value);
                Assert.False(viewer.Form.IsModified);
                var reopened = Reopen(path);
                Assert.True(reopened.HasForm);
                Assert.Equal(Changed, reopened.GetField("text").Value);
                Assert.Equal(TestPdfBuilder.FormComboValue, reopened.GetField("combo").Value);
            });
        }

        [Fact]
        public void SaveFormAs_WithoutFlatten_WritesANewFileThatKeepsTheFieldsAndBecomesTheCurrentFile()
        {
            Run((viewer, form, interaction, files) =>
            {
                var path = WriteForm(files, "form.pdf");
                var copy = files.PathFor("copy.pdf");
                Load(viewer, path);
                viewer.Form.GetField("text").Value = Changed;

                Assert.True(viewer.SaveFormAs(copy, new PdfFormSaveOptions()));

                var reopened = Reopen(copy);
                Assert.True(reopened.HasForm);
                Assert.Equal(Changed, reopened.GetField("text").Value);
                Assert.Equal(copy, viewer.PdfFullPath);
                Assert.Equal(copy, viewer.PdfFileName);
                Assert.Equal(files.Directory, viewer.PdfInitialDirectory);
                // The original file is untouched.
                Assert.Equal(TestPdfBuilder.FormTextValue, Reopen(path).GetField("text").Value);

                // Save now goes to the new file.
                viewer.Form.GetField("text").Value = "second";
                Assert.True(viewer.SaveForm());
                Assert.Equal("second", Reopen(copy).GetField("text").Value);
                Assert.Equal(TestPdfBuilder.FormTextValue, Reopen(path).GetField("text").Value);
            });
        }

        [Fact]
        public void SaveFormAs_WithFlatten_WritesAFileWithoutFormFields()
        {
            Run((viewer, form, interaction, files) =>
            {
                var path = WriteForm(files, "form.pdf");
                var flat = files.PathFor("flat.pdf");
                Load(viewer, path);
                viewer.Form.GetField("text").Value = Changed;

                // Signature fields stay unless asked: the saved file has only the signature field.
                Assert.True(viewer.SaveFormAs(flat, new PdfFormSaveOptions { Flatten = true }));
                var kept = Reopen(flat);
                Assert.Equal(new[] { "signature" }, System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(kept.Fields, f => f.FullName)));
                Assert.Equal(new[] { "signature" }, System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(viewer.Form.Fields, f => f.FullName)));

                var all = files.PathFor("flatall.pdf");
                Load(viewer, path);
                viewer.Form.GetField("text").Value = Changed;
                Assert.True(viewer.SaveFormAs(all, new PdfFormSaveOptions { Flatten = true, IncludeSignatures = true }));
                Assert.False(Reopen(all).HasForm);
                Assert.False(viewer.Form.HasForm);
                Assert.False(viewer.Form.IsModified);
                Assert.False(Item(viewer, "tsbSave").Enabled);
                Assert.True(Reopen(path).HasForm);
            });
        }

        [Fact]
        public void SaveFormAs_RejectsAnEmptyFileName()
        {
            Run((viewer, form, interaction, files) =>
            {
                Assert.Throws<ArgumentException>(() => viewer.SaveFormAs("", null));
                Assert.Throws<ArgumentException>(() => viewer.SaveFormAs(null, null));
            });
        }

        [Fact]
        public void SaveAsButton_AsksTheFileThenTheOptions_AndCancellingEitherSavesNothing()
        {
            Run((viewer, form, interaction, files) =>
            {
                var path = WriteForm(files, "form.pdf");
                var target = files.PathFor("target.pdf");
                Load(viewer, path);
                viewer.Form.GetField("text").Value = Changed;

                interaction.FileName = null;
                Item(viewer, "tsbSaveAs").PerformClick();
                Assert.Equal(1, interaction.FileNameAsks);
                Assert.Equal(0, interaction.OptionAsks);
                Assert.False(File.Exists(target));

                interaction.FileName = target;
                interaction.Options = null;
                Item(viewer, "tsbSaveAs").PerformClick();
                Assert.Equal(1, interaction.OptionAsks);
                Assert.False(File.Exists(target));
                Assert.True(viewer.Form.IsModified);

                interaction.Options = new PdfFormSaveOptions { Flatten = true, IncludeSignatures = true };
                Item(viewer, "tsbSaveAs").PerformClick();
                Assert.False(Reopen(target).HasForm);
                Assert.Equal(target, viewer.PdfFullPath);
            });
        }

        [Fact]
        public void SaveAsButton_OfADocumentWithoutAForm_DoesNotAskForOptions()
        {
            Run((viewer, form, interaction, files) =>
            {
                Load(viewer, files.PdfPath);
                var target = files.PathFor("plain.pdf");
                interaction.FileName = target;

                Item(viewer, "tsbSaveAs").PerformClick();

                Assert.Equal(0, interaction.OptionAsks);
                Assert.True(File.Exists(target));
                Assert.Equal(target, viewer.PdfFullPath);
            });
        }

        [Fact]
        public void SaveForm_OfAStreamDocument_BehavesAsSaveAsThenSavesOverTheChosenFile()
        {
            Run((viewer, form, interaction, files) =>
            {
                var target = files.PathFor("fromstream.pdf");
                using (var stream = new MemoryStream(TestPdfBuilder.BuildForm()))
                {
                    Assert.True(viewer.LoadStream(stream));
                    Ui.Pump();
                    viewer.Form.GetField("text").Value = Changed;

                    interaction.FileName = target;
                    Assert.True(viewer.SaveForm());
                    Assert.Equal(1, interaction.FileNameAsks);
                    Assert.Equal(Changed, Reopen(target).GetField("text").Value);

                    viewer.Form.GetField("text").Value = "second";
                    Assert.True(viewer.SaveForm());
                    Assert.Equal(1, interaction.FileNameAsks);
                    Assert.Equal("second", Reopen(target).GetField("text").Value);
                }
            });
        }

        [Fact]
        public void SaveFormAs_Failures_ShowNothing_RecordTheError_AndKeepTheDocumentAndItsChanges()
        {
            Run((viewer, form, interaction, files) =>
            {
                var path = WriteForm(files, "form.pdf");
                Load(viewer, path);
                viewer.Form.GetField("text").Value = Changed;

                var missingFolder = Path.Combine(files.Directory, "nofolder", "x.pdf");
                Assert.False(viewer.SaveFormAs(missingFolder, null));
                Assert.IsAssignableFrom<IOException>(viewer.LastFormSaveError);

                var readOnly = WriteForm(files, "readonly.pdf");
                var unblock = BlockWrites(readOnly);
                try
                {
                    Assert.False(viewer.SaveFormAs(readOnly, null));
                }
                finally
                {
                    unblock();
                }

                Assert.NotNull(viewer.LastFormSaveError);
                Assert.Empty(interaction.Errors);
                Assert.True(viewer.Form.IsModified);
                Assert.Equal(Changed, viewer.Form.GetField("text").Value);
                Assert.True(Item(viewer, "tsbSave").Enabled);
                Assert.Equal(path, viewer.PdfFullPath);

                // The document can still be saved afterwards, and the error is cleared.
                Assert.True(viewer.SaveForm());
                Assert.Null(viewer.LastFormSaveError);
                Assert.Equal(Changed, Reopen(path).GetField("text").Value);
            });
        }

        [Fact]
        public void SaveForm_Failure_IsReportedThroughTheInteraction_AndKeepsTheChanges()
        {
            Run((viewer, form, interaction, files) =>
            {
                var path = WriteForm(files, "form.pdf");
                Load(viewer, path);
                viewer.Form.GetField("text").Value = Changed;

                var unblock = BlockWrites(path);
                try
                {
                    Assert.False(viewer.SaveForm());
                }
                finally
                {
                    unblock();
                }

                Assert.Single(interaction.Errors);
                Assert.True(viewer.Form.IsModified);
                Assert.Equal(Changed, viewer.Form.GetField("text").Value);
            });
        }

        [Fact]
        public void SavingThroughThePublicApi_UpdatesTheSaveButtonAndRaisesFormModifiedChanged()
        {
            Run((viewer, form, interaction, files) =>
            {
                var path = WriteForm(files, "form.pdf");
                Load(viewer, path);
                var raised = 0;
                viewer.FormModifiedChanged += (s, e) => raised++;
                viewer.Form.GetField("text").Value = Changed;
                Assert.Equal(1, raised);
                Assert.True(Item(viewer, "tsbSave").Enabled);

                viewer.Form.Save(path, new PdfFormSaveOptions());

                Assert.False(viewer.IsFormModified);
                Assert.False(Item(viewer, "tsbSave").Enabled);
                Assert.Equal(2, raised);
            });
        }

        [Fact]
        public void ClosingTheForm_WithChanges_AsksAndHonoursTheAnswer()
        {
            // Cancel keeps the form open and the changes.
            Run((viewer, form, interaction, files) =>
            {
                var path = WriteForm(files, "form.pdf");
                Load(viewer, path);
                viewer.Form.GetField("text").Value = Changed;
                interaction.Confirm = DialogResult.Cancel;

                form.Close();

                Assert.Equal(1, interaction.Confirms);
                Assert.False(form.IsDisposed);
                Assert.True(viewer.Form.IsModified);
                Assert.Equal(TestPdfBuilder.FormTextValue, Reopen(path).GetField("text").Value);
            });

            // No discards the changes and closes.
            Run((viewer, form, interaction, files) =>
            {
                var path = WriteForm(files, "form.pdf");
                Load(viewer, path);
                viewer.Form.GetField("text").Value = Changed;
                interaction.Confirm = DialogResult.No;
                Settle(viewer);

                form.Close();

                Assert.Equal(1, interaction.Confirms);
                Assert.True(form.IsDisposed);
                Assert.Equal(TestPdfBuilder.FormTextValue, Reopen(path).GetField("text").Value);
            });

            // Yes saves and closes.
            Run((viewer, form, interaction, files) =>
            {
                var path = WriteForm(files, "form.pdf");
                Load(viewer, path);
                viewer.Form.GetField("text").Value = Changed;
                interaction.Confirm = DialogResult.Yes;
                Settle(viewer);

                form.Close();

                Assert.Equal(1, interaction.Confirms);
                Assert.True(form.IsDisposed);
                Assert.Equal(Changed, Reopen(path).GetField("text").Value);
            });
        }

        [Fact]
        public void OpeningAnotherFile_Yes_SavesTheOldFileAndLoadsTheChosenOne()
        {
            Run((viewer, form, interaction, files) =>
            {
                var oldPath = WriteForm(files, "old.pdf");
                var newPath = WriteForm(files, "new.pdf");
                Load(viewer, oldPath);
                viewer.Form.GetField("text").Value = Changed;
                interaction.Confirm = DialogResult.Yes;

                viewer.LoadChosenFile(newPath, oldPath, out var result);

                Assert.True(result);
                Assert.Equal(newPath, viewer.PdfFileName);
                Assert.Equal(Changed, Reopen(oldPath).GetField("text").Value);
            });
        }

        [Fact]
        public void OpeningAnotherFile_Cancel_KeepsTheCurrentFileName()
        {
            Run((viewer, form, interaction, files) =>
            {
                var oldPath = WriteForm(files, "old.pdf");
                var newPath = WriteForm(files, "new.pdf");
                Load(viewer, oldPath);
                viewer.Form.GetField("text").Value = Changed;
                interaction.Confirm = DialogResult.Cancel;

                viewer.LoadChosenFile(newPath, oldPath, out var result);

                Assert.False(result);
                Assert.Equal(oldPath, viewer.PdfFileName);
                Assert.True(viewer.Form.IsModified);
            });
        }

        [Fact]
        public void ClosingTheForm_Yes_WhenSavingFails_KeepsTheFormOpen()
        {
            Run((viewer, form, interaction, files) =>
            {
                var path = WriteForm(files, "form.pdf");
                Load(viewer, path);
                viewer.Form.GetField("text").Value = Changed;
                interaction.Confirm = DialogResult.Yes;
                var unblock = BlockWrites(path);
                try
                {
                    form.Close();
                    Assert.False(form.IsDisposed);
                    Assert.Single(interaction.Errors);
                    Assert.True(viewer.Form.IsModified);
                }
                finally
                {
                    unblock();
                }
            });
        }

        [Fact]
        public void ClosingTheForm_WithoutChanges_DoesNotAsk_AndPromptToSaveOnCloseCanBeSwitchedOff()
        {
            Run((viewer, form, interaction, files) =>
            {
                Load(viewer, WriteForm(files, "form.pdf"));
                Settle(viewer);
                form.Close();
                Assert.Equal(0, interaction.Confirms);
                Assert.True(form.IsDisposed);
            });

            Run((viewer, form, interaction, files) =>
            {
                Load(viewer, WriteForm(files, "form.pdf"));
                viewer.Form.GetField("text").Value = Changed;
                viewer.PromptToSaveOnClose = false;
                Settle(viewer);
                form.Close();
                Assert.Equal(0, interaction.Confirms);
                Assert.True(form.IsDisposed);
            });
        }

        [Fact]
        public void LoadingAnotherFile_WithChanges_AsksOnlyWhenTheHostOptsIn()
        {
            Run((viewer, form, interaction, files) =>
            {
                var path = WriteForm(files, "form.pdf");
                var other = WriteForm(files, "other.pdf");
                Load(viewer, path);
                viewer.Form.GetField("text").Value = Changed;

                // A load requested by code replaces the document silently by default.
                var result = false;
                viewer.PromptToSaveOnLoad = true;
                interaction.Confirm = DialogResult.Cancel;
                viewer.LoadPdf(ref result, other);
                Assert.False(result);
                Assert.Equal(1, interaction.Confirms);
                Assert.Equal(path, viewer.PdfFullPath);
                Assert.True(viewer.Form.IsModified);

                interaction.Confirm = DialogResult.Yes;
                result = false;
                viewer.LoadPdf(ref result, other);
                Assert.True(result);
                Assert.Equal(2, interaction.Confirms);
                Assert.Equal(other, viewer.PdfFullPath);
                Assert.False(viewer.Form.IsModified);
                Assert.Equal(Changed, Reopen(path).GetField("text").Value);
                Settle(viewer);

                // No discards the changes of the document that is replaced.
                viewer.Form.GetField("text").Value = "discarded";
                interaction.Confirm = DialogResult.No;
                result = false;
                viewer.LoadPdf(ref result, path);
                Assert.True(result);
                Assert.Equal(3, interaction.Confirms);
                Assert.Equal(TestPdfBuilder.FormTextValue, Reopen(other).GetField("text").Value);
                Settle(viewer);

                // Without the opt-in nothing is asked.
                viewer.PromptToSaveOnLoad = false;
                viewer.Form.GetField("text").Value = "silent";
                result = false;
                viewer.LoadPdf(ref result, other);
                Assert.True(result);
                Assert.Equal(3, interaction.Confirms);
            });
        }

        [Fact]
        public void PromptToSaveOnLoad_AppliesToEveryPublicLoad()
        {
            Run((viewer, form, interaction, files) =>
            {
                var path = WriteForm(files, "form.pdf");
                var other = WriteForm(files, "other.pdf");
                Load(viewer, path);
                viewer.PromptToSaveOnLoad = true;
                interaction.Confirm = DialogResult.Cancel;
                var document = viewer.PdfDocument;
                var asks = 0;

                Action<Action> cancelled = load =>
                {
                    viewer.Form.GetField("text").Value = Changed;
                    load();
                    asks++;
                    Assert.Equal(asks, interaction.Confirms);
                    Assert.Same(document, viewer.PdfDocument);
                    Assert.True(viewer.Form.IsModified);
                    Assert.Equal(Changed, viewer.Form.GetField("text").Value);
                };

                var result = true;
                cancelled(() => viewer.LoadPdf(other, true, ref result));
                Assert.False(result);
                cancelled(() => viewer.OpenPdf(other));
                using (var stream = new MemoryStream(TestPdfBuilder.BuildForm()))
                {
                    cancelled(() => viewer.OpenPdf(stream, "memory.pdf"));
                    cancelled(() => Assert.False(viewer.LoadStream(stream)));
                }

                // No: the changes are discarded and the load goes ahead, asking once.
                interaction.Confirm = DialogResult.No;
                viewer.OpenPdf(other);
                Assert.Equal(asks + 1, interaction.Confirms);
                Assert.NotSame(document, viewer.PdfDocument);
                Assert.False(viewer.Form.IsModified);
                Settle(viewer);
            });
        }

        [Fact]
        public void AFailedLoad_AfterTheOldDocumentWasDisposed_ClearsTheSaveState()
        {
            Run((viewer, form, interaction, files) =>
            {
                var path = WriteForm(files, "form.pdf");
                Load(viewer, path);
                Settle(viewer);
                viewer.Form.GetField("text").Value = Changed;
                Assert.True(Item(viewer, "tsbSave").Enabled);
                var raised = 0;
                viewer.FormModifiedChanged += (s, e) => raised++;

                try
                {
                    viewer.LoadStream(new MemoryStream(new byte[] { 1, 2, 3, 4 }));
                }
                catch (Exception)
                {
                    // The failure itself is not the subject.
                }

                Assert.False(viewer.IsFormModified);
                Assert.False(Item(viewer, "tsbSave").Enabled);
                Assert.Equal(1, raised);
            });
        }

        [Fact]
        public void Reset_UpdatesTheSaveState_AndUndoingAChangeIsNotAModification()
        {
            Run((viewer, form, interaction, files) =>
            {
                var path = WriteForm(files, "form.pdf");
                Load(viewer, path);
                var field = viewer.Form.GetField("text");
                field.Value = Changed;
                Assert.True(Item(viewer, "tsbSave").Enabled);

                // The field has no default value: Reset empties it, which differs from the file.
                viewer.Form.Reset(new[] { "text" }, false);
                Assert.Equal(string.Empty, field.Value);
                Assert.True(viewer.IsFormModified);
                Assert.True(Item(viewer, "tsbSave").Enabled);

                // A value equal to the one in the file is not a modification, however it was reached.
                field.Value = TestPdfBuilder.FormTextValue;
                Assert.False(Item(viewer, "tsbSave").Enabled);
                field.Value = Changed;
                field.Value = TestPdfBuilder.FormTextValue;
                Assert.False(viewer.IsFormModified);
            });
        }

        [Fact]
        public void DisposingTheControl_DetachesItFromTheHostingForm()
        {
            Run((viewer, form, interaction, files) =>
            {
                var path = WriteForm(files, "form.pdf");
                Load(viewer, path);
                Settle(viewer);
                viewer.Form.GetField("text").Value = Changed;
                viewer.PromptToSaveOnClose = true;
                interaction.Confirm = DialogResult.Cancel;
                var asks = interaction.Confirms;

                viewer.Dispose();
                form.Close();

                Assert.Equal(asks, interaction.Confirms);
            });
        }

        [Fact]
        public void HostingForm_ShowsADirtyMarkerInTheTitleWhileModified()
        {
            Ui.Run(() =>
            {
                using (var files = new TestFiles())
                {
                    var interaction = new FakeInteraction { Confirm = DialogResult.No };
                    var viewer = new PdfViewer();
                    Ui.ShowOffScreen(viewer);
                    viewer.Instance.OpenVisible = false;
                    viewer.Instance.FormSaveInteraction = interaction;
                    try
                    {
                        var path = WriteForm(files, "form.pdf");
                        var result = false;
                        viewer.LoadPdf(path, true, ref result);
                        Assert.True(result);
                        Ui.Pump();
                        var title = viewer.Text;
                        Assert.False(title.EndsWith("*"));

                        viewer.Instance.Form.GetField("text").Value = Changed;
                        Assert.Equal(title + "*", viewer.Text);
                        viewer.Instance.Form.GetField("combo").Value = "one";
                        Assert.Equal(title + "*", viewer.Text);

                        Assert.True(viewer.Instance.SaveForm());
                        Assert.Equal(title, viewer.Text);

                        viewer.Instance.Form.GetField("text").Value = "x";
                        Assert.Equal(title + "*", viewer.Text);
                        Assert.True(viewer.Instance.SaveForm());
                        Assert.Equal(title, viewer.Text);
                    }
                    finally
                    {
                        Settle(viewer.Instance);
                        if (!viewer.IsDisposed)
                        {
                            viewer.Close();
                        }
                    }
                }
            });
        }

        [Fact]
        public void FormSaveOptionsDialog_DefaultsToNoFlatten_AndEnablesSignaturesOnlyWithFlatten()
        {
            Ui.Run(() =>
            {
                using (var dialog = new FormSaveOptionsDialog())
                {
                    var flatten = Ui.Find<CheckBox>(dialog, "chkFlatten");
                    var signatures = Ui.Find<CheckBox>(dialog, "chkIncludeSignatures");
                    Assert.False(dialog.Flatten);
                    Assert.False(dialog.IncludeSignatures);
                    Assert.False(flatten.Checked);
                    Assert.False(signatures.Enabled);
                    Assert.Same(Ui.Find<Button>(dialog, "cmdOk"), dialog.AcceptButton);
                    Assert.Same(Ui.Find<Button>(dialog, "cmdCancel"), dialog.CancelButton);
                    Assert.Equal(DialogResult.OK, Ui.Find<Button>(dialog, "cmdOk").DialogResult);
                    Assert.Equal(DialogResult.Cancel, Ui.Find<Button>(dialog, "cmdCancel").DialogResult);
                    Assert.False(string.IsNullOrEmpty(dialog.Text));
                    Assert.False(string.IsNullOrEmpty(flatten.Text));

                    var options = dialog.GetOptions();
                    Assert.False(options.Flatten);
                    Assert.False(options.IncludeSignatures);

                    dialog.Flatten = true;
                    Assert.True(signatures.Enabled);
                    dialog.IncludeSignatures = true;
                    options = dialog.GetOptions();
                    Assert.True(options.Flatten);
                    Assert.True(options.IncludeSignatures);

                    dialog.Flatten = false;
                    Assert.False(signatures.Enabled);
                    // The signature choice only counts together with Flatten.
                    options = dialog.GetOptions();
                    Assert.False(options.Flatten);
                    Assert.False(options.IncludeSignatures);
                }
            });
        }
    }
}
