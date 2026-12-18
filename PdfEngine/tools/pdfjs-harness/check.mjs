// Usage: node check.mjs <pdf> [password]
// Independent reader check: opens the PDF, walks every page's operator list (display and print intents, with
// annotations), and prints the field values. Exit code 1 when anything fails.
import { openDocument } from "./lib/setup.mjs";
import { fieldObjects, widgetData, toJson } from "./lib/forms.mjs";

const [file, password] = process.argv.slice(2);
if (!file) { console.error("usage: node check.mjs <pdf> [password]"); process.exit(2); }
const errors = [];
const result = { ok: false, numPages: 0, pages: [], fields: null };
try {
  const { api, doc } = await openDocument(file, password);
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
result.errors = errors;
result.ok = errors.length === 0;
process.stdout.write(toJson(result) + "\n");
process.exit(result.ok ? 0 : 1);
