// Ported from FreeType 2.4.3 (commit a5a32c15): src/sfnt/ttload.c (table directory, head, maxp, hhea/hmtx, vhea/vmtx, post,
// OS/2, name), src/sfnt/sfobjs.c (sfnt_open_font, sfnt_init_face, sfnt_load_face, tt_face_get_name), src/sfnt/ttmtx.c
// (tt_face_get_metrics, FT_CONFIG_OPTION_OLD_INTERNALS variant), src/truetype/ttpload.c (loca, cvt, fpgm, prep, hdmx),
// src/truetype/ttobjs.c (tt_check_trickyness, tt_face_init, tt_size_*), src/truetype/ttdriver.c (tt_size_request, Load_Glyph),
// src/base/ftobjs.c (FT_Load_Glyph post-processing, ft_glyphslot_grid_fit_metrics).
// Portions of this software are copyright © 2010 The FreeType Project (www.freetype.org). All rights reserved.
// Used under the FreeType License (FTL).
//
// Configuration (FreeType 2.4.3 default include/freetype/config/ftoption.h): TT_CONFIG_OPTION_BYTECODE_INTERPRETER is
// defined (so TT_USE_BYTECODE_INTERPRETER is on and TT_CONFIG_OPTION_UNPATENTED_HINTING is undefined: the full
// patented interpreter runs, with no both_x_axis/GUESS_VECTOR logic); TT_CONFIG_OPTION_INTERPRETER_SWITCH is defined (the
// opcode switch is used; behaviour equals the dispatch table); TT_CONFIG_OPTION_COMPONENT_OFFSET_SCALED is undefined;
// FT_CONFIG_OPTION_OLD_INTERNALS is defined (hmtx/vmtx are read into arrays); FT_CONFIG_OPTION_INCREMENTAL is defined but
// no incremental interface is used; TT_CONFIG_OPTION_GX_VAR_SUPPORT is defined but never active (no blend); FT_CONFIG_OPTION_
// USE_MODULE_ERRORS is undefined (plain error codes); TT_CONFIG_OPTION_SUBPIXEL_HINTING and AF_CONFIG_OPTION_USE_WARPER do
// not exist in 2.4.3. The autohinter is not part of this port (a later wave).
//
// Left out: embedded bitmap strikes (EBLC/EBDT/bhed; the face is used as outline-only, like FT_LOAD_NO_BITMAP), the cmap,
// kern, gasp and PCLT tables (not used by the glyph loader), GX variations, the bytecode debugger, charmap selection.
// The TrueType driver context (TT_ExecContext) is shared per library in FreeType; here every face owns one, which is
// identical to a library with a single face.
using System;
using System.Text;

namespace PdfViewerLibrary.Engine.FreeType.TrueType
{
    /// <summary>
    /// A TrueType face (TT_FaceRec) opened from the font program bytes (sfnt-wrapped TrueType, version 0x00010000, 0x00020000 or
    /// 'true'; also a TrueType collection member), with its active size and the glyph loader of FreeType's truetype driver.
    /// </summary>
    public sealed partial class TtFace
    {
        internal const int ErrOk = 0;

        internal byte[] Data;
        internal uint StreamSize;

        // table directory
        internal TtTable[] DirTables;
        internal int NumTables;
        internal uint FormatTag;
        internal int NumFaces;
        internal int FaceIndex;

        // head
        internal ushort HeaderFlags, UnitsPerEM, MacStyle;
        internal short XMin, YMin, XMax, YMax, IndexToLocFormat;

        internal TtMaxProfile MaxProfile;

        // hhea / vhea and metrics
        internal short HAscender, HDescender, HLineGap;
        internal ushort HAdvanceWidthMax, HNumberOfHMetrics;
        internal ushort[] HLongAdvance; internal short[] HLongBearing; internal short[] HShortBearing;
        internal ushort VNumberOfVMetrics, VAdvanceHeightMax;
        internal ushort[] VLongAdvance; internal short[] VLongBearing; internal short[] VShortBearing;
        internal bool VerticalInfo;

        // OS/2
        internal ushort Os2Version = 0xFFFF;
        internal ushort Os2FsSelection;
        internal short Os2TypoAscender, Os2TypoDescender;

        // post
        internal uint PostIsFixedPitch;

        // truetype driver tables
        internal int GlyfLen;
        internal uint GlyfOffset; internal bool HasGlyf;
        internal byte[] GlyphLocations; internal int NumLocations;
        internal short[] Cvt;
        internal byte[] FontProgram, CvtProgram;
        internal byte[] HdmxTable; internal int HdmxRecordCount; internal uint HdmxRecordSize; internal byte[] HdmxRecordSizes;

        internal string FamilyName;
        internal bool IsTrickyFace;

        // FT_FaceRec fields
        internal int NumGlyphsRoot;
        internal FtFaceInfo Root;

        internal TtExecContext Exec;
        internal TtSize Size;

        /// <summary>FT_Face::num_glyphs.</summary>
        public int NumGlyphs { get { return NumGlyphsRoot; } }

        /// <summary>FT_Face::units_per_EM.</summary>
        public int UnitsPerEm { get { return Root.UnitsPerEM; } }

        /// <summary>Root face metrics in font units (ascender, descender, height, max advance, bbox).</summary>
        public FtFaceInfo Info { get { return Root; } }

        /// <summary>FT_IS_TRICKY: true for the known tricky fonts and for fonts without a usable family name.</summary>
        public bool IsTricky { get { return IsTrickyFace; } }

        /// <summary>True when the font has an fpgm or prep program.</summary>
        public bool HasProgram { get { return (FontProgram != null && FontProgram.Length > 0) || (CvtProgram != null && CvtProgram.Length > 0); } }

        /// <summary>maxp.maxSizeOfInstructions.</summary>
        public int MaxSizeOfInstructions { get { return MaxProfile.MaxSizeOfInstructions; } }

        public bool HasFpgm { get { return FontProgram != null && FontProgram.Length > 0; } }
        public bool HasPrep { get { return CvtProgram != null && CvtProgram.Length > 0; } }
        public bool HasVerticalMetrics { get { return VerticalInfo; } }

        internal static uint Tag(char a, char b, char c, char d)
        {
            return ((uint)a << 24) | ((uint)b << 16) | ((uint)c << 8) | d;
        }

        internal static readonly uint TagHead = Tag('h', 'e', 'a', 'd'), TagMaxp = Tag('m', 'a', 'x', 'p'),
            TagHhea = Tag('h', 'h', 'e', 'a'), TagHmtx = Tag('h', 'm', 't', 'x'), TagVhea = Tag('v', 'h', 'e', 'a'),
            TagVmtx = Tag('v', 'm', 't', 'x'), TagLoca = Tag('l', 'o', 'c', 'a'), TagGlyf = Tag('g', 'l', 'y', 'f'),
            TagCvt = Tag('c', 'v', 't', ' '), TagFpgm = Tag('f', 'p', 'g', 'm'), TagPrep = Tag('p', 'r', 'e', 'p'),
            TagHdmx = Tag('h', 'd', 'm', 'x'), TagOs2 = Tag('O', 'S', '/', '2'), TagPost = Tag('p', 'o', 's', 't'),
            TagName = Tag('n', 'a', 'm', 'e'), TagCff = Tag('C', 'F', 'F', ' '), TagPclt = Tag('P', 'C', 'L', 'T'),
            TagSing = Tag('S', 'I', 'N', 'G'), TagMeta = Tag('M', 'E', 'T', 'A'), TagBhed = Tag('b', 'h', 'e', 'd'),
            TagTtcf = Tag('t', 't', 'c', 'f'), TagOtto = Tag('O', 'T', 'T', 'O'), TagTrue = Tag('t', 'r', 'u', 'e'),
            TagTyp1 = Tag('t', 'y', 'p', '1');

        // ---- stream helpers (memory stream semantics: reads past the end fail with Invalid_Stream_Operation)

        private bool Avail(long pos, long count) { return pos >= 0 && count >= 0 && pos + count <= Data.Length; }
        private int U8(long p) { return Data[p]; }
        private int U16(long p) { return (Data[p] << 8) | Data[p + 1]; }
        private short S16(long p) { return (short)((Data[p] << 8) | Data[p + 1]); }
        private uint U32(long p) { return ((uint)Data[p] << 24) | ((uint)Data[p + 1] << 16) | ((uint)Data[p + 2] << 8) | Data[p + 3]; }

        /// <summary>tt_face_lookup_table: zero-length tables count as missing.</summary>
        internal int LookupTable(uint tag)
        {
            for (int i = 0; i < NumTables; i++)
            {
                if (DirTables[i].Tag == tag && DirTables[i].Length != 0) return i;
            }
            return -1;
        }

        /// <summary>tt_face_goto_table: returns the table offset, or sets the error (Table_Missing / stream seek error).</summary>
        private int GotoTable(uint tag, out uint offset, out uint length)
        {
            offset = 0; length = 0;
            int i = LookupTable(tag);
            if (i < 0) return FtErr.Table_Missing;
            length = DirTables[i].Length;
            offset = DirTables[i].Offset;
            if (offset > (uint)Data.Length) return TtErr.Invalid_Stream_Operation;
            return ErrOk;
        }

        // ---- opening

        /// <summary>
        /// FT_New_Memory_Face for the truetype driver: tt_face_init (sfnt_init_face, sfnt_load_face, hdmx, loca, cvt, fpgm, prep).
        /// Returns the FreeType error code; <paramref name="face"/> is null on error (Unknown_File_Format for anything that is
        /// not an sfnt-wrapped TrueType font).
        /// </summary>
        public static int Open(byte[] data, int faceIndex, out TtFace face)
        {
            face = null;
            if (data == null) return FtErr.Invalid_Argument;
            var f = new TtFace();
            f.Data = data;
            f.StreamSize = (uint)data.Length;
            int error = f.TtFaceInit(faceIndex);
            if (error != ErrOk) return MapOpenError(error);
            face = f;
            return ErrOk;
        }

        /// <summary>
        /// What FT_Open_Face reports when the truetype driver fails: errors that let FreeType fall back to the Mac font loaders
        /// (Unknown_File_Format, Invalid_Stream_Operation, and Table_Missing through the PostScript-in-sfnt
        /// probe) end as Unknown_File_Format for data that is no Mac font; other errors are returned as they are.
        /// </summary>
        private static int MapOpenError(int error)
        {
            if (error == FtErr.Unknown_File_Format || error == TtErr.Invalid_Stream_Operation ||
                error == FtErr.Table_Missing)
                return FtErr.Unknown_File_Format;
            return error;
        }

        /// <summary>Convenience overload for the first face.</summary>
        public static int Open(byte[] data, out TtFace face) { return Open(data, 0, out face); }

        private int TtFaceInit(int faceIndex)
        {
            int error = SfntInitFace(faceIndex);
            if (error != ErrOk) return error;

            if (FormatTag != 0x00010000u && FormatTag != 0x00020000u && FormatTag != TagTrue)
                return FtErr.Unknown_File_Format;

            if (faceIndex < 0) return ErrOk;

            error = SfntLoadFace(faceIndex);
            if (error != ErrOk) return error;

            IsTrickyFace = CheckTrickyness(FamilyName);

            error = LoadHdmx();
            if (error != ErrOk) return error;

            // FT_IS_SCALABLE is always true here (see SfntLoadFace)
            error = LoadLoca();
            if (error == ErrOk) error = LoadCvt();
            if (error == ErrOk) error = LoadFpgm();
            if (error == ErrOk) error = LoadPrep();
            if (error != ErrOk) return error;

            Exec = new TtExecContext();
            Size = new TtSize(this);
            return ErrOk;
        }

        private int SfntInitFace(int faceIndex)
        {
            // sfnt_open_font
            if (!Avail(0, 4)) return TtErr.Invalid_Stream_Operation;
            uint tag = U32(0);
            if (tag != 0x00010000u && tag != TagTtcf && tag != TagOtto && tag != TagTrue && tag != TagTyp1 && tag != 0x00020000u)
                return FtErr.Unknown_File_Format;

            uint[] offsets;
            if (tag == TagTtcf)
            {
                if (!Avail(4, 8)) return TtErr.Invalid_Stream_Operation;
                int count = (int)U32(8);
                if (count < 0) return FtErr.Invalid_Argument;
                if (!Avail(12, (long)count * 4)) return TtErr.Invalid_Stream_Operation;
                offsets = new uint[count];
                for (int n = 0; n < count; n++) offsets[n] = U32(12 + 4L * n);
            }
            else
            {
                offsets = new uint[] { 0 };
            }

            if (faceIndex < 0) faceIndex = 0;
            if (faceIndex >= offsets.Length) return FtErr.Invalid_Argument;
            NumFaces = offsets.Length;
            FaceIndex = faceIndex;
            if (offsets[faceIndex] > (uint)Data.Length) return TtErr.Invalid_Stream_Operation;

            return LoadFontDir(offsets[faceIndex]);
        }

        /// <summary>tt_face_load_font_dir with check_table_dir.</summary>
        private int LoadFontDir(uint sfntOffset)
        {
            unchecked
            {
                if (!Avail(sfntOffset, 12)) return TtErr.Invalid_Stream_Operation;
                uint formatTag = U32(sfntOffset);
                int numTables = U16(sfntOffset + 4);

                // check_table_dir
                int error;
                uint offset = sfntOffset + 12;
                int validEntries = 0;
                bool hasHead = false, hasSing = false, hasMeta = false;
                for (int nn = 0; nn < numTables; nn++)
                {
                    long p = (long)offset + 16L * nn;
                    if (!Avail(p, 16)) break;
                    uint tTag = U32(p), tOff = U32(p + 8), tLen = U32(p + 12);
                    if (tOff + tLen > StreamSize) continue;
                    validEntries++;

                    if (tTag == TagHead || tTag == TagBhed)
                    {
                        hasHead = true;
                        if (tLen < 0x36) return FtErr.Table_Missing;
                        if (!Avail(tOff, 16)) return TtErr.Invalid_Stream_Operation;
                        if (U32(tOff + 12) != 0x5F0F3CF5u) return FtErr.Table_Missing;
                    }
                    else if (tTag == TagSing) hasSing = true;
                    else if (tTag == TagMeta) hasMeta = true;
                }
                numTables = validEntries;
                if (numTables == 0) return FtErr.Unknown_File_Format;
                if (hasHead || (hasSing && hasMeta)) error = ErrOk; else error = FtErr.Table_Missing;
                if (error != ErrOk) return error;

                NumTables = numTables;
                FormatTag = formatTag;
                DirTables = new TtTable[numTables];
                long q = (long)sfntOffset + 12;
                if (!Avail(q, 16L * numTables)) return TtErr.Invalid_Stream_Operation;
                // The C code reads `numTables` (the valid count) consecutive records and skips the invalid ones
                // among them, so trailing entries stay empty when the directory has invalid entries.
                int k = 0;
                for (int nn = 0; nn < numTables; nn++)
                {
                    long p = q + 16L * nn;
                    var e = new TtTable { Tag = U32(p), CheckSum = U32(p + 4), Offset = U32(p + 8), Length = U32(p + 12) };
                    if (e.Offset + e.Length > StreamSize) continue;
                    DirTables[k++] = e;
                }
                return ErrOk;
            }
        }
    }
}
