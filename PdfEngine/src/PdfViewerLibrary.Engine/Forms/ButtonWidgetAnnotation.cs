// Ported from pdf.js src/core/annotation.js (ButtonWidgetAnnotation: constructor, _processCheckBox,
// _processRadioButton, _processPushButton, _getOnStateName, _getOptInfo, _getExportValue, _getExportValueForOptIndex,
// getFieldObject) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
// Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// Left out: the checked/unchecked appearance selection and generation (fallback ZapfDingbats font, /MK /CA marks),
// saving, and the push button actions, URL and destinations.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using PdfViewerLibrary.Engine.Core;
using PdfViewerLibrary.Engine.Document;

namespace PdfViewerLibrary.Engine.Forms
{
    /// <summary>A check box, radio button or push button widget (/FT /Btn).</summary>
    public sealed class ButtonWidgetAnnotation : WidgetAnnotation
    {
        private static readonly Regex CanonicalIndex = new Regex("^(0|[1-9][0-9]{0,8})$", RegexOptions.ECMAScript);

        private string _onStateName;

        internal ButtonWidgetAnnotation(Page page, Dict dict, Ref annotRef, string id, AcroForm form)
            : base(page, dict, annotRef, id, form)
        {
            bool isRadio = HasFieldFlag(AnnotationFieldFlag.Radio);
            bool isPushButton = HasFieldFlag(AnnotationFieldFlag.PushButton);
            CheckBox = !isRadio && !isPushButton;
            RadioButton = isRadio && !isPushButton;
            PushButton = isPushButton;

            if (CheckBox) ProcessCheckBox();
            else if (RadioButton) ProcessRadioButton();
            else if (PushButton) ProcessPushButton();
            else PdfLog.Warn("Invalid field flags for button widget annotation");
        }

        public override AcroFormFieldKind Kind
        {
            get { return CheckBox ? AcroFormFieldKind.CheckBox : RadioButton ? AcroFormFieldKind.RadioButton : AcroFormFieldKind.PushButton; }
        }

        public bool CheckBox { get; private set; }

        public bool RadioButton { get; private set; }

        public bool PushButton { get; private set; }

        /// <summary>A push button without an action (/A, /AA) that only shows its tooltip.</summary>
        public bool IsTooltipOnly { get; private set; }

        /// <summary>The value of a check box when it is on (its "on" appearance state, or the /Opt entry for it).</summary>
        public string ExportValue { get; private set; }

        /// <summary>The value of a radio button when it is selected (its "on" appearance state, or the /Opt entry for it); null otherwise.</summary>
        public string ButtonValue { get; private set; }

        /// <summary>The name of the appearance state that shows the widget as on (the first /AP /N key but /Off), or null.</summary>
        public string OnStateName { get { return _onStateName; } }

        /// <summary>The parent reference of a radio button, or null.</summary>
        public Ref ParentRef { get; private set; }

        /// <summary>Whether the widget is on: the field value equals the export value (check box) or button value (radio button).</summary>
        public bool IsChecked
        {
            get { return FieldValue is string && (string)FieldValue == (CheckBox ? ExportValue : ButtonValue); }
        }

        private void ProcessCheckBox()
        {
            var customAppearance = Dict.Get("AP") as Dict;
            // Without a state dictionary a default appearance is synthesized when drawing.
            var normalAppearance = customAppearance != null ? customAppearance.Get("N") as Dict : null;

            // pdf.js bug 1722036: if there is an /AS and a /V, take /AS.
            var asValue = DecodeFormValue(Dict.Get("AS")) as string;
            if (asValue != null) FieldValue = asValue;

            // The value is the "on" state when it is set and not "Off", even when it is an array (JavaScript semantics:
            // only a string can be found in the state list).
            object fieldValue = FieldValue;
            object yes = fieldValue != null && !(fieldValue is string && (string)fieldValue == "Off") ? fieldValue : "Yes";
            string yesName = yes as string;

            // The keys are names: they are not decoded.
            var exportValues = new List<object>();
            if (normalAppearance != null)
            {
                foreach (string key in normalAppearance.GetKeys()) exportValues.Add(key);
            }
            if (exportValues.Count == 0)
            {
                exportValues.Add("Off");
                exportValues.Add(yes);
            }
            else if (exportValues.Count == 1)
            {
                if ((string)exportValues[0] == "Off") exportValues.Add(yes);
                else exportValues.Insert(0, "Off");
            }
            else if (yesName != null && exportValues.Contains(yesName))
            {
                exportValues.Clear();
                exportValues.Add("Off");
                exportValues.Add(yes);
            }
            else
            {
                object otherYes = null;
                foreach (object v in exportValues)
                {
                    if ((string)v != "Off")
                    {
                        otherYes = v;
                        break;
                    }
                }
                exportValues.Clear();
                exportValues.Add("Off");
                exportValues.Add(otherYes);
            }

            object onState = exportValues[1];
            _onStateName = onState as string;

            OptInfo optInfo = GetOptInfo(_onStateName, Inherit("Opt"));
            object exportValue = GetExportValue(onState, optInfo);
            ExportValue = exportValue as string;

            // A /V that names a state without appearance is not used (pdf.js bug1720411.pdf: an empty name).
            if (!exportValues.Contains(FieldValue) && !Equals(FieldValue, exportValue)) FieldValue = "Off";
            FieldValue = GetExportValue(FieldValue, optInfo);
            DefaultFieldValue = GetExportValue(DefaultFieldValue, optInfo);
            if (DefaultFieldValue == null) DefaultFieldValue = "Off";
        }

        private void ProcessRadioButton()
        {
            ButtonValue = null;

            // The parent's /V is the name of the "on" state of the radio button that is selected.
            var fieldParent = Dict.Get("Parent") as Dict;
            if (fieldParent != null)
            {
                ParentRef = Dict.GetRaw("Parent") as Ref;
                var parentValue = fieldParent.Get("V") as Name;
                if (parentValue != null) FieldValue = DecodeFormValue(parentValue);
            }

            // The button's value corresponds to its appearance state.
            var appearanceStates = Dict.Get("AP") as Dict;
            if (appearanceStates == null) return;
            var normalAppearance = appearanceStates.Get("N") as Dict;
            if (normalAppearance == null) return;
            string onState = null;
            foreach (string key in normalAppearance.GetKeys())
            {
                if (key != "Off")
                {
                    onState = key;
                    break;
                }
            }
            _onStateName = onState;

            OptInfo optInfo = GetOptInfo(onState, Inherit("Opt"));
            ButtonValue = GetExportValue(onState, optInfo) as string;
            FieldValue = GetExportValue(FieldValue, optInfo);
            DefaultFieldValue = GetExportValue(DefaultFieldValue, optInfo);
            if (DefaultFieldValue == null) DefaultFieldValue = "Off";
        }

        private void ProcessPushButton()
        {
            if (!Dict.Has("A") && !Dict.Has("AA") && AlternativeText.Length == 0)
            {
                PdfLog.Warn("Push buttons without action dictionaries are not supported");
                return;
            }
            IsTooltipOnly = !Dict.Has("A") && !Dict.Has("AA");
        }

        public override FieldObject GetFieldObject()
        {
            string type = "button";
            object exportValues = null;
            if (CheckBox)
            {
                type = "checkbox";
                exportValues = ExportValue;
            }
            else if (RadioButton)
            {
                type = "radiobutton";
                exportValues = ButtonValue;
            }
            FieldObject o = NewFieldObject(type);
            o.Value = IsTruthy(FieldValue) ? FieldValue : "Off";
            o.DefaultValue = DefaultFieldValue;
            o.ExportValues = exportValues;
            return o;
        }

        private sealed class OptInfo
        {
            public int? CurrentIndex;
            public List<object> Opt;
            public Dictionary<string, int> StateToIndex;
        }

        // The "on" state of a button dictionary: the first /AP /N key other than /Off.
        private static string GetOnStateName(Dict dict)
        {
            var appearanceStates = dict.Get("AP") as Dict;
            if (appearanceStates == null) return null;
            var normalAppearance = appearanceStates.Get("N") as Dict;
            if (normalAppearance == null) return null;
            foreach (string key in normalAppearance.GetKeys())
            {
                if (key != "Off") return key;
            }
            return null;
        }

        // The export values of /Opt are ordered like the /Kids of the parent field.
        private OptInfo GetOptInfo(string onState, object optObject)
        {
            var opt = optObject as List<object>;
            if (opt == null) return null;
            var stateToIndex = new Dictionary<string, int>();
            int? currentIndex = null;

            var fieldParent = Dict.Get("Parent") as Dict;
            var kids = fieldParent != null ? fieldParent.Get("Kids") as List<object> : null;
            if (kids != null)
            {
                int count = Math.Min(kids.Count, opt.Count);
                for (int i = 0; i < count; i++)
                {
                    object kid = kids[i];
                    var kidRef = kid as Ref;
                    if (kidRef != null && Ref != null && Primitives.IsRefsEqual(kidRef, Ref)) currentIndex = i;

                    var kidDict = Page.Xref.FetchIfRef(kid) as Dict;
                    if (kidDict == null) continue;
                    if (ReferenceEquals(kidDict, Dict)) currentIndex = i;

                    string kidOnState = GetOnStateName(kidDict);
                    if (kidOnState != null && !stateToIndex.ContainsKey(kidOnState)) stateToIndex[kidOnState] = i;
                }
            }
            else if (opt.Count == 1 && onState != null)
            {
                // A single widget is sometimes used as its own field dictionary.
                currentIndex = 0;
                stateToIndex[onState] = 0;
            }
            return new OptInfo { CurrentIndex = currentIndex, Opt = opt, StateToIndex = stateToIndex };
        }

        private string GetExportValueForOptIndex(int index, List<object> opt)
        {
            if (index >= 0 && index < opt.Count)
            {
                return DecodeFormValue(Page.Xref.FetchIfRef(opt[index])) as string;
            }
            return null;
        }

        // The appearance state is a name; its real export value can be overridden by the /Opt array.
        private object GetExportValue(object stateObject, OptInfo optInfo)
        {
            var state = stateObject as string;
            if (optInfo == null || state == null || state == "Off") return stateObject;

            if (state == _onStateName && optInfo.CurrentIndex.HasValue)
            {
                string exportValue = GetExportValueForOptIndex(optInfo.CurrentIndex.Value, optInfo.Opt);
                if (exportValue != null) return exportValue;
            }

            int stateIndex;
            if (optInfo.StateToIndex.TryGetValue(state, out stateIndex))
            {
                string exportValue = GetExportValueForOptIndex(stateIndex, optInfo.Opt);
                if (exportValue != null) return exportValue;
            }

            if (CanonicalIndex.IsMatch(state))
            {
                int index = int.Parse(state, System.Globalization.CultureInfo.InvariantCulture);
                string exportValue = GetExportValueForOptIndex(index, optInfo.Opt);
                return !string.IsNullOrEmpty(exportValue) ? exportValue : state;
            }
            return state;
        }
    }
}
