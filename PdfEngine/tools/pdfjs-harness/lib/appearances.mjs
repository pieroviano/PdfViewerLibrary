// Reads widget appearance streams straight from the pdf.js core objects (LocalPdfManager), without the API layer.
import { importSrc } from "./setup.mjs";

async function openCore(bytes, password) {
  const { LocalPdfManager } = await importSrc("core/pdf_manager.js");
  const manager = new LocalPdfManager({
    source: bytes,
    docId: "harness",
    enableXfa: false,
    evaluatorOptions: { isOffscreenCanvasSupported: false, isImageDecoderSupported: false },
    handler: null,
    password,
  });
  await manager.pdfDocument.parseStartXRef();
  await manager.pdfDocument.parse(false);
  return manager.pdfDocument.xref;
}

/** Annotation id ("12R" or "12R3") -> Ref; null for inline annotations ("annot_..."). */
async function refOf(id) {
  const { Ref } = await importSrc("core/primitives.js");
  const m = /^(\d+)R(\d*)$/.exec(id);
  if (!m) return null;
  return Ref.get(Number(m[1]), m[2] ? Number(m[2]) : 0);
}

/**
 * Appearance of each widget id: { as, apRef, streams: { "<state or ''>": decoded text } }.
 * Streams are decoded with the pdf.js filters (and decrypted) and returned as byte-per-char strings.
 */
export async function readAppearances(bytes, password, ids) {
  const { Dict, Ref, isName } = await importSrc("core/primitives.js");
  const xref = await openCore(bytes, password);
  const out = {};
  for (const id of ids) {
    const ref = await refOf(id);
    if (!ref) { out[id] = { as: null, apRef: null, streams: {}, note: "inline annotation" }; continue; }
    const dict = xref.fetch(ref);
    const entry = { as: null, apRef: null, streams: {} };
    if (dict instanceof Dict) {
      const as = dict.get("AS");
      entry.as = isName(as) ? as.name : null;
      const ap = dict.get("AP");
      const nRaw = ap instanceof Dict ? ap.getRaw("N") : null;
      entry.apRef = nRaw instanceof Ref ? `${nRaw.num}R${nRaw.gen || ""}` : null;
      const n = ap instanceof Dict ? ap.get("N") : null;
      if (n instanceof Dict) {
        for (const key of n.getKeys()) {
          const s = n.get(key);
          if (s && typeof s.getString === "function") entry.streams[key] = s.getString();
        }
      } else if (n && typeof n.getString === "function") {
        entry.streams[""] = n.getString();
      }
    }
    out[id] = entry;
  }
  return out;
}
