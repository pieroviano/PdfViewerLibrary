// Ported from pdf.js src/core/evaluator_utils.js (getMarkedContentProps, parseMarkedContentProps,
// _parseVisibilityExpression) (PDF.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0.
// Copyright Mozilla Foundation. Part of PdfViewerLibrary.Engine, the C# PDF engine.
//
// The evaluator does not decide visibility (the document's optional content configuration, /OCProperties, is applied by
// the consumer of the operator list, as in pdf.js). The structures below carry the optional content membership of a
// marked content sequence, image or form.
using System.Collections.Generic;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Evaluator
{
    /// <summary>
    /// The optional content of a beginMarkedContentProps "OC" operation: an optional content group ("OCG", with
    /// <see cref="Id"/>) or membership dictionary ("OCMD": <see cref="Id"/>, or <see cref="Ids"/> and <see cref="Policy"/>,
    /// or a visibility <see cref="Expression"/>).
    /// </summary>
    public sealed class OptionalContentProps
    {
        /// <summary>"OCG" or "OCMD".</summary>
        public string Type { get; set; }

        /// <summary>The object id of the group (the reference string, e.g. "12R").</summary>
        public string Id { get; set; }

        /// <summary>The group ids of an OCMD with an /OCGs array or dictionary.</summary>
        public List<string> Ids { get; set; }

        /// <summary>The OCMD /P policy name, or null.</summary>
        public string Policy { get; set; }

        /// <summary>
        /// The OCMD /VE expression: a list whose first entry is the operator name ("And", "Or", "Not") followed by group
        /// ids (strings) and nested lists.
        /// </summary>
        public List<object> Expression { get; set; }
    }

    internal static class EvaluatorUtils
    {
        private static void ParseVisibilityExpression(IXRef xref, List<object> array, int nestingCounter, List<object> currentResult)
        {
            const int MaxNesting = 10;
            if (++nestingCounter > MaxNesting)
            {
                PdfLog.Warn("Visibility expression is too deeply nested");
                return;
            }
            int length = array.Count;
            var op = length > 0 ? xref.FetchIfRef(array[0]) as Name : null;
            if (length < 2 || op == null)
            {
                PdfLog.Warn("Invalid visibility expression");
                return;
            }
            switch (op.Value)
            {
                case "And":
                case "Or":
                case "Not":
                    currentResult.Add(op.Value);
                    break;
                default:
                    PdfLog.Warn("Invalid operator " + op.Value + " in visibility expression");
                    return;
            }
            for (int i = 1; i < length; i++)
            {
                object raw = array[i];
                object obj = xref.FetchIfRef(raw);
                var nested = obj as List<object>;
                if (nested != null)
                {
                    var nestedResult = new List<object>();
                    currentResult.Add(nestedResult);
                    // Recursively parse a subarray.
                    ParseVisibilityExpression(xref, nested, nestingCounter, nestedResult);
                }
                else if (raw is Ref)
                {
                    // Reference to an OCG dictionary.
                    currentResult.Add(raw.ToString());
                }
            }
        }

        public static Dict GetMarkedContentProps(object props, Dict resources)
        {
            var name = props as Name;
            if (name != null)
            {
                var properties = resources.Get("Properties") as Dict;
                props = properties != null ? properties.Get(name.Value) : null;
            }
            return props as Dict;
        }

        public static OptionalContentProps ParseMarkedContentProps(IXRef xref, object contentProperties, Dict resources)
        {
            Dict optionalContent = GetMarkedContentProps(contentProperties, resources);
            if (optionalContent == null)
            {
                throw new FormatError("Optional content properties malformed.");
            }

            var typeName = optionalContent.Get("Type") as Name;
            string optionalContentType = typeName != null ? typeName.Value : null;
            if (optionalContentType == "OCG")
            {
                return new OptionalContentProps { Type = optionalContentType, Id = optionalContent.ObjId };
            }
            if (optionalContentType == "OCMD")
            {
                var expression = optionalContent.Get("VE") as List<object>;
                if (expression != null)
                {
                    var result = new List<object>();
                    ParseVisibilityExpression(xref, expression, 0, result);
                    if (result.Count > 0)
                    {
                        return new OptionalContentProps { Type = "OCMD", Expression = result };
                    }
                }

                object optionalContentGroups = optionalContent.Get("OCGs");
                var groupsArray = optionalContentGroups as List<object>;
                var groupsDict = optionalContentGroups as Dict;
                if (groupsArray != null || groupsDict != null)
                {
                    var groupIds = new List<string>();
                    if (groupsArray != null)
                    {
                        foreach (object ocg in groupsArray)
                        {
                            groupIds.Add(ocg == null ? "null" : ocg.ToString());
                        }
                    }
                    else
                    {
                        // Dictionary, just use the obj id.
                        groupIds.Add(groupsDict.ObjId);
                    }
                    var p = optionalContent.Get("P") as Name;

                    return new OptionalContentProps
                    {
                        Type = optionalContentType,
                        Ids = groupIds,
                        Policy = p != null ? p.Value : null,
                        Expression = null,
                    };
                }
                if (optionalContentGroups is Ref)
                {
                    return new OptionalContentProps { Type = optionalContentType, Id = optionalContentGroups.ToString() };
                }
            }
            return null;
        }
    }
}
