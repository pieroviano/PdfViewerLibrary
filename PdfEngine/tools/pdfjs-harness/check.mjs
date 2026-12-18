// Usage: node check.mjs <pdf> [password]
// Independent reader check: opens the PDF, walks every page's operator list (display and print intents, with
// annotations), and prints the field values. Exit code 1 when anything fails
// (an error, or any pdf.js warning other than the known environmental ones).
import { openDocument, capturedLog } from "./lib/setup.mjs";
import { fieldObjects, widgetData, toJson } from "./lib/forms.mjs";

const [file, password] = process.argv.slice(2);
if (!file) { console.error("usage: node check.mjs <pdf> [password]"); process.exit(2); }
const errors = [];
// Environmental warnings (no canvas, qcms wasm not wired) and fonts a source file leaves unembedded: they say nothing
// about the writer.
const IGNORED = /@napi-rs\/canvas|DOMMatrix|Path2D|WasmLoader|Push buttons without action dictionaries|is not available -- attempting to fallback|No ICC color space support/i;
const result = { ok: false, numPages: 0, pages: [], fields: null, warnings: [] };
try {
  const { api, doc } = await openDocument(file, password, { verbosity: 1, stopAtErrors: true });
  result.numPages = doc.numPages;
  for (let n = 1; n <= doc.numPages; n++) {
    const page = await doc.getPage(n);
    const entry = { page: n, operators: {} };
    for (const [name, intent] of [["display", "display"], ["print", "print"]]) {
      try {
        const ol = await page.getOperatorList({ intent, annotationMode: api.AnnotationMode.ENABLE_FORMS });
        entry.operators[name] = ol.fnArray.length;
      } catch (e) {
        errors.push(`page ${n} ${name}: ${e?.message ?? e}`);
      }
    }
    result.pages.push(entry);
  }
  const widgets = await widgetData(doc);
  const fo = await fieldObjects(doc);
  result.fields = {};
  for (const w of widgets) {
    if (!(w.fieldName in result.fields)) result.fields[w.fieldName] = { type: w.fieldType, value: w.fieldValue, widgets: 0 };
    result.fields[w.fieldName].widgets++;
  }
  result.fieldObjectNames = fo ? Object.keys(fo) : [];
  await doc.loadingTask.destroy();
} catch (e) {
  errors.push(String(e?.message ?? e));
}
// pdf.js is lenient: it rebuilds a broken xref and skips bad content with only a warning, so any warning counts.
result.warnings = capturedLog.filter(l => l.startsWith("Warning:") && !IGNORED.test(l));
result.errors = errors;
result.ok = errors.length === 0 && result.warnings.length === 0;
process.stdout.write(toJson(result) + "\n");
process.exit(result.ok ? 0 : 1);
