// Usage: node save.mjs <pdf> <values.json> <out.pdf> [password]
// Sets field values through pdf.js's annotationStorage (annotation id -> {value}, as the viewer does), saves with
// PDFDocumentProxy.saveDocument (incremental update) and writes <out.pdf> and <out.pdf>.appearances.json.
//
// values.json: { "<full field name>": value, "id:<annotation id>": value, ... }
//   text           string
//   combo / list   export value string (list with multiple selection: array of export value strings)
//   check box      true / false (all widgets); a string selects the widget with that exportValue (radio-like check boxes)
//   radio group    the button value (export state) to select; every other widget of the group is set to false
import fs from "node:fs";
import { openDocument } from "./lib/setup.mjs";
import { widgetData, groupByName, toJson } from "./lib/forms.mjs";
import { readAppearances } from "./lib/appearances.mjs";

const [file, valuesFile, outFile, password] = process.argv.slice(2);
if (!file || !valuesFile || !outFile) {
  console.error("usage: node save.mjs <pdf> <values.json> <out.pdf> [password]");
  process.exit(2);
}
const values = JSON.parse(fs.readFileSync(valuesFile, "utf8"));

const { doc } = await openDocument(file, password);
const widgets = await widgetData(doc);
const byName = groupByName(widgets);
const byId = new Map(widgets.map(w => [w.id, w]));
const storage = doc.annotationStorage;
const targets = []; // { id, fieldName, value }
const unmatched = [];

function set(w, value) {
  storage.setValue(w.id, { value });
  targets.push({ id: w.id, fieldName: w.fieldName, value });
}

for (const [key, value] of Object.entries(values)) {
  if (key.startsWith("id:")) {
    const w = byId.get(key.slice(3));
    if (w) set(w, value); else unmatched.push(key);
    continue;
  }
  const group = byName.get(key);
  if (!group) { unmatched.push(key); continue; }
  for (const w of group) {
    if (w.radioButton) set(w, value === w.buttonValue);
    else if (w.checkBox && typeof value === "string") set(w, w.exportValue === value);
    else set(w, value);
  }
}
if (unmatched.length) {
  console.error("no widget for: " + unmatched.join(", "));
  process.exit(1);
}

const saved = await doc.saveDocument();
fs.writeFileSync(outFile, saved);

const ids = [...new Set(targets.map(t => t.id))];
const before = await readAppearances(new Uint8Array(fs.readFileSync(file)), password, ids);
const after = await readAppearances(new Uint8Array(saved), password, ids);
const widgetsOut = ids.map(id => {
  const w = byId.get(id);
  const t = targets.find(x => x.id === id);
  const b = before[id], a = after[id];
  return {
    id,
    fieldName: w.fieldName,
    fieldType: w.fieldType,
    value: t.value,
    changed: b.apRef !== a.apRef || b.as !== a.as || toJson(b.streams) !== toJson(a.streams),
    as: a.as,
    apRef: a.apRef,
    streams: a.streams,
  };
});
fs.writeFileSync(outFile + ".appearances.json", toJson({ source: file.split(/[\\/]/).pop(), widgets: widgetsOut }) + "\n");
await doc.loadingTask.destroy();
