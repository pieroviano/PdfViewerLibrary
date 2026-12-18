import { pathToFileURL } from "url";
// The pdf.js submodule (PdfEngine/external/pdf.js).
const root = new URL("../../../external/pdf.js/src/", import.meta.url).pathname.replace(/^\/([A-Za-z]:)/, "$1");
const cs = await import(pathToFileURL(root + "core/colorspace.js").href);
const js = await import(pathToFileURL(root + "core/postscript/js_evaluator.js").href);
const { CalGrayCS, CalRGBCS, LabCS, DeviceCmykCS, DeviceGrayCS, DeviceRgbCS } = cs;

const out = {};
// deterministic pseudo random
let seed = 12345;
const rnd = () => (seed = (seed * 1103515245 + 12345) & 0x7fffffff) / 0x7fffffff;

function items(csObj, name, n, mk) {
  const list = [];
  for (let i = 0; i < n; i++) {
    const src = mk();
    const r = csObj.getRgb(src, 0);
    list.push([src, Array.from(r)]);
  }
  out[name] = list;
}
const f = x => Math.round(x * 1000) / 1000;
const cmyk = new DeviceCmykCS();
items(cmyk, "cmyk", 30, () => [f(rnd()), f(rnd()), f(rnd()), f(rnd())]);
const calgray = new CalGrayCS([0.9505, 1, 1.089], null, 2.2);
items(calgray, "calgray", 20, () => [f(rnd())]);
const calrgbA = new CalRGBCS([0.9505, 1, 1.089], null, [1.8, 1.8, 1.8], [0.4497, 0.2446, 0.0252, 0.3163, 0.672, 0.1412, 0.1845, 0.0833, 0.9227]);
items(calrgbA, "calrgbA", 30, () => [f(rnd()), f(rnd()), f(rnd())]);
const calrgbB = new CalRGBCS([0.9642, 1, 0.8249], [0.02, 0.02, 0.02], [2.2, 2.2, 2.2], [0.4361, 0.2225, 0.0139, 0.3851, 0.7169, 0.0971, 0.1431, 0.0606, 0.7141]);
items(calrgbB, "calrgbB", 30, () => [f(rnd()), f(rnd()), f(rnd())]);
const labD65 = new LabCS([0.9505, 1, 1.089], null, [-100, 100, -100, 100]);
items(labD65, "labD65", 30, () => [f(rnd() * 100), f(rnd() * 200 - 100), f(rnd() * 200 - 100)]);
const labD50 = new LabCS([0.9642, 1, 0.8249], null, [-128, 127, -128, 127]);
items(labD50, "labD50", 30, () => [f(rnd() * 100), f(rnd() * 255 - 128), f(rnd() * 255 - 128)]);

// getRgbBuffer 8-bit for CalRGB/Lab/CMYK
function buf(csObj, name, n, nc) {
  const src = new Uint8Array(n * nc);
  for (let i = 0; i < src.length; i++) src[i] = Math.floor(rnd() * 256);
  const dest = new Uint8ClampedArray(n * 4);
  csObj.getRgbBuffer(src, 0, n, dest, 0, 8, 1);
  out[name] = { src: Array.from(src), dest: Array.from(dest) };
}
buf(calrgbA, "bufCalRGB", 12, 3);
buf(labD65, "bufLab", 12, 3);
buf(cmyk, "bufCmyk", 12, 4);
buf(calgray, "bufCalGray", 12, 1);

// PostScript programs through the interpreter
const progs = [
  ["{ add }", [0, 1, 0, 1], [0, 2], [0.3, 0.7]],
  ["{ dup mul }", [0, 1], [0, 1], [0.5]],
  ["{ exch div }", [0, 10, 0, 10], [0, 10], [1, 2]],
  ["{ idiv }", [0, 10, 1, 10], [0, 10], [7, 2]],
  ["{ 1 idiv }", [-10, 10], [-10, 10], [-2.5]],
  ["{ mod }", [0, 10, 1, 10], [0, 10], [7, 3]],
  ["{ -7 3 mod }", [0, 1], [-10, 10], [0]],
  ["{ 1.7 add cvi }", [0, 2], [0, 4], [0.5]],
  ["{ 1e10 mul cvi }", [-4, 4], [-1e12, 1e12], [1]],
  ["{ 1e10 mul cvi }", [-4, 4], [-1e12, 1e12], [-1]],
  ["{ 1e300 mul 1e300 mul cvi }", [-4, 4], [-1e12, 1e12], [1]],
  ["{ sqrt cvi }", [-4, 4], [-10, 10], [-4]],
  ["{ round }", [-2, 2], [-2, 2], [0.5]],
  ["{ round }", [-2, 2], [-2, 2], [-0.5]],
  ["{ round }", [-2, 2], [-2, 2], [-1.5]],
  ["{ truncate }", [-2, 2], [-2, 2], [-1.9]],
  ["{ ln }", [0.001, 10], [-10, 10], [2.718281828459045]],
  ["{ log }", [0.001, 1000], [-3, 3], [100]],
  ["{ exp }", [0, 10, 0, 10], [0, 2000], [2, 10]],
  ["{ -1 exp }", [0, 10], [0, 10], [0]],
  ["{ 0.25 exp }", [0, 16], [0, 2], [16]],
  ["{ sin }", [-360, 360], [-1, 1], [90]],
  ["{ cos }", [-360, 360], [-1, 1], [60]],
  ["{ sin }", [0, 400], [-1, 1], [390]],
  ["{ atan }", [-10, 10, -10, 10], [0, 360], [1, 1]],
  ["{ atan }", [-10, 10, -10, 10], [0, 360], [-1, -1]],
  ["{ 3 bitshift }", [0, 256], [0, 256], [1]],
  ["{ -2 bitshift }", [-256, 256], [-256, 256], [8]],
  ["{ 128 bitshift }", [-1000, 1000], [-1000, 1000], [1]],
  ["{ 5 xor }", [-128, 127], [-128, 127], [3]],
  ["{ 6 and }", [-128, 127], [-128, 127], [3]],
  ["{ 1 copy add }", [0, 1], [0, 2], [0.4]],
  ["{ 1 index add }", [0, 1, 0, 1], [0, 1, 0, 2], [0.3, 0.7]],
  ["{ 2 1 roll }", [0, 1, 0, 1], [0, 1, 0, 1], [0.3, 0.7]],
  ["{ 3 1 roll }", [0, 1, 0, 1, 0, 1], [0, 1, 0, 1, 0, 1], [0.1, 0.2, 0.3]],
  ["{ 3 -1 roll }", [0, 1, 0, 1, 0, 1], [0, 1, 0, 1, 0, 1], [0.1, 0.2, 0.3]],
  ["{ dup dup dup dup }", [0, 1], [0, 1, 0, 1, 0, 1, 0, 1, 0, 1], [0.5]],
  ["{ dup 0.5 gt { 2 mul } { 0.5 mul } ifelse }", [0, 1], [0, 2], [0.8]],
  ["{ dup 0.5 gt { 2 mul } { 0.5 mul } ifelse }", [0, 1], [0, 2], [0.2]],
  ["{ 1 2 3 }", [0, 1], [0, 10, 0, 10], [0.5]],
  ["{ add }", [0, 1, 0, 1], [0, 0.5], [0.4, 0.4]],
  ["{ pop 0 not }", [-8, 8], [-8, 8], [0]],
  ["{ pop 1 not }", [-8, 8], [-8, 8], [0]],
  ["{ pop false not }", [-8, 8], [-8, 8], [0]],
  ["{ 0.5 lt not }", [-8, 8], [-8, 8], [0]],
  ["{ pop 1 2 or not }", [-8, 8], [-8, 8], [0]],
  ["{ pop true false or not }", [-8, 8], [-8, 8], [0]],
  ["{ pop 0 false exch not exch pop }", [-8, 8], [-8, 8], [0]],
  ["{ pop false 0 exch not exch pop }", [-8, 8], [-8, 8], [0]],
  ["{ pop false 0 index not exch pop }", [-8, 8], [-8, 8], [0]],
  ["{ pop false 0 0 3 2 roll not 3 1 roll pop pop }", [-8, 8], [-8, 8], [0]],
  ["{ pop 0 false eq }", [0, 1], [0, 1], [0.5]],
  ["{ pop 1 true ne }", [0, 1], [0, 1], [0.5]],
  ["{ dup 0.5 gt true eq exch pop }", [0, 1], [0, 1], [0.7]],
  ["{ dup 0.6 gt { true } { 0 } ifelse not exch pop }", [0, 1], [-1, 1], [0.5]],
  ["{ dup 0.6 gt { true } { 0 } ifelse not exch pop }", [0, 1], [-1, 1], [0.7]],
  ["{ add add pop pop pop pop 7 }", [0, 1], [0, 10], [0.5]],
  ["{ pop pop pop 3 }", [0, 1], [0, 10], [0.5]],
  ["{ 5 index }", [0, 1], [0, 10], [0.5]],
  ["{ -1 index }", [0, 1], [0, 10], [0.5]],
  ["{ 99 copy }", [0, 1], [0, 1, 0, 1, 0, 1], [0.5]],
  ["{ 2 copy 3 1 roll 4 2 roll }", [0, 1, 0, 1], [0, 1, 0, 1, 0, 1, 0, 1], [0.25, 0.75]],
  ["{ dup 0 ge { dup 1 sub abs 0.005 lt { pop 0.934 0.1935 0.1406 -5 } if } if 0 ge { 1 0 0 } if }", [0, 1], [0, 1, 0, 1, 0, 1], [0.5]],
  ["{ dup 0 ge { dup 1 sub abs 0.005 lt { pop 0.934 0.1935 0.1406 -5 } if } if 0 ge { 1 0 0 } if }", [0, 1], [0, 1, 0, 1, 0, 1], [1]],
  ["{ dup 1 exch sub exch dup 0.5 mul 0.5 add exch 0.3 mul 0.6 add }", [0, 1], [0, 1, 0, 1, 0, 1], [0.3]],
  ["{ 2 index 0.9 mul 2 index 0.1 mul add 2 index 0.8 mul 2 index 0.7 mul 4 index 0.2 mul add 0 7 4 roll pop pop pop }", [0, 1, 0, 1, 0, 1], [0, 1, 0, 1, 0, 1, 0, 1], [0.6387, 0.5995, 0.1571]],
  ["{ 2 mul 1 sub abs sqrt }", [0, 1], [0, 1], [0.3]],
  ["{ 3.7 neg ceiling 2 exch exp }", [0, 1], [0, 100], [0.3]],
  ["{ 7 3 div 7 3 idiv 7 3 mod }", [0, 1], [-10, 10, -10, 10, -10, 10], [0]],
];
out.ps = progs.map(([src, domain, range, args]) => {
  const fn = js.buildPostScriptJsFunction(src, domain, range, true);
  const dest = new Float64Array(range.length >> 1);
  fn(new Float64Array(args), 0, dest, 0);
  return { src, domain, range, args, result: Array.from(dest).map(v => (Number.isNaN(v) ? "NaN" : v)) };
});
console.log(JSON.stringify(out));
