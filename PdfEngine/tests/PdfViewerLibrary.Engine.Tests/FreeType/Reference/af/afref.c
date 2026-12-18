/*
 * Differential-test harness for the auto-fitter port: loads font programs with the real FreeType 2.4.3 (commit
 * a5a32c15, ftoption.h as shipped) and writes the reference data AfReference.bin consumed by AutofitReferenceTests.
 *
 *   afref <out.bin> <font file>...
 *
 * File names are <pdf name without extension>_<object number>.<ext> (as written by the extraction step of README.txt).
 * Everything is little-endian int32 unless noted. See AfReferenceData.cs for the reader.
 * Portions of this software are copyright (c) 2010 The FreeType Project (www.freetype.org). All rights reserved.
 * Used under the FreeType License (FTL).
 */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <ft2build.h>
#include FT_FREETYPE_H
#include FT_OUTLINE_H
#include FT_ADVANCES_H
#include "autofit/aflatin.h"
#include "autofit/afglobal.h"

/* mirror of AF_FaceGlobalsRec of afglobal.c (not exported by a header) */
typedef struct MirrorGlobals_
{
  FT_Face           face;
  FT_Long           glyph_count;
  FT_Byte*          glyph_scripts;
  AF_ScriptMetrics  metrics[AF_SCRIPT_MAX];
} MirrorGlobals;

static FILE* out;
static void w32(long v) { int x = (int)v; fwrite(&x, 4, 1, out); }
static void wstr(const char* s) { w32((long)strlen(s)); fwrite(s, 1, strlen(s), out); }

static unsigned long H;
static void hreset(void) { H = 2166136261UL; }
static void hi(long v)
{
  unsigned int x = (unsigned int)v; int i;
  for (i = 0; i < 4; i++) { H ^= (x >> (8 * i)) & 0xFF; H = (H * 16777619UL) & 0xFFFFFFFFUL; }
}

static unsigned long outline_hash(FT_Outline* o)
{
  int i;
  hreset();
  hi(o->n_points); hi(o->n_contours);
  for (i = 0; i < o->n_contours; i++) hi(o->contours[i]);
  for (i = 0; i < o->n_points; i++) { hi(o->points[i].x); hi(o->points[i].y); hi(o->tags[i] & 3); }
  return H;
}

static const int SIZES[] = { 8, 9, 10, 11, 12, 14, 16, 20, 24, 32, 40, 48 };
#define NSIZES (int)(sizeof(SIZES) / sizeof(SIZES[0]))
static const long MODES[] = { FT_LOAD_TARGET_NORMAL, FT_LOAD_TARGET_LIGHT, FT_LOAD_TARGET_MONO, FT_LOAD_TARGET_LCD, FT_LOAD_TARGET_LCD_V };
#define NMODES (int)(sizeof(MODES) / sizeof(MODES[0]))

#define MAXG 4000
static int glyphs[MAXG];
static int nglyphs;
static unsigned char seen[200000];

static void addg(int g, int num_glyphs)
{
  if (g <= 0 || g >= num_glyphs || g >= (int)sizeof(seen)) return;
  if (seen[g]) return;
  seen[g] = 1;
  if (nglyphs < MAXG) glyphs[nglyphs++] = g;
}

static void add_char(FT_Face face, unsigned long c) { addg(FT_Get_Char_Index(face, c), face->num_glyphs); }

static void add_range(FT_Face face, unsigned long first, int count)
{
  FT_UInt gi; unsigned long c; int n = 0;
  c = FT_Get_Char_Index(face, first) ? first : FT_Get_Next_Char(face, first, &gi);
  while (n < count)
  {
    gi = FT_Get_Char_Index(face, c);
    if (gi == 0) { c = FT_Get_Next_Char(face, c, &gi); if (gi == 0) break; }
    addg(gi, face->num_glyphs); n++;
    c = FT_Get_Next_Char(face, c, &gi);
    if (gi == 0) break;
  }
}

static const char* BLUE_CHARS = "THEZOCQSHELUfijkdbhxzrescpqgjyo0123456789";

static void process(const char* path, const char* base)
{
  FT_Library lib; FT_Face face; int err, i, m, s, g;
  char pdf[256], ext[16]; int obj = 0; const char* us; const char* dot;
  int unicode = 0, nscripts = 0;
  MirrorGlobals* gl;
  unsigned long sh; long pos_after_header;
  int need[200]; int nneed = 0;

  err = FT_Init_FreeType(&lib);
  if (err) { fprintf(stderr, "init\n"); exit(1); }
  err = FT_New_Face(lib, path, 0, &face);
  if (err) { fprintf(stderr, "skip %s: FT_New_Face %d\n", base, err); FT_Done_FreeType(lib); return; }
  if (!FT_IS_SCALABLE(face) || face->num_glyphs < 10 || face->num_glyphs >= (int)sizeof(seen)) { fprintf(stderr, "skip %s\n", base); FT_Done_Face(face); FT_Done_FreeType(lib); return; }

  us = strrchr(base, '_'); dot = strrchr(base, '.');
  memset(pdf, 0, sizeof(pdf)); memcpy(pdf, base, us - base);
  obj = atoi(us + 1);
  strcpy(ext, dot + 1);

  memset(seen, 0, sizeof(seen)); nglyphs = 0;

  /* ---- test glyphs ---- */
  if (FT_Select_Charmap(face, FT_ENCODING_UNICODE) == 0)
  {
    unicode = 1;
    for (i = 'A'; i <= 'Z'; i++) add_char(face, i);
    for (i = 'a'; i <= 'z'; i++) add_char(face, i);
    for (i = '0'; i <= '9'; i++) add_char(face, i);
    for (i = 0x21; i < 0x30; i += 2) add_char(face, i);
    for (i = 0xC0; i < 0x100; i += 5) add_char(face, i);
    add_range(face, 0x4E00, 14); add_range(face, 0x3040, 6); add_range(face, 0x0900, 6);
    add_range(face, 0x0400, 6); add_range(face, 0x0370, 6); add_range(face, 0xFF00, 4); add_range(face, 0x2000, 4);
  }
  { int step = face->num_glyphs / 40; if (step < 1) step = 1; for (g = 1; g < face->num_glyphs; g += step) addg(g, face->num_glyphs); }

  /* ---- glyphs read by the metrics initialisation (same charmap logic as af_latin_metrics_init / af_cjk_metrics_init) ---- */
  {
    static const FT_Encoding enc[] = { FT_ENCODING_UNICODE, FT_ENCODING_APPLE_ROMAN, FT_ENCODING_ADOBE_STANDARD, FT_ENCODING_ADOBE_LATIN_1 };
    int e;
    for (e = 0; e < 4; e++) if (FT_Select_Charmap(face, enc[e]) == 0) break;
    if (e < 4)
    {
      const char* p;
      for (p = BLUE_CHARS; *p; p++) { int gi = FT_Get_Char_Index(face, (unsigned char)*p); if (gi && nneed < 200) need[nneed++] = gi; }
    }
    if (FT_Select_Charmap(face, FT_ENCODING_UNICODE) == 0)
    {
      int gi = FT_Get_Char_Index(face, 0x7530); if (gi && nneed < 200) need[nneed++] = gi;
      for (i = '0'; i <= '9'; i++) { gi = FT_Get_Char_Index(face, i); if (gi && nneed < 200) need[nneed++] = gi; }
    }
    for (i = 0; i < nneed; i++) addg(need[i], face->num_glyphs);
  }
  if (face->charmap == NULL && face->num_charmaps > 0) FT_Set_Charmap(face, face->charmaps[0]);
  /* restore a defined state: the default charmap chosen by FT_New_Face is not needed by the auto-fitter */

  /* ---- trigger the globals ---- */
  FT_Set_Pixel_Sizes(face, 0, 12);
  FT_Load_Glyph(face, glyphs[0], FT_LOAD_FORCE_AUTOHINT | FT_LOAD_NO_BITMAP | FT_LOAD_TARGET_NORMAL);
  gl = (MirrorGlobals*)face->autohint.data;
  if (!gl) { fprintf(stderr, "skip %s: no globals\n", base); FT_Done_Face(face); FT_Done_FreeType(lib); return; }
  /* force the metrics of every script that has glyphs in the test set */
  for (i = 0; i < nglyphs; i++)
    FT_Load_Glyph(face, glyphs[i], FT_LOAD_FORCE_AUTOHINT | FT_LOAD_NO_BITMAP | FT_LOAD_TARGET_NORMAL);

  /* ---- header ---- */
  wstr(pdf); w32(obj); wstr(ext);
  w32(face->num_glyphs); w32(face->units_per_EM); w32(FT_IS_FIXED_WIDTH(face) ? 1 : 0);
  w32((face->style_flags & FT_STYLE_FLAG_ITALIC) ? 1 : 0); w32(unicode);
  hreset(); for (g = 0; g < face->num_glyphs; g++) hi(gl->glyph_scripts[g]);
  sh = H; w32((long)sh);

  /* ---- script metrics (font-unit parts only) ---- */
  for (i = 0; i < AF_SCRIPT_MAX; i++) if (gl->metrics[i]) nscripts++;
  w32(nscripts);
  for (i = 0; i < AF_SCRIPT_MAX; i++)
  {
    AF_LatinMetrics lm; int d, b;
    if (!gl->metrics[i]) continue;
    lm = (AF_LatinMetrics)gl->metrics[i];
    w32(i); w32(lm->units_per_em); w32(lm->root.digits_have_same_width);
    for (d = 0; d < 2; d++)
    {
      AF_LatinAxis ax = &lm->axis[d];
      w32(ax->width_count); for (b = 0; b < (int)ax->width_count; b++) w32(ax->widths[b].org);
      w32(ax->edge_distance_threshold); w32(ax->standard_width);
      w32(ax->blue_count);
      for (b = 0; b < (int)ax->blue_count; b++) { w32(ax->blues[b].ref.org); w32(ax->blues[b].shoot.org); w32(ax->blues[b].flags & 6); }
    }
  }

  /* ---- glyph table ---- */
  w32(nglyphs);
  for (i = 0; i < nglyphs; i++)
  {
    g = glyphs[i];
    err = FT_Load_Glyph(face, g, FT_LOAD_NO_SCALE);
    w32(g); w32(gl->glyph_scripts[g]);
    if (err || face->glyph->format != FT_GLYPH_FORMAT_OUTLINE) { w32(0); w32(-1); w32(0); w32(0); w32(0); continue; }
    w32((long)outline_hash(&face->glyph->outline)); w32(face->glyph->outline.n_points);
    w32(face->glyph->metrics.horiAdvance);
    w32(face->glyph->metrics.horiBearingX); w32(face->glyph->metrics.horiBearingY);
  }

  /* ---- sizes and modes ---- */
  w32(NSIZES);
  for (s = 0; s < NSIZES; s++)
  {
    FT_Set_Pixel_Sizes(face, 0, SIZES[s]);
    w32(SIZES[s]); w32(face->size->metrics.x_scale); w32(face->size->metrics.y_scale);
  }
  w32(NMODES); for (m = 0; m < NMODES; m++) w32(MODES[m]);

  /* ---- hinted results ---- */
  for (m = 0; m < NMODES; m++)
    for (s = 0; s < NSIZES; s++)
    {
      FT_Set_Pixel_Sizes(face, 0, SIZES[s]);
      for (i = 0; i < nglyphs; i++)
      {
        FT_GlyphSlot sl; int k;
        err = FT_Load_Glyph(face, glyphs[i], FT_LOAD_FORCE_AUTOHINT | FT_LOAD_NO_BITMAP | MODES[m]);
        hreset(); hi(err);
        if (!err)
        {
          sl = face->glyph;
          hi(sl->format);
          hi(sl->outline.n_points); hi(sl->outline.n_contours);
          for (k = 0; k < sl->outline.n_contours; k++) hi(sl->outline.contours[k]);
          for (k = 0; k < sl->outline.n_points; k++) { hi(sl->outline.points[k].x); hi(sl->outline.points[k].y); hi(sl->outline.tags[k] & 3); }
          hi(sl->metrics.width); hi(sl->metrics.height);
          hi(sl->metrics.horiBearingX); hi(sl->metrics.horiBearingY); hi(sl->metrics.horiAdvance);
          hi(sl->advance.x); hi(sl->advance.y);
          hi(sl->linearHoriAdvance);
          hi(sl->lsb_delta); hi(sl->rsb_delta);
        }
        w32((long)H);
      }
    }

  /* ---- full dumps of a few glyphs ---- */
  {
    int nfull = 0; long countpos;
    static const int FS[] = { 12, 14, 24 };
    static const int FM[] = { 0, 1, 2 };
    int fi, fm, fg;
    w32(0xF00D); /* marker */
    for (fg = 0; fg < nglyphs && fg < 4; fg++)
      for (fi = 0; fi < 3; fi++)
        for (fm = 0; fm < 3; fm++)
        {
          FT_GlyphSlot sl; int k;
          FT_Set_Pixel_Sizes(face, 0, FS[fi]);
          err = FT_Load_Glyph(face, glyphs[fg], FT_LOAD_FORCE_AUTOHINT | FT_LOAD_NO_BITMAP | MODES[FM[fm]]);
          if (err) continue;
          sl = face->glyph;
          w32(1); w32(glyphs[fg]); w32(FM[fm]); w32(FS[fi]);
          w32(sl->outline.n_points); w32(sl->outline.n_contours);
          for (k = 0; k < sl->outline.n_contours; k++) w32(sl->outline.contours[k]);
          for (k = 0; k < sl->outline.n_points; k++) { w32(sl->outline.points[k].x); w32(sl->outline.points[k].y); w32(sl->outline.tags[k] & 3); }
          w32(sl->metrics.width); w32(sl->metrics.height); w32(sl->metrics.horiBearingX); w32(sl->metrics.horiBearingY);
          w32(sl->metrics.horiAdvance); w32(sl->advance.x); w32(sl->linearHoriAdvance); w32(sl->lsb_delta); w32(sl->rsb_delta);
          nfull++;
        }
    w32(0); /* terminator */
    (void)countpos;
    fprintf(stderr, "%s: glyphs=%d (set %d) full=%d unicode=%d scripts=%d\n", base, face->num_glyphs, nglyphs, nfull, unicode, nscripts);
  }

  FT_Done_Face(face); FT_Done_FreeType(lib);
}

int main(int argc, char** argv)
{
  int i; long countpos;
  if (argc < 3) { fprintf(stderr, "usage: afref out.bin fonts...\n"); return 1; }
  out = fopen(argv[1], "wb");
  fwrite("AFR2", 1, 4, out);
  countpos = ftell(out); w32(0);
  {
    int n = 0;
    for (i = 2; i < argc; i++)
    {
      const char* base = strrchr(argv[i], '\\'); const char* b2 = strrchr(argv[i], '/');
      long before = ftell(out);
      if (b2 > base) base = b2;
      base = base ? base + 1 : argv[i];
      process(argv[i], base);
      if (ftell(out) != before) n++;
    }
    fseek(out, countpos, SEEK_SET); w32(n);
  }
  fclose(out);
  return 0;
}
