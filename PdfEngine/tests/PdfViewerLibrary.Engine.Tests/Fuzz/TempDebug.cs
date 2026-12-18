using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Xunit.Abstractions;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Forms;
namespace PdfViewerLibrary.Engine.Tests.Fuzz
{
    public class TempDebug
    {
        private readonly ITestOutputHelper _o;
        public TempDebug(ITestOutputHelper o) { _o = o; }
        [Fact]
        public void Dump()
        {
            foreach (string f in Environment.GetEnvironmentVariable("DBG_FILES").Split(';'))
            {
                _o.WriteLine("=== " + Path.GetFileName(f));
                byte[] data = File.ReadAllBytes(f);
                PdfFile file = FormFuzz.Open(data);
                _o.WriteLine("recovered " + file.Xref.ParsedWithRecovery + " enc " + (file.Xref.Encrypt != null));
                var names = FormFuzz.FieldNames(file);
                foreach (var fld in file.AcroForm.Fields) _o.WriteLine("ORIG " + fld.Ref + " " + fld.FullName + " w=" + string.Join(",", fld.Widgets.Select(w => w.Ref)));
                FormFuzz.FillAll(file.AcroForm, 0, null); file.AcroForm.Save(file); file.AcroForm.Save(file, new FormSaveOptions { Flatten = true }); file.AcroForm.ResetForm();
                var cs = file.AcroForm.CreateChangeSet(file);
                _o.WriteLine("CHG " + string.Join(" ", cs.GetSortedItems().Select(kv => kv.Key.ToString())));
                foreach (bool flat in new[] { false, true })
                {
                    byte[] saved = file.AcroForm.Save(file, flat ? new FormSaveOptions { Flatten = true } : null);
                    { string tl = Encoding.GetEncoding(28591).GetString(saved, data.Length, saved.Length - data.Length); int ei = tl.LastIndexOf("/Encrypt"); _o.WriteLine("SENC " + (ei < 0 ? "none" : tl.Substring(ei, Math.Min(260, tl.Length - ei)).Replace("\0", "."))); string ol = Encoding.GetEncoding(28591).GetString(data); int oi = ol.LastIndexOf("/Encrypt"); _o.WriteLine("OENC " + (oi < 0 ? "none" : ol.Substring(oi, Math.Min(260, ol.Length - oi)).Replace("\0", "."))); }
                    try
                    {
                        var rr = FormFuzz.Open(saved);
                        var sn = FormFuzz.FieldNames(rr);
                        _o.WriteLine("flat=" + flat + " saved names " + sn.Count + " orig " + names.Count + " missing: " + string.Join(",", names.Except(sn)));
                        foreach (var fld in rr.AcroForm.Fields) _o.WriteLine("SAVED " + fld.Ref + " " + fld.FullName + " w=" + string.Join(",", fld.Widgets.Select(w => w.Ref)));
                    }
                    catch (Exception e) { _o.WriteLine("flat=" + flat + " REOPEN FAIL " + e.Message); }
                    if (flat) _o.WriteLine("TAIL " + Encoding.GetEncoding(28591).GetString(saved, data.Length, Math.Min(900, saved.Length - data.Length)).Replace("\0", "."));
                }
            }
        }
    }
}
