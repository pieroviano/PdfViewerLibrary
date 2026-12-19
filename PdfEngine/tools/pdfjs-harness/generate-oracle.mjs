// Usage: node generate-oracle.mjs [fields|save|all]
// Regenerates PdfEngine/corpus/pdfjs-oracle:
//   fields/<pdf file name>.json   fields.mjs output for every file of corpus/forms.json and every fixture
//   save/<case>/                  values.json, out.pdf, out.pdf.appearances.json for every fixture and SAVE_CORPUS below
// Corpus PDFs are read from <pdf.js>/test/pdfs (PDFENGINE_PDFJS_DIR), fixtures from pdfjs-oracle/fixtures
// (written by the test PdfJsHarnessTests.ExportFormFixtures).
import fs from "node:fs";
import path from "node:path";
import { spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";
import { pdfjsRoot } from "./lib/setup.mjs";

const here = path.dirname(fileURLToPath(import.meta.url));
const engine = path.resolve(here, "../..");
const oracle = path.join(engine, "corpus", "pdfjs-oracle");
const pdfs = path.join(pdfjsRoot(), "test", "pdfs");
const mode = process.argv[2] || "all";

// Small, readable corpus forms for the save oracles (text, choice, button and encrypted variety).
const SAVE_CORPUS = [
  "annotation-text-widget.pdf",
  "annotation-choice-widget.pdf",
  "annotation-button-widget.pdf",
  "acroform_calculation_order.pdf",
  "issue16067.pdf",
  "crypt_filters.pdf",
  "opt_demo.pdf",
  "secHandler.pdf",
  "js-colors.pdf",
  "issue13003.pdf",
  "issue14023.pdf",
  "issue9972-1.pdf",
];

function node(script, args, outFile) {
  const r = spawnSync(process.execPath, [path.join(here, script), ...args], { maxBuffer: 1 << 30, encoding: "utf8" });
  if (outFile) fs.writeFileSync(outFile, r.stdout);
  return r;
}

const forms = JSON.parse(fs.readFileSync(path.join(engine, "corpus", "forms.json"), "utf8"));
const fixtures = JSON.parse(fs.readFileSync(path.join(oracle, "fixtures", "fixtures.json"), "utf8")).files;
const sources = [
  ...forms.files.map(f => ({ name: f.name, file: path.join(pdfs, f.name), password: f.password })),
  ...(forms.unreadable || []).map(f => ({ name: f.name, file: path.join(pdfs, f.name), password: f.password })),
  ...fixtures.map(f => ({ name: f.name, file: path.join(oracle, "fixtures", f.name), password: f.password })),
];

if (mode === "fields" || mode === "all") {
  fs.mkdirSync(path.join(oracle, "fields"), { recursive: true });
  for (const s of sources) {
    const args = [s.file];
    if (s.password) args.push(s.password);
    const r = node("fields.mjs", args, path.join(oracle, "fields", s.name + ".json"));
    console.error(`fields ${s.name}: ${r.status === 0 ? "ok" : "error"}`);
  }
}

if (mode === "save" || mode === "all") {
  const cases = [
    ...fixtures.map(f => ({ id: f.name.replace(/\.pdf$/, ""), file: path.join(oracle, "fixtures", f.name), password: f.password })),
    ...SAVE_CORPUS.map(n => {
      const e = forms.files.find(f => f.name === n);
      return e ? { id: n.replace(/\.pdf$/, ""), file: path.join(pdfs, n), password: e.password } : null;
    }).filter(Boolean),
  ];
  for (const c of cases) {
    const dir = path.join(oracle, "save", c.id);
    fs.mkdirSync(dir, { recursive: true });
    const pw = c.password ? [c.password] : [];
    const gen = node("genvalues.mjs", [c.file, ...pw], path.join(dir, "values.json"));
    if (gen.status !== 0) { console.error(`save ${c.id}: genvalues failed: ${gen.stderr.slice(-300)}`); continue; }
    const r = node("save.mjs", [c.file, path.join(dir, "values.json"), path.join(dir, "out.pdf"), ...pw]);
    console.error(`save ${c.id}: ${r.status === 0 ? "ok" : "error " + r.stderr.slice(-300)}`);
  }
}
