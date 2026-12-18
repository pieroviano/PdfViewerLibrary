// Written from PDF 32000-1 12.7.5.2 (SubmitForm) and 12.7.5.3 (ResetForm); the ResetForm part follows pdf.js
// src/core/catalog.js parseDestDictionary (/Fields, /Flags bit 1 as Include/Exclude), commit
// 79cabe3657648676ceaeb76d3677fd1abff73e77, Apache-2.0. Copyright Mozilla Foundation.
// pdf.js does not parse SubmitForm: that part is original code. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// What it does: reads the form action of a widget (its /A, else the /AA mouse down, else the mouse up action, in the order of pdf.js) into a
// <see cref="FormAction"/>, with the /Fields entries resolved to full field names (an indirect reference to a field or
// widget becomes the name it has in the field tree). Carrying out the action (resetting, collecting the values to
// submit) is the caller's job; nothing is sent anywhere.
//
// Left out: the /Next chain of actions, the other action types (see <see cref="Catalog.ParseDestDictionary"/>), the
// JavaScript and ImportData actions, and the details of the submit formats (/CharSet, coordinates).
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;

namespace PdfViewerLibrary.Engine.Forms
{
    /// <summary>The kind of a <see cref="FormAction"/>.</summary>
    public enum FormActionKind
    {
        /// <summary>No form action: no action, or one of another type.</summary>
        None,
        /// <summary>/S /ResetForm.</summary>
        ResetForm,
        /// <summary>/S /SubmitForm.</summary>
        SubmitForm,
    }

    /// <summary>A ResetForm or SubmitForm action of a widget.</summary>
    public sealed class FormAction
    {
        /// <summary>The bits of /Flags of a SubmitForm action (PDF 32000-1 table 237), as masks.</summary>
        public const int FlagExclude = 1 << 0;
        public const int FlagIncludeNoValueFields = 1 << 1;
        public const int FlagExportFormat = 1 << 2;
        public const int FlagGetMethod = 1 << 3;
        public const int FlagSubmitCoordinates = 1 << 4;
        public const int FlagXfdf = 1 << 5;
        public const int FlagIncludeAppendSaves = 1 << 6;
        public const int FlagIncludeAnnotations = 1 << 7;
        public const int FlagSubmitPdf = 1 << 8;
        public const int FlagCanonicalFormat = 1 << 9;

        public FormActionKind Kind { get; internal set; }

        /// <summary>
        /// The full names of the listed fields (a name also selects the fields below it), or null when the action has no
        /// /Fields: then it applies to every field.
        /// </summary>
        public List<string> Fields { get; internal set; }

        /// <summary>True when the listed <see cref="Fields"/> are the ones to act on; false (Exclude, /Flags bit 1) when they are the ones left out.</summary>
        public bool Include { get; internal set; }

        /// <summary>The raw /Flags of the action, 0 when absent.</summary>
        public int Flags { get; internal set; }

        /// <summary>The URL of a SubmitForm action (/F: a string or a file specification), or null.</summary>
        public string Url { get; internal set; }

        /// <summary>SubmitForm: fields without a value are submitted too.</summary>
        public bool IncludeNoValueFields { get { return (Flags & FlagIncludeNoValueFields) != 0; } }

        /// <summary>SubmitForm: the request should use HTTP GET (the default is POST).</summary>
        public bool GetMethod { get { return (Flags & FlagGetMethod) != 0; } }

        /// <summary>SubmitForm: the values should be sent as XFDF.</summary>
        public bool Xfdf { get { return (Flags & FlagXfdf) != 0; } }

        /// <summary>SubmitForm: the whole document should be sent as PDF.</summary>
        public bool SubmitPdf { get { return (Flags & FlagSubmitPdf) != 0; } }

        /// <summary>SubmitForm: the values should be sent as FDF (the default format when none of the other formats is chosen).</summary>
        public bool ExportFormat { get { return (Flags & FlagExportFormat) != 0; } }
    }

    /// <summary>Reads the form actions of widgets.</summary>
    public static class FormActions
    {
        /// <summary>
        /// The ResetForm or SubmitForm action of a widget: its /A action, else the /AA mouse down (/D) and then the mouse up (/U)
        /// action (as pdf.js). <see cref="FormActionKind.None"/> when there is none, or it is of another type.
        /// </summary>
        public static FormAction ParseWidget(Dict widget)
        {
            if (widget == null) throw new ArgumentNullException("widget");
            var action = widget.Get("A") as Dict;
            if (action == null)
            {
                if (widget.Has("Dest"))
                {
                    action = widget.Get("Dest") as Dict;
                }
                else
                {
                    var aa = widget.Get("AA") as Dict;
                    if (aa != null) action = (aa.Has("D") ? aa.Get("D") : aa.Has("U") ? aa.Get("U") : null) as Dict;
                }
            }
            return action == null ? new FormAction() : Parse(action);
        }

        /// <summary>Reads an action dictionary; <see cref="FormActionKind.None"/> for another type or a missing /S.</summary>
        public static FormAction Parse(Dict action)
        {
            if (action == null) throw new ArgumentNullException("action");
            var result = new FormAction { Include = true };
            var type = action.Get("S") as Name;
            if (type == null) return result;
            switch (type.Value)
            {
                case "ResetForm": result.Kind = FormActionKind.ResetForm; break;
                case "SubmitForm": result.Kind = FormActionKind.SubmitForm; break;
                default: return result;
            }

            object flags = action.Get("Flags");
            result.Flags = PdfNumber.IsNumber(flags) ? unchecked((int)(long)PdfNumber.ToDouble(flags)) : 0;
            result.Include = (result.Flags & FormAction.FlagExclude) == 0;

            var list = action.Get("Fields") as List<object>;
            if (list != null)
            {
                result.Fields = new List<string>();
                foreach (object item in list)
                {
                    string name = FieldName(action, item);
                    if (name != null) result.Fields.Add(name);
                }
            }

            if (result.Kind == FormActionKind.SubmitForm) result.Url = FileSpecUrl(action.Get("F"));
            return result;
        }

        // A string is a field name; a reference is a field or a widget dictionary, named as the field tree names it.
        private static string FieldName(Dict action, object item)
        {
            var text = item as string;
            if (text != null) return PdfStringUtils.StringToPdfString(text);
            var reference = item as Ref;
            if (reference == null) return null;
            Dict target;
            try { target = action.Xref != null ? action.Xref.FetchIfRef(reference) as Dict : null; }
            catch (Exception ex) { if (ex is OutOfMemoryException) throw; return null; }
            return target != null ? AcroForm.ConstructFieldName(target) : null;
        }

        // /F of SubmitForm: a URL string, or a file specification dictionary with /UF or /F.
        private static string FileSpecUrl(object spec)
        {
            var text = spec as string;
            if (text != null) return PdfStringUtils.StringToPdfString(text, true);
            var dict = spec as Dict;
            if (dict == null) return null;
            foreach (string key in new[] { "UF", "F" })
            {
                var s = dict.Get(key) as string;
                if (!string.IsNullOrEmpty(s)) return PdfStringUtils.StringToPdfString(s, true);
            }
            return null;
        }
    }
}
