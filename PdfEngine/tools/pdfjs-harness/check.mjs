// Usage: node check.mjs <pdf> [password]
// Independent reader check: opens the PDF, walks every page's operator list (display and print intents, with
// annotation appearance streams, AnnotationMode.ENABLE), checks stream /Length values, and prints the field values. Exit code 1 when anything fails
// (an error, or any pdf.js warning other than the known environmental ones).
import { openDocument, capturedLog } from "./lib/setup.mjs";
import fs from "node:fs";
import { fieldObjects, widgetData, toJson } from "./lib/forms.mjs";

const [file, password] = process.argv.slice(2);
if (!file) { console.error("usage: node check.mjs <pdf> [password]"); process.exit(2); }
const errors = [];

/**
 * Structural pass over the raw bytes: pdf.js silently falls back to scanning for "endstream" when /Length is wrong, so
 * check every uncompressed-visible stream: "endstream" must follow start + /Length (after an optional EOL).
 * Returns the last startxref offset too.
 */
function checkStreamLengths(buf, errors) {
  const text = buf.toString("latin1");
  const direct = new Map();
  for (const m of text.matchAll(/(\d+)\s+(\d+)\s+obj\s+(\d+)\s+endobj/g)) direct.set(`${m[1]} ${m[2]}`, Number(m[3]));
  const objRe = /(?<!\d)(\d+)\s+(\d+)\s+obj\b/g;
  const streamRe = /(?<!end)stream(\r\n|\n)/g;
  let m;
  while ((m = objRe.exec(text))) {
    const bodyStart = objRe.lastIndex;
    const endObj = text.indexOf("endobj", bodyStart);
    streamRe.lastIndex = bodyStart;
    const sm = streamRe.exec(text);
    if (!sm || (endObj >= 0 && sm.index > endObj)) continue;
    const dict = text.slice(bodyStart, sm.index).trimEnd();
    if (!dict.endsWith(">>")) continue;
    const start = sm.index + sm[0].length;
    let top = dict.slice(dict.indexOf("<<") + 2, -2);
    const inner = /<<(?:(?!<<|>>)[\s\S])*>>/g;
    while (inner.test(top)) { top = top.replace(inner, " "); inner.lastIndex = 0; }
    const lm = /\/Length\s+(\d+)(?:\s+(\d+)\s+R)?/.exec(top);
    let len = null;
    if (lm) len = lm[2] !== undefined ? direct.get(`${lm[1]} ${lm[2]}`) : Number(lm[1]);
    const label = `object ${m[1]} ${m[2]}`;
    if (len === null || len === undefined) { errors.push(`${label}: stream without a resolvable /Length`); continue; }
    if (!/^(\r\n|\n|\r)?endstream/.test(text.slice(start + len, start + len + 12))) {
      errors.push(`${label}: /Length ${len} does not end at "endstream"`);
      objRe.lastIndex = Math.max(objRe.lastIndex, start);
      continue;
    }
    objRe.lastIndex = start + len;
  }
  const sx = [...text.matchAll(/startxref\s+(\d+)/g)];
  return sx.length ? Number(sx[sx.length - 1][1]) : null;
}
// Environmental warnings (no canvas, qcms wasm not wired) and fonts a source file leaves unembedded: they say nothing
// about the writer.
const IGNORED = /@napi-rs\/canvas|DOMMatrix|Path2D|WasmLoader|Push buttons without action dictionaries|is not available -- attempting to fallback|No ICC color space support|_getAppearance: OffscreenCanvas is not supported/i;
const result = { ok: false, numPages: 0, pages: [], fields: null, warnings: [] };
try {
  result.lastStartXRef = checkStreamLengths(fs.readFileSync(file), errors);
  const { api, doc } = await openDocument(file, password, { verbosity: 1, stopAtErrors: true });
  result.numPages = doc.numPages;
  for (let n = 1; n <= doc.numPages; n++) {
    const page = await doc.getPage(n);
    const entry = { page: n, operators: {} };
    for (const [name, intent] of [["display", "display"], ["print", "print"]]) {
      try {
        const ol = await page.getOperatorList({ intent, annotationMode: api.AnnotationMode.ENABLE });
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
