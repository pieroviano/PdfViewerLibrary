import { jsonReplacer } from "./setup.mjs";

const WIDGET_PROPS = [
  "id", "annotationType", "subtype", "fieldName", "fieldType", "fieldValue", "defaultFieldValue", "alternativeText",
  "fieldFlags", "rect", "hidden", "readOnly", "required", "password", "hasAppearance", "annotationFlags",
  "checkBox", "radioButton", "pushButton", "exportValue", "buttonValue", "options", "combo", "multiSelect",
  "editable", "comb", "multiLine", "maxLen", "textAlignment", "doNotScroll", "doNotSpellCheck", "rotation",
  "borderStyle", "color", "backgroundColor", "borderColor", "defaultAppearanceData", "parentType",
];

/** The widget annotation data of every page, as getAnnotations (intent "any") reports it. */
export async function widgetData(doc) {
  const widgets = [];
  for (let n = 1; n <= doc.numPages; n++) {
    const page = await doc.getPage(n);
    const annots = await page.getAnnotations({ intent: "any" });
    for (const a of annots) {
      if (a.subtype !== "Widget") continue;
      const w = { page: n };
      for (const k of WIDGET_PROPS) if (k in a && a[k] !== undefined) w[k] = a[k];
      // pdf.js reports the default appearance only as parsed data (font name/size/color).
      w.defaultAppearance = a.defaultAppearanceData ?? null;
      widgets.push(w);
    }
  }
  return widgets;
}

/** Plain-object form of pdf.js's field objects (full name -> array of getFieldObject() results). */
export async function fieldObjects(doc) {
  const fo = await doc.getFieldObjects();
  return fo ? JSON.parse(JSON.stringify(fo, jsonReplacer)) : null;
}

export function toJson(value) {
  return JSON.stringify(value, jsonReplacer, 2);
}

/** Widgets grouped by full field name. */
export function groupByName(widgets) {
  const map = new Map();
  for (const w of widgets) {
    if (!map.has(w.fieldName)) map.set(w.fieldName, []);
    map.get(w.fieldName).push(w);
  }
  return map;
}
