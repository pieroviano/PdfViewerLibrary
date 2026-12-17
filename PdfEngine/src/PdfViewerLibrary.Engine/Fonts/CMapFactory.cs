// Ported from pdf.js src/core/cmap.js (project pdf.js, commit 79cabe3657648676ceaeb76d3677fd1abff73e77), Apache-2.0. Copyright Mozilla Foundation.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using PdfViewerLibrary.Engine.Core;

namespace PdfViewerLibrary.Engine.Fonts
{
    /// <summary>Data of a built-in CMap as returned by a fetch callback.</summary>
    public sealed class CMapData
    {
        public CMapData(byte[] data, bool packed)
        {
            Data = data;
            Packed = packed;
        }

        public byte[] Data { get; private set; }
        /// <summary>True for the binary .bcmap format, false for the text CMap format.</summary>
        public bool Packed { get; private set; }
    }

    /// <summary>The built-in CMaps, embedded as .bcmap resources (Adobe CMap resources, BSD-3-Clause; see Fonts/BCMaps/LICENSE).</summary>
    public static class BuiltInCMaps
    {
        private static readonly string[] NameList =
        {
            "Adobe-GB1-UCS2", "Adobe-CNS1-UCS2", "Adobe-Japan1-UCS2", "Adobe-Korea1-UCS2",
            "78-EUC-H", "78-EUC-V", "78-H", "78-RKSJ-H", "78-RKSJ-V", "78-V", "78ms-RKSJ-H", "78ms-RKSJ-V",
            "83pv-RKSJ-H", "90ms-RKSJ-H", "90ms-RKSJ-V", "90msp-RKSJ-H", "90msp-RKSJ-V", "90pv-RKSJ-H", "90pv-RKSJ-V",
            "Add-H", "Add-RKSJ-H", "Add-RKSJ-V", "Add-V",
            "Adobe-CNS1-0", "Adobe-CNS1-1", "Adobe-CNS1-2", "Adobe-CNS1-3", "Adobe-CNS1-4", "Adobe-CNS1-5", "Adobe-CNS1-6",
            "Adobe-GB1-0", "Adobe-GB1-1", "Adobe-GB1-2", "Adobe-GB1-3", "Adobe-GB1-4", "Adobe-GB1-5",
            "Adobe-Japan1-0", "Adobe-Japan1-1", "Adobe-Japan1-2", "Adobe-Japan1-3", "Adobe-Japan1-4", "Adobe-Japan1-5", "Adobe-Japan1-6",
            "Adobe-Korea1-0", "Adobe-Korea1-1", "Adobe-Korea1-2",
            "B5-H", "B5-V", "B5pc-H", "B5pc-V", "CNS-EUC-H", "CNS-EUC-V", "CNS1-H", "CNS1-V", "CNS2-H", "CNS2-V",
            "ETHK-B5-H", "ETHK-B5-V", "ETen-B5-H", "ETen-B5-V", "ETenms-B5-H", "ETenms-B5-V",
            "EUC-H", "EUC-V", "Ext-H", "Ext-RKSJ-H", "Ext-RKSJ-V", "Ext-V",
            "GB-EUC-H", "GB-EUC-V", "GB-H", "GB-V", "GBK-EUC-H", "GBK-EUC-V", "GBK2K-H", "GBK2K-V",
            "GBKp-EUC-H", "GBKp-EUC-V", "GBT-EUC-H", "GBT-EUC-V", "GBT-H", "GBT-V",
            "GBTpc-EUC-H", "GBTpc-EUC-V", "GBpc-EUC-H", "GBpc-EUC-V",
            "H", "HKdla-B5-H", "HKdla-B5-V", "HKdlb-B5-H", "HKdlb-B5-V", "HKgccs-B5-H", "HKgccs-B5-V",
            "HKm314-B5-H", "HKm314-B5-V", "HKm471-B5-H", "HKm471-B5-V", "HKscs-B5-H", "HKscs-B5-V",
            "Hankaku", "Hiragana",
            "KSC-EUC-H", "KSC-EUC-V", "KSC-H", "KSC-Johab-H", "KSC-Johab-V", "KSC-V",
            "KSCms-UHC-H", "KSCms-UHC-HW-H", "KSCms-UHC-HW-V", "KSCms-UHC-V", "KSCpc-EUC-H", "KSCpc-EUC-V",
            "Katakana", "NWP-H", "NWP-V", "RKSJ-H", "RKSJ-V", "Roman",
            "UniCNS-UCS2-H", "UniCNS-UCS2-V", "UniCNS-UTF16-H", "UniCNS-UTF16-V", "UniCNS-UTF32-H", "UniCNS-UTF32-V", "UniCNS-UTF8-H", "UniCNS-UTF8-V",
            "UniGB-UCS2-H", "UniGB-UCS2-V", "UniGB-UTF16-H", "UniGB-UTF16-V", "UniGB-UTF32-H", "UniGB-UTF32-V", "UniGB-UTF8-H", "UniGB-UTF8-V",
            "UniJIS-UCS2-H", "UniJIS-UCS2-HW-H", "UniJIS-UCS2-HW-V", "UniJIS-UCS2-V",
            "UniJIS-UTF16-H", "UniJIS-UTF16-V", "UniJIS-UTF32-H", "UniJIS-UTF32-V", "UniJIS-UTF8-H", "UniJIS-UTF8-V",
            "UniJIS2004-UTF16-H", "UniJIS2004-UTF16-V", "UniJIS2004-UTF32-H", "UniJIS2004-UTF32-V", "UniJIS2004-UTF8-H", "UniJIS2004-UTF8-V",
            "UniJISPro-UCS2-HW-V", "UniJISPro-UCS2-V", "UniJISPro-UTF8-V",
            "UniJISX0213-UTF32-H", "UniJISX0213-UTF32-V", "UniJISX02132004-UTF32-H", "UniJISX02132004-UTF32-V",
            "UniKS-UCS2-H", "UniKS-UCS2-V", "UniKS-UTF16-H", "UniKS-UTF16-V", "UniKS-UTF32-H", "UniKS-UTF32-V", "UniKS-UTF8-H", "UniKS-UTF8-V",
            "V", "WP-Symbol",
        };

        private static readonly HashSet<string> Set = new HashSet<string>(NameList);

        /// <summary>Names of all built-in CMaps (excluding Identity-H/V, which are synthesized).</summary>
        public static IEnumerable<string> Names { get { return NameList; } }

        public static bool Contains(string name) { return Set.Contains(name); }

        /// <summary>Default fetch callback: reads the embedded packed CMap.</summary>
        public static CMapData Fetch(string name)
        {
            string resource = "PdfViewerLibrary.Engine.Fonts.BCMaps." + name + ".bcmap";
            using (System.IO.Stream s = typeof(BuiltInCMaps).Assembly.GetManifestResourceStream(resource))
            {
                if (s == null) throw new PdfException("Unable to load CMap data at: " + resource);
                var ms = new MemoryStream();
                var buf = new byte[16384];
                int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                return new CMapData(ms.ToArray(), true);
            }
        }
    }

    public static class CMapFactory
    {
        private static void ExpectString(object obj)
        {
            if (!(obj is string)) throw new FormatError("Malformed CMap: expected string.");
        }

        private static void ExpectInt(object obj)
        {
            if (!PdfNumber.IsInteger(obj)) throw new FormatError("Malformed CMap: expected int.");
        }

        private static uint StrToInt(string str)
        {
            uint a = 0;
            for (int i = 0; i < str.Length; i++)
            {
                a = unchecked((a << 8) | str[i]);
            }
            return a;
        }

        private static void ParseBfChar(CMap cMap, Lexer lexer)
        {
            while (true)
            {
                object obj = lexer.GetObj();
                if (obj == Primitives.EOF) break;
                if (Primitives.IsCmd(obj, "endbfchar")) return;
                ExpectString(obj);
                uint src = StrToInt((string)obj);
                obj = lexer.GetObj();
                ExpectString(obj);
                cMap.MapOne(src, (string)obj);
            }
        }

        private static void ParseBfRange(CMap cMap, Lexer lexer)
        {
            while (true)
            {
                object obj = lexer.GetObj();
                if (obj == Primitives.EOF) break;
                if (Primitives.IsCmd(obj, "endbfrange")) return;
                ExpectString(obj);
                uint low = StrToInt((string)obj);
                obj = lexer.GetObj();
                ExpectString(obj);
                uint high = StrToInt((string)obj);
                obj = lexer.GetObj();
                if (PdfNumber.IsInteger(obj) || obj is string)
                {
                    string dstLow = obj is string ? (string)obj : ((char)(ushort)(long)PdfNumber.ToDouble(obj)).ToString();
                    cMap.MapBfRange(low, high, dstLow);
                }
                else if (Primitives.IsCmd(obj, "["))
                {
                    obj = lexer.GetObj();
                    var array = new List<object>();
                    while (!Primitives.IsCmd(obj, "]") && obj != Primitives.EOF)
                    {
                        array.Add(obj);
                        obj = lexer.GetObj();
                    }
                    cMap.MapBfRangeToArray(low, high, array);
                }
                else
                {
                    break;
                }
            }
            throw new FormatError("Invalid bf range.");
        }

        private static void ParseCidChar(CMap cMap, Lexer lexer)
        {
            while (true)
            {
                object obj = lexer.GetObj();
                if (obj == Primitives.EOF) break;
                if (Primitives.IsCmd(obj, "endcidchar")) return;
                ExpectString(obj);
                uint src = StrToInt((string)obj);
                obj = lexer.GetObj();
                ExpectInt(obj);
                cMap.MapOne(src, PdfNumber.ToInt(obj));
            }
        }

        private static void ParseCidRange(CMap cMap, Lexer lexer)
        {
            while (true)
            {
                object obj = lexer.GetObj();
                if (obj == Primitives.EOF) break;
                if (Primitives.IsCmd(obj, "endcidrange")) return;
                ExpectString(obj);
                uint low = StrToInt((string)obj);
                obj = lexer.GetObj();
                ExpectString(obj);
                uint high = StrToInt((string)obj);
                obj = lexer.GetObj();
                ExpectInt(obj);
                cMap.MapCidRange(low, high, PdfNumber.ToInt(obj));
            }
        }

        private static void ParseCodespaceRange(CMap cMap, Lexer lexer)
        {
            while (true)
            {
                object obj = lexer.GetObj();
                if (obj == Primitives.EOF) break;
                if (Primitives.IsCmd(obj, "endcodespacerange")) return;
                if (!(obj is string)) break;
                uint low = StrToInt((string)obj);
                obj = lexer.GetObj();
                if (!(obj is string)) break;
                uint high = StrToInt((string)obj);
                cMap.AddCodespaceRange(((string)obj).Length, low, high);
            }
            throw new FormatError("Invalid codespace range.");
        }

        private static void ParseWMode(CMap cMap, Lexer lexer)
        {
            object obj = lexer.GetObj();
            if (PdfNumber.IsInteger(obj)) cMap.Vertical = PdfNumber.ToDouble(obj) != 0;
        }

        private static void ParseCMapName(CMap cMap, Lexer lexer)
        {
            var obj = lexer.GetObj() as Name;
            if (obj != null) cMap.Name = obj.Value;
        }

        private static CMap ParseCMap(CMap cMap, Lexer lexer, Func<string, CMapData> fetchBuiltInCMap, string useCMap)
        {
            Name previous = null;
            string embeddedUseCMap = null;
            while (true)
            {
                try
                {
                    object obj = lexer.GetObj();
                    if (obj == Primitives.EOF) break;
                    var name = obj as Name;
                    var cmd = obj as Cmd;
                    if (name != null)
                    {
                        if (name.Value == "WMode") ParseWMode(cMap, lexer);
                        else if (name.Value == "CMapName") ParseCMapName(cMap, lexer);
                        previous = name;
                    }
                    else if (cmd != null)
                    {
                        bool done = false;
                        switch (cmd.Value)
                        {
                            case "endcmap":
                                done = true;
                                break;
                            case "usecmap":
                                if (previous != null) embeddedUseCMap = previous.Value;
                                break;
                            case "begincodespacerange":
                                ParseCodespaceRange(cMap, lexer);
                                break;
                            case "beginbfchar":
                                ParseBfChar(cMap, lexer);
                                break;
                            case "begincidchar":
                                ParseCidChar(cMap, lexer);
                                break;
                            case "beginbfrange":
                                ParseBfRange(cMap, lexer);
                                break;
                            case "begincidrange":
                                ParseCidRange(cMap, lexer);
                                break;
                        }
                        if (done) break;
                    }
                }
                catch (MissingDataException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    PdfLog.Warn("Invalid cMap data: " + ex.Message);
                }
            }

            if (string.IsNullOrEmpty(useCMap) && !string.IsNullOrEmpty(embeddedUseCMap))
            {
                // Load the useCMap definition from the file only if there wasn't one specified.
                useCMap = embeddedUseCMap;
            }
            return !string.IsNullOrEmpty(useCMap) ? ExtendCMap(cMap, fetchBuiltInCMap, useCMap) : cMap;
        }

        private static CMap ExtendCMap(CMap cMap, Func<string, CMapData> fetchBuiltInCMap, string useCMap)
        {
            CMap parent = CreateBuiltInCMap(useCMap, fetchBuiltInCMap);
            cMap.UseCMap = parent;
            // If there aren't any code space ranges defined clone all the parent ones into this cMap.
            if (cMap.NumCodespaceRanges == 0)
            {
                List<uint>[] useCodespaceRanges = parent.CodespaceRanges;
                for (int i = 0; i < useCodespaceRanges.Length; i++)
                {
                    cMap.CodespaceRanges[i] = new List<uint>(useCodespaceRanges[i]);
                }
                cMap.NumCodespaceRanges = parent.NumCodespaceRanges;
            }
            // Merge the map into the current one, making sure not to override any previously defined entries.
            parent.ForEach(delegate (uint key, object value)
            {
                if (!cMap.Contains(key)) cMap.MapOne(key, value);
            });
            return cMap;
        }

        private static CMap CreateBuiltInCMap(string name, Func<string, CMapData> fetchBuiltInCMap)
        {
            if (name == "Identity-H") return new IdentityCMap(false, 2);
            if (name == "Identity-V") return new IdentityCMap(true, 2);
            if (!BuiltInCMaps.Contains(name)) throw new PdfException("Unknown CMap name: " + name);
            if (fetchBuiltInCMap == null) fetchBuiltInCMap = BuiltInCMaps.Fetch;
            CMapData fetched = fetchBuiltInCMap(name);
            var cMap = new CMap(true);

            if (fetched.Packed)
            {
                return new BinaryCMapReader().Process(fetched.Data, cMap, delegate (string useCMap)
                {
                    return ExtendCMap(cMap, fetchBuiltInCMap, useCMap);
                });
            }
            var lexer = new Lexer(new Core.Stream(fetched.Data));
            return ParseCMap(cMap, lexer, fetchBuiltInCMap, null);
        }

        /// <summary>Creates a CMap from a built-in name (<see cref="Name"/>) or an embedded CMap stream (<see cref="BaseStream"/>).</summary>
        /// <param name="fetchBuiltInCMap">Loads built-in CMap data; defaults to <see cref="BuiltInCMaps.Fetch"/>.</param>
        /// <param name="useCMap">Name of a built-in CMap to extend, overriding any embedded usecmap.</param>
        public static CMap Create(object encoding, Func<string, CMapData> fetchBuiltInCMap = null, string useCMap = null)
        {
            if (fetchBuiltInCMap == null) fetchBuiltInCMap = BuiltInCMaps.Fetch;
            var name = encoding as Name;
            if (name != null) return CreateBuiltInCMap(name.Value, fetchBuiltInCMap);
            var stream = encoding as BaseStream;
            if (stream != null)
            {
                CMap parsed = ParseCMap(new CMap(), new Lexer(stream), fetchBuiltInCMap, useCMap);
                return parsed.IsIdentityCMap ? CreateBuiltInCMap(parsed.Name, fetchBuiltInCMap) : parsed;
            }
            throw new PdfException("Encoding required.");
        }
    }
}
