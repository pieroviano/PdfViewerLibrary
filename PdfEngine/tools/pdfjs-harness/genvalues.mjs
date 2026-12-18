// Usage: node genvalues.mjs <pdf> [password]
// Prints a values.json (see save.mjs) that sets every writable text, choice, check box and radio field to a new value:
// Latin-1 text, a long text for multiline wrapping, digits for comb, a value outside the list for editable combos.
import { openDocument } from "./lib/setup.mjs";
import { widgetData, groupByName } from "./lib/forms.mjs";

const [file, password] = process.argv.slice(2);
const { doc } = await openDocument(file, password);
const widgets = await widgetData(doc);
const values = {};
const LONG = "The quick brown fox jumps over the lazy dog. Pack my box with five dozen liquor jugs. " +
  "How vexingly quick daft zebras jump!\nSecond paragraph after a line break, with more words to wrap.";
for (const [name, group] of groupByName(widgets)) {
  const w = group[0];
  if (group.some(x => x.readOnly) || w.pushButton) continue;
  if (w.fieldType === "Tx") {
    let v;
    if (w.comb) v = "A1B2C3D4E5F6G7H8I9".slice(0, w.maxLen || 8);
    else if (w.multiLine) v = LONG;
    else v = "Caf\u00e9 \u00dcber \u00f1 \u00a35 \u00bd";
    if (w.maxLen && v.length > w.maxLen) v = v.slice(0, w.maxLen);
    values[name] = v;
  } else if (w.fieldType === "Ch") {
    const opts = (w.options || []).map(o => o.exportValue);
    const cur = Array.isArray(w.fieldValue) ? w.fieldValue : [w.fieldValue];
    if (w.combo && (w.fieldFlags & 0x40000)) values[name] = "Not in the list \u00e9";
    else if (w.combo) values[name] = opts.find(o => !cur.includes(o)) ?? opts[0];
    else if (w.multiSelect) values[name] = opts.slice(0, 2);
    else values[name] = opts.find(o => !cur.includes(o)) ?? opts[0];
    if (values[name] === undefined) delete values[name];
  } else if (w.fieldType === "Btn" && w.checkBox) {
    values[name] = w.fieldValue !== w.exportValue;
  } else if (w.fieldType === "Btn" && w.radioButton) {
    const b = group.map(x => x.buttonValue).find(v => v !== w.fieldValue);
    if (b !== undefined) values[name] = b;
  }
}
process.stdout.write(JSON.stringify(values, null, 2) + "\n");
await doc.loadingTask.destroy();
