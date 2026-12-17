// Ported from pdf.js src/core/document.js (PDFDocument.documentInfo, info dictionary part) and
// src/display/dom_utils.js (PDFDateString) (commit 79cabe36), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Document
{
    /// <summary>The trailer /Info dictionary, with text strings decoded.</summary>
    public sealed class DocumentInfo
    {
        public string Title { get; private set; }
        public string Author { get; private set; }
        public string Subject { get; private set; }
        public string Keywords { get; private set; }
        public string Creator { get; private set; }
        public string Producer { get; private set; }

        /// <summary>The raw (decoded) "D:..." text, as pdf.js reports it.</summary>
        public string CreationDate { get; private set; }
        public string ModDate { get; private set; }

        /// <summary>The Trapped name, if any.</summary>
        public Name Trapped { get; private set; }

        /// <summary>Non-standard keys with string, number, bool or <see cref="Name"/> values; null when none.</summary>
        public Dictionary<string, object> Custom { get; private set; }

        public DateTime? CreationDateUtc { get { return PdfDateString.ToDateObject(CreationDate); } }
        public DateTime? ModDateUtc { get { return PdfDateString.ToDateObject(ModDate); } }

        /// <summary>Reads /Info from the trailer dictionary; an empty instance when absent or invalid.</summary>
        public static DocumentInfo Read(Dict trailer)
        {
            var result = new DocumentInfo();
            Dict infoDict = null;
            try
            {
                if (trailer != null) infoDict = trailer.Get("Info") as Dict;
            }
            catch (MissingDataException)
            {
                throw;
            }
            catch (Exception)
            {
                PdfLog.Information("The document information dictionary is invalid.");
            }
            if (infoDict == null) return result;

            foreach (var kv in infoDict)
            {
                string key = kv.Key;
                object value = kv.Value;
                switch (key)
                {
                    case "Title":
                    case "Author":
                    case "Subject":
                    case "Keywords":
                    case "Creator":
                    case "Producer":
                    case "CreationDate":
                    case "ModDate":
                        var s = value as string;
                        if (s != null)
                        {
                            result.SetText(key, PdfStringUtils.StringToPdfString(s));
                            continue;
                        }
                        break;
                    case "Trapped":
                        if (value is Name)
                        {
                            result.Trapped = (Name)value;
                            continue;
                        }
                        break;
                    default:
                        object custom;
                        if (value is string) custom = PdfStringUtils.StringToPdfString((string)value);
                        else if (PdfNumber.IsNumber(value) || value is bool || value is Name) custom = value;
                        else
                        {
                            PdfLog.Warn("Bad value, for custom key \"" + key + "\", in Info: " + value + ".");
                            continue;
                        }
                        if (result.Custom == null) result.Custom = new Dictionary<string, object>();
                        result.Custom[key] = custom;
                        continue;
                }
                PdfLog.Warn("Bad value, for key \"" + key + "\", in Info: " + value + ".");
            }
            return result;
        }

        private void SetText(string key, string value)
        {
            switch (key)
            {
                case "Title": Title = value; break;
                case "Author": Author = value; break;
                case "Subject": Subject = value; break;
                case "Keywords": Keywords = value; break;
                case "Creator": Creator = value; break;
                case "Producer": Producer = value; break;
                case "CreationDate": CreationDate = value; break;
                case "ModDate": ModDate = value; break;
            }
        }
    }
}
