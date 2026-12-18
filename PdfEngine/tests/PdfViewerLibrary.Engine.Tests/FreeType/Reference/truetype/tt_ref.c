/* Differential reference for the TrueType glyph loader port: loads glyphs with the real FreeType 2.4.3
   (sfnt + truetype modules only, so FT_LOAD_DEFAULT means bytecode hinting, no autohinter) and prints hashes / dumps.
   Usage:
     tt_ref hash <font.ttf>...            one "R" line per font, flag set and ppem (see README.txt)
     tt_ref dump <font.ttf> <set> <ppem> <firstGlyph> <count>
   Hash: FNV-1a 64 over little-endian int32 values, see put_glyph(). */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <ft2build.h>
#include FT_FREETYPE_H
#include FT_OUTLINE_H

typedef unsigned __int64 u64;

static u64 H;
static void hb(int b){ H ^= (u64)(unsigned char)b; H *= 0x100000001b3ULL; }
static void hi(long v){ unsigned long u=(unsigned long)v; int i; for(i=0;i<4;i++) hb((int)((u>>(8*i))&0xFF)); }

static int dumping;
static void out(const char* name, long v){ if(dumping) printf(" %s=%ld", name, v); hi(v); }

/* flag sets: see README.txt */
#define NSETS 11
static long set_flags(int s){
  switch(s){
    case 0: return FT_LOAD_DEFAULT|FT_LOAD_NO_BITMAP;
    case 1: return FT_LOAD_NO_HINTING|FT_LOAD_NO_BITMAP;
    case 2: return FT_LOAD_NO_HINTING|FT_LOAD_NO_AUTOHINT|FT_LOAD_NO_BITMAP;
    case 3: return FT_LOAD_TARGET_MONO|FT_LOAD_NO_BITMAP;
    case 4: return FT_LOAD_VERTICAL_LAYOUT|FT_LOAD_NO_BITMAP;
    case 5: return FT_LOAD_NO_SCALE|FT_LOAD_NO_BITMAP;
    case 6: return FT_LOAD_NO_RECURSE|FT_LOAD_NO_BITMAP;
    case 7: return FT_LOAD_PEDANTIC|FT_LOAD_NO_BITMAP;
    case 8: return FT_LOAD_IGNORE_GLOBAL_ADVANCE_WIDTH|FT_LOAD_NO_BITMAP;
    case 9: return FT_LOAD_DEFAULT|FT_LOAD_NO_BITMAP;   /* non square pixel sizes */
    default:return FT_LOAD_DEFAULT|FT_LOAD_NO_BITMAP;   /* 10: 26.6 char size at 100 dpi */
  }
}
static const int allp[] = {8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,
  41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,64,65,66,67,68,69,70,71,72};
static const int somep[] = {8,10,12,14,16,20,24,32,48,72};
static const int onep[] = {16};
static void set_ppems(int s, const int** p, int* n){
  if(s<=2){ *p=allp; *n=(int)(sizeof(allp)/sizeof(allp[0])); }
  else if(s==5||s==6){ *p=onep; *n=1; }
  else { *p=somep; *n=(int)(sizeof(somep)/sizeof(somep[0])); }
}
static FT_Error set_size(FT_Face f, int s, int ppem){
  if(s==9) return FT_Set_Pixel_Sizes(f, ppem-2, ppem);
  if(s==10) return FT_Set_Char_Size(f, 0, ppem*64+23, 100, 100);
  return FT_Set_Pixel_Sizes(f, ppem, ppem);
}

static void put_glyph(FT_Face f, int g, FT_Error err){
  FT_GlyphSlot sl = f->glyph; int i;
  if(dumping) printf("g%d", g);
  out("glyph", g); out("err", err);
  if(!err){
    out("format", sl->format==FT_GLYPH_FORMAT_COMPOSITE?1:0);
    if(sl->format==FT_GLYPH_FORMAT_COMPOSITE){
      out("nsub", sl->num_subglyphs);
      for(i=0;i<(int)sl->num_subglyphs;i++){
        FT_Int idx; FT_UInt fl; FT_Int a1,a2; FT_Matrix m;
        FT_Get_SubGlyph_Info(sl,i,&idx,&fl,&a1,&a2,&m);
        out("idx",idx); out("fl",fl); out("a1",a1); out("a2",a2);
        out("xx",m.xx); out("xy",m.xy); out("yx",m.yx); out("yy",m.yy);
      }
    } else {
      out("np", sl->outline.n_points); out("nc", sl->outline.n_contours);
      for(i=0;i<sl->outline.n_points;i++){ out("x", sl->outline.points[i].x); out("y", sl->outline.points[i].y); out("t", (unsigned char)sl->outline.tags[i]); }
      for(i=0;i<sl->outline.n_contours;i++) out("c", sl->outline.contours[i]);
      out("of", sl->outline.flags);
    }
    out("w", sl->metrics.width); out("h", sl->metrics.height);
    out("hbx", sl->metrics.horiBearingX); out("hby", sl->metrics.horiBearingY); out("ha", sl->metrics.horiAdvance);
    out("vbx", sl->metrics.vertBearingX); out("vby", sl->metrics.vertBearingY); out("va", sl->metrics.vertAdvance);
    out("ax", sl->advance.x); out("ay", sl->advance.y);
    out("lh", sl->linearHoriAdvance); out("lv", sl->linearVertAdvance);
  }
  if(dumping) printf("\n");
}

static unsigned char* readfile(const char* path, long* size){
  FILE* fp = fopen(path,"rb"); unsigned char* b; if(!fp) return 0;
  fseek(fp,0,SEEK_END); *size = ftell(fp); fseek(fp,0,SEEK_SET);
  b = (unsigned char*)malloc(*size+1); fread(b,1,*size,fp); fclose(fp); return b;
}

/* glyph sampling: all glyphs, or a fixed stride when the font has more than 3000 */
static int stride_of(int n){ return n>3000 ? (n+2999)/3000 : 1; }

static void hash_font(const char* path){
  long size; unsigned char* buf = readfile(path,&size); int s;
  const char* name = strrchr(path,'\\'); if(!name) name = strrchr(path,'/'); name = name?name+1:path;
  if(!buf){ printf("R %s - OPENFILE\n", name); return; }
  for(s=0;s<NSETS;s++){
    FT_Library lib; FT_Face face; FT_Error err; const int* pp; int np, k; u64 total = 0xcbf29ce484222325ULL;
    FT_Init_FreeType(&lib);
    err = FT_New_Memory_Face(lib, buf, size, 0, &face);
    if(err){ printf("R %s %d - OPEN %d\n", name, s, (int)err); FT_Done_FreeType(lib); continue; }
    set_ppems(s,&pp,&np);
    for(k=0;k<np;k++){
      int g, n = face->num_glyphs, st = stride_of(n), nerr = 0, nload = 0;
      err = set_size(face,s,pp[k]);
      if(err){ printf("R %s %d %d SIZE %d\n", name, s, pp[k], (int)err); H = 0xcbf29ce484222325ULL; hi(err); }
      else {
        H = 0xcbf29ce484222325ULL;
        for(g=0; g<n; g+=st){
          FT_Error e = FT_Load_Glyph(face, g, set_flags(s));
          put_glyph(face, g, e); nload++; if(e) nerr++;
        }
        printf("R %s %d %d OK %d %d %016I64x\n", name, s, pp[k], nload, nerr, H);
      }
      { int i; u64 v = H; total ^= 0; for(i=0;i<8;i++){ total ^= (v>>(8*i))&0xFF; total *= 0x100000001b3ULL; } }
    }
    printf("T %s %d %016I64x\n", name, s, total);
    FT_Done_FreeType(lib);
  }
  free(buf);
}

static void dump_font(const char* path, int s, int ppem, int first, int count){
  long size; unsigned char* buf = readfile(path,&size); FT_Library lib; FT_Face face; FT_Error err; int g;
  if(!buf){ printf("no file\n"); return; }
  FT_Init_FreeType(&lib);
  err = FT_New_Memory_Face(lib, buf, size, 0, &face);
  if(err){ printf("OPEN %d\n",(int)err); return; }
  err = set_size(face,s,ppem);
  if(err){ printf("SIZE %d\n",(int)err); return; }
  dumping = 1;
  for(g=first; g<first+count && g<face->num_glyphs; g++){
    FT_Error e = FT_Load_Glyph(face, g, set_flags(s));
    put_glyph(face, g, e);
  }
  FT_Done_FreeType(lib); free(buf);
}

static void metrics_font(const char* path, int s, int ppem){
  long size; unsigned char* buf = readfile(path,&size); FT_Library lib; FT_Face face; FT_Error err;
  if(!buf) return;
  FT_Init_FreeType(&lib);
  err = FT_New_Memory_Face(lib, buf, size, 0, &face);
  if(err){ printf("OPEN %d\n",(int)err); return; }
  err = set_size(face,s,ppem);
  printf("err=%d xppem=%d yppem=%d xscale=%ld yscale=%ld asc=%ld desc=%ld h=%ld maxadv=%ld\n",(int)err,face->size->metrics.x_ppem,face->size->metrics.y_ppem,(long)face->size->metrics.x_scale,(long)face->size->metrics.y_scale,(long)face->size->metrics.ascender,(long)face->size->metrics.descender,(long)face->size->metrics.height,(long)face->size->metrics.max_advance);
  FT_Done_FreeType(lib); free(buf);
}

int main(int argc, char** argv){
  int i;
  if(argc>2 && !strcmp(argv[1],"hash")){ for(i=2;i<argc;i++) hash_font(argv[i]); return 0; }
  if(argc>6 && !strcmp(argv[1],"dump")){ dump_font(argv[2],atoi(argv[3]),atoi(argv[4]),atoi(argv[5]),atoi(argv[6])); return 0; }
  if(argc>4 && !strcmp(argv[1],"metrics")){ metrics_font(argv[2],atoi(argv[3]),atoi(argv[4])); return 0; }
  fprintf(stderr,"usage: tt_ref hash <font>... | dump <font> <set> <ppem> <first> <count>\n");
  return 1;
}
