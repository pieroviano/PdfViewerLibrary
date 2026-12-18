// Usage: node fields.mjs <pdf> [password]
// Prints pdf.js's fieldObjects and the per-page widget annotation data as JSON.
import { openDocument } from "./lib/setup.mjs";
import { fieldObjects, widgetData, toJson } from "./lib/forms.mjs";

const [file, password] = process.argv.slice(2);
if (!file) { console.error("usage: node fields.mjs <pdf> [password]"); process.exit(2); }
try {
  const { doc } = await openDocument(file, password);
  const result = {
    numPages: doc.numPages,
    fieldObjects: await fieldObjects(doc),
    widgets: await widgetData(doc),
  };
  process.stdout.write(toJson(result) + "\n");
  await doc.loadingTask.destroy();
} catch (e) {
  process.stdout.write(toJson({ error: { name: e?.name ?? "Error", message: String(e?.message ?? e) } }) + "\n");
  process.exit(1);
}
