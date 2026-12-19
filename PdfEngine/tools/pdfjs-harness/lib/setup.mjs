// Loads the pdf.js sources (the read-only submodule) in plain Node, without npm dependencies or a build.
// Bare-specifier aliases that pdf.js's gulp build normally rewrites are resolved by a hook instead.
import { registerHooks } from "node:module";
import { pathToFileURL, fileURLToPath } from "node:url";
import fs from "node:fs";
import path from "node:path";

const here = path.dirname(fileURLToPath(import.meta.url));
const engineDir = path.resolve(here, "../../..");

/** Root of the pdf.js checkout: PDFENGINE_PDFJS_DIR, else PdfEngine/external/pdf.js. */
export function pdfjsRoot() {
  const dir = process.env.PDFENGINE_PDFJS_DIR || path.join(engineDir, "external", "pdf.js");
  if (!fs.existsSync(path.join(dir, "src", "pdf.js"))) {
    throw new Error(`pdf.js sources not found at "${dir}" (set PDFENGINE_PDFJS_DIR)`);
  }
  return dir;
}

// Shim of the build-time PDFJSDev macro: the src tree only runs unbuilt when PDFJSDev is undefined, but its Node
// branch (api.js, PDFWorker) then reads PDFJSDev.test("LIB"). Emulates the generic/testing library build.
const FLAGS = new Set(["GENERIC", "TESTING", "LIB"]);
globalThis.PDFJSDev = {
  test: expr => String(expr).split("||").some(t => FLAGS.has(t.trim())),
  eval: name => (name === "BUNDLE_VERSION" || name === "BUNDLE_BUILD" ? "dev" : ""),
};

// Node 26 (V8) has no Math.sumPrecise yet; pdf.js uses it when writing appearance streams. Exact summation
// (Shewchuk partials, as Python's math.fsum) so results match a runtime that has it.
if (typeof Math.sumPrecise !== "function") {
  Math.sumPrecise = function sumPrecise(values) {
    const partials = [];
    let special = 0;
    for (let x of values) {
      if (typeof x !== "number") throw new TypeError("Math.sumPrecise: not a number");
      if (!Number.isFinite(x)) { special += x; continue; }
      let i = 0;
      for (let y of partials) {
        if (Math.abs(x) < Math.abs(y)) [x, y] = [y, x];
        const hi = x + y, lo = y - (hi - x);
        if (lo) partials[i++] = lo;
        x = hi;
      }
      partials.length = i;
      partials.push(x);
    }
    if (special !== 0) return special;
    if (partials.length === 0) return -0;
    let total = 0;
    for (const p of partials.reverse()) total += p;
    return total;
  };
}

const root = pdfjsRoot();
const src = path.join(root, "src");
const aliases = {
  "pdfjs-lib": "src/pdf.js",
  "display-binary_data_factory": "src/display/binary_data_factory.js",
  "display-network_stream": "src/display/network_stream.js",
  "display-node_utils": "src/display/node_utils.js",
};
registerHooks({
  resolve(specifier, context, nextResolve) {
    if (aliases[specifier]) {
      return { url: pathToFileURL(path.join(root, aliases[specifier])).href, shortCircuit: true };
    }
    return nextResolve(specifier, context);
  },
});

// pdf.js src has no OffscreenCanvas in Node: this disables FakeUnicodeFont and image decoding via canvas.
// Standard font data (Hellbox *.hbgd, unicode.bin) and the Hellbox wasm live in external/hellbox, as in pdf.js's own
// Node unit tests (test/unit/test_utils.js). The Node factory reads them with fs.readFile, so these are plain
// absolute paths with a trailing slash, not file: URLs. The other wasm decoders (openjpeg, jbig2, qcms) are in their own
// external/<name>/ folders and are not wired up: the harness has no use for them.
const slashDir = d => d.replace(/\\/g, "/") + "/"; // pdf.js demands a trailing "/"
const hellboxDir = path.join(root, "external", "hellbox");
export const standardFontDataUrl = fs.existsSync(hellboxDir) ? slashDir(hellboxDir) : null;
export const wasmUrl = standardFontDataUrl;
export const cMapUrl = slashDir(path.join(root, "external", "bcmaps"));

export async function importSrc(rel) {
  return import(pathToFileURL(path.join(src, rel)).href);
}

// pdf.js logs its warnings (and the missing optional canvas package) with console.log: keep stdout for the JSON.
// Every line is also kept in capturedLog so check.mjs can inspect the warnings.
export const capturedLog = [];
console.log = (...a) => { capturedLog.push(a.join(" ")); console.error(...a); };
const origWarn = console.warn;
console.warn = (...a) => { capturedLog.push(a.join(" ")); origWarn.apply(console, a); };

export function parseArgs(argv) {
  return argv.slice(2);
}

/** Opens a PDF through the real pdf.js API with the fake (in-thread) worker. */
export async function openDocument(file, password, options) {
  const api = await importSrc("pdf.js");
  // Run the worker code in-thread (pdf.js's fake worker) without going through a worker bundle.
  const worker = await importSrc("core/worker.js");
  globalThis.pdfjsWorker = { WorkerMessageHandler: worker.WorkerMessageHandler };
  const data = new Uint8Array(fs.readFileSync(file));
  const params = {
    data,
    verbosity: 0,
    ...options,
    useSystemFonts: false,
    disableFontFace: true,
    isEvalSupported: false,
    standardFontDataUrl,
    wasmUrl,
    cMapUrl,
    cMapPacked: true,
  };
  if (password) params.password = password;
  const task = api.getDocument(params);
  const doc = await task.promise;
  return { api, doc };
}

/** JSON replacer for pdf.js values (Map, typed arrays, Infinity). */
export function jsonReplacer(_k, v) {
  if (v instanceof Map) return Object.fromEntries(v);
  if (ArrayBuffer.isView(v)) return Array.from(v);
  if (typeof v === "number" && !Number.isFinite(v)) return String(v);
  return v;
}
